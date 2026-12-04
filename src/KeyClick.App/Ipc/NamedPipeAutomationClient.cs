using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;

namespace KeyClick.App.Ipc;

/// <summary>
/// Client abstraction for communicating with the out-of-process UIA worker.
/// </summary>
public interface IAutomationHostClient : IDisposable
{
    Task<ScanResult> ScanAsync(ScanRequest request, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<ExecuteResult> ExecuteAsync(ExecuteRequest request, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task ClearSessionAsync(string sessionId, CancellationToken cancellationToken = default);
    void KillWorker();
}

/// <summary>
/// Named-pipe IPC client that manages the lifecycle of <c>KeyClick.AutomationHost.exe</c>
/// and automatically kills/restarts the worker if a UIA COM call hangs past its timeout.
/// </summary>
public sealed class NamedPipeAutomationClient : IAutomationHostClient
{
    private readonly string _workerExecutablePath;
    private readonly SemaphoreSlim _requestLock = new(1, 1);

    private Process? _workerProcess;
    private NamedPipeClientStream? _pipeClient;
    private string? _pipeName;
    private bool _disposed;

    public NamedPipeAutomationClient(string? workerExecutablePath = null)
    {
        _workerExecutablePath = string.IsNullOrWhiteSpace(workerExecutablePath)
            ? Path.Combine(AppContext.BaseDirectory, "KeyClick.AutomationHost.exe")
            : workerExecutablePath;
    }

    public async Task<ScanResult> ScanAsync(ScanRequest request, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            try
            {
                await EnsureConnectedAsync(timeoutCts.Token).ConfigureAwait(false);
                IpcEnvelope requestEnv = MessageProtocol.CreateEnvelope(
                    Guid.NewGuid().ToString("N"),
                    IpcMessageKind.ScanRequest,
                    request);

                IpcEnvelope response = await SendAndReceiveAsync(requestEnv, timeoutCts.Token).ConfigureAwait(false);
                if (response.Kind == IpcMessageKind.ScanResult)
                {
                    return MessageProtocol.DeserializePayload<ScanResult>(response);
                }

                string errorMsg = response.Kind == IpcMessageKind.Error
                    ? MessageProtocol.DeserializePayload<string>(response)
                    : $"Unexpected IPC response: {response.Kind}";

                return new ScanResult(
                    request.SessionId,
                    Success: false,
                    WindowBounds: default,
                    Candidates: [],
                    VisitedNodeCount: 0,
                    TruncatedByLimit: false,
                    FailureReason: ScanFailureReason.WorkerError,
                    ErrorMessage: errorMsg);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                KillWorkerInternal();
                return new ScanResult(
                    request.SessionId,
                    Success: false,
                    WindowBounds: default,
                    Candidates: [],
                    VisitedNodeCount: 0,
                    TruncatedByLimit: false,
                    FailureReason: ScanFailureReason.Timeout,
                    ErrorMessage: "UIA scan timed out; worker restarted.");
            }
            catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidDataException)
            {
                KillWorkerInternal();
                return new ScanResult(
                    request.SessionId,
                    Success: false,
                    WindowBounds: default,
                    Candidates: [],
                    VisitedNodeCount: 0,
                    TruncatedByLimit: false,
                    FailureReason: ScanFailureReason.WorkerError,
                    ErrorMessage: ex.Message);
            }
        }
        finally
        {
            _requestLock.Release();
        }
    }

