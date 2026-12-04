using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using KeyClick.Contracts.Ipc;
using KeyClick.Contracts.Models;

namespace KeyClick.AutomationHost.Uia;

/// <summary>
/// Executes UIA scans and actions on a dedicated MTA thread without owning any UI windows.
/// </summary>
public interface IUiaWorker : IDisposable
{
    Task<ScanResult> ScanAsync(ScanRequest request, CancellationToken cancellationToken = default);
    Task<ExecuteResult> ExecuteAsync(ExecuteRequest request, CancellationToken cancellationToken = default);
    Task ClearSessionAsync(ClearSessionRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// Single-threaded MTA UIA worker backed by a dedicated non-UI thread.
/// </summary>
public sealed class UiaWorker : IUiaWorker
{
    private readonly IWindowResolver _windowResolver;
    private readonly IElementScanner _scanner;
    private readonly IElementExecutor _executor;
    private readonly ElementHandleStore _handleStore;
    private readonly BlockingCollection<Action> _queue = new();
    private readonly Thread _mtaThread;
    private volatile bool _disposed;

    public UiaWorker(
        IWindowResolver windowResolver,
        IElementScanner scanner,
        IElementExecutor executor,
        ElementHandleStore handleStore)
    {
        _windowResolver = windowResolver;
        _scanner = scanner;
        _executor = executor;
        _handleStore = handleStore;

        _mtaThread = new Thread(RunMtaLoop)
        {
            Name = "KeyClick.UiaMtaWorker",
            IsBackground = true
        };
        _mtaThread.SetApartmentState(ApartmentState.MTA);
        _mtaThread.Start();
    }

    public Task<ScanResult> ScanAsync(ScanRequest request, CancellationToken cancellationToken = default) =>
        EnqueueAsync(() => PerformScan(request), cancellationToken);

    public Task<ExecuteResult> ExecuteAsync(ExecuteRequest request, CancellationToken cancellationToken = default) =>
        EnqueueAsync(() => _executor.Execute(request), cancellationToken);

    public Task ClearSessionAsync(ClearSessionRequest request, CancellationToken cancellationToken = default) =>
        EnqueueAsync(() =>
        {
            _handleStore.ClearSession(request.SessionId);
            return true;
        }, cancellationToken);

    private Task<T> EnqueueAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        TaskCompletionSource<T> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (cancellationToken.IsCancellationRequested)
        {
            tcs.TrySetCanceled(cancellationToken);
            return tcs.Task;
        }

        _queue.Add(() =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                tcs.TrySetCanceled(cancellationToken);
                return;
            }

            try
            {
                T result = work();
                tcs.TrySetResult(result);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        return tcs.Task;
    }

    private ScanResult PerformScan(ScanRequest request)
    {
        _handleStore.ClearSession();

        nint hwnd = (nint)request.WindowHandle;
        if (!_windowResolver.TryResolveTargetWindow(hwnd, request.ProcessId, out ScreenRect windowBounds, out string? error))
        {
            return new ScanResult(
                request.SessionId,
                Success: false,
                WindowBounds: default,
                Candidates: [],
                VisitedNodeCount: 0,
                TruncatedByLimit: false,
                FailureReason: ScanFailureReason.InvalidWindow,
                ErrorMessage: error);
        }

        try
        {
            ScanOutput output = _scanner.ScanWindow(request, windowBounds);
            _handleStore.ReplaceSession(request.SessionId, request.WindowHandle, request.ProcessId, output.Handles);

            return new ScanResult(
                request.SessionId,
                Success: true,
                WindowBounds: windowBounds,
                Candidates: output.Candidates,
                VisitedNodeCount: output.VisitedNodeCount,
                TruncatedByLimit: output.TruncatedByLimit,
                ChildEnumerationMilliseconds: output.ChildEnumerationMilliseconds,
                CandidateEvaluationMilliseconds: output.CandidateEvaluationMilliseconds);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new ScanResult(
                request.SessionId,
                Success: false,
                WindowBounds: windowBounds,
                Candidates: [],
                VisitedNodeCount: 0,
                TruncatedByLimit: false,
                FailureReason: ScanFailureReason.AccessDeniedOrUiPi,
                ErrorMessage: ex.Message);
        }
        catch (COMException ex) when (unchecked((uint)ex.HResult) == 0x80070005)
        {
            return new ScanResult(
                request.SessionId,
                Success: false,
                WindowBounds: windowBounds,
                Candidates: [],
                VisitedNodeCount: 0,
                TruncatedByLimit: false,
                FailureReason: ScanFailureReason.AccessDeniedOrUiPi,
                ErrorMessage: ex.Message);
        }
        catch (Exception ex)
        {
            return new ScanResult(
                request.SessionId,
                Success: false,
                WindowBounds: windowBounds,
                Candidates: [],
                VisitedNodeCount: 0,
                TruncatedByLimit: false,
                FailureReason: ScanFailureReason.WorkerError,
                ErrorMessage: ex.Message);
        }
    }

    private void RunMtaLoop()
    {
        foreach (Action item in _queue.GetConsumingEnumerable())
        {
            item();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.CompleteAdding();
        _handleStore.ClearSession();
    }
}