    public async Task<ExecuteResult> ExecuteAsync(ExecuteRequest request, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        await _requestLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            try
            {
                await EnsureConnectedAsync(timeoutCts.Token).ConfigureAwait(false);
                IpcEnvelope requestEnv = MessageProtocol.CreateEnvelope(
                    Guid.NewGuid().ToString("N"),
                    IpcMessageKind.ExecuteRequest,
                    request);

                IpcEnvelope response = await SendAndReceiveAsync(requestEnv, timeoutCts.Token).ConfigureAwait(false);
                if (response.Kind == IpcMessageKind.ExecuteResult)
                {
                    return MessageProtocol.DeserializePayload<ExecuteResult>(response);
                }

                string errorMsg = response.Kind == IpcMessageKind.Error
                    ? MessageProtocol.DeserializePayload<string>(response)
                    : $"Unexpected IPC response: {response.Kind}";

                return new ExecuteResult(
                    request.SessionId,
                    request.CandidateId,
                    Success: false,
                    FailureReason: ExecuteFailureReason.ExecutionFailed,
                    ErrorMessage: errorMsg);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                KillWorkerInternal();
                return new ExecuteResult(
                    request.SessionId,
                    request.CandidateId,
                    Success: false,
                    FailureReason: ExecuteFailureReason.Timeout,
                    ErrorMessage: "UIA action timed out; worker restarted without retrying.");
            }
            catch (Exception ex) when (ex is IOException or EndOfStreamException or InvalidDataException)
            {
                KillWorkerInternal();
                return new ExecuteResult(
                    request.SessionId,
                    request.CandidateId,
                    Success: false,
                    FailureReason: ExecuteFailureReason.ExecutionFailed,
                    ErrorMessage: ex.Message);
            }
        }
        finally
        {
            _requestLock.Release();
        }
    }

    public async Task ClearSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        if (!await _requestLock.WaitAsync(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            if (_pipeClient is not { IsConnected: true } || _workerProcess is not { HasExited: false })
            {
                return;
            }

            using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(500));

            IpcEnvelope env = MessageProtocol.CreateEnvelope(
                Guid.NewGuid().ToString("N"),
                IpcMessageKind.ClearSession,
                new ClearSessionRequest(sessionId));

            _ = await SendAndReceiveAsync(env, timeoutCts.Token).ConfigureAwait(false);
        }
        catch
        {
            // Non-fatal cleanup; worker will discard stale session on next scan or restart.
        }
        finally
        {
            _requestLock.Release();
        }
    }

    public void KillWorker()
    {
        _requestLock.Wait();
        try
        {
            KillWorkerInternal();
        }
        finally
        {
            _requestLock.Release();
        }
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_workerProcess is { HasExited: false } && _pipeClient is { IsConnected: true })
        {
            return;
        }

        KillWorkerInternal();

        if (!File.Exists(_workerExecutablePath))
        {
            throw new FileNotFoundException("AutomationHost executable was not found.", _workerExecutablePath);
        }

        _pipeName = $"keyclick-uia-{Environment.ProcessId}-{Guid.NewGuid():N}";
        int parentPid = Environment.ProcessId;

        ProcessStartInfo psi = new(_workerExecutablePath)
        {
            Arguments = $"--pipe \"{_pipeName}\" --parent-pid {parentPid}",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        _workerProcess = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start KeyClick.AutomationHost process.");

        _pipeClient = new NamedPipeClientStream(
            ".",
            _pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        await _pipeClient.ConnectAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<IpcEnvelope> SendAndReceiveAsync(IpcEnvelope request, CancellationToken cancellationToken)
    {
        if (_pipeClient is null)
        {
            throw new IOException("Named pipe client is not connected.");
        }

        await MessageProtocol.WriteEnvelopeAsync(_pipeClient, request, cancellationToken).ConfigureAwait(false);
        IpcEnvelope? response = await MessageProtocol.ReadEnvelopeAsync(_pipeClient, cancellationToken).ConfigureAwait(false);
        return response ?? throw new EndOfStreamException("AutomationHost closed the IPC pipe unexpectedly.");
    }

    private void KillWorkerInternal()
    {
        try
        {
            _pipeClient?.Dispose();
        }
        catch
        {
        }
        finally
        {
            _pipeClient = null;
        }

        if (_workerProcess is not null)
        {
            try
            {
                if (!_workerProcess.HasExited)
                {
                    _workerProcess.Kill(entireProcessTree: true);
                    _workerProcess.WaitForExit(500);
                }
            }
            catch
            {
            }
            finally
            {
                _workerProcess.Dispose();
                _workerProcess = null;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        KillWorker();
        _requestLock.Dispose();
    }
}
