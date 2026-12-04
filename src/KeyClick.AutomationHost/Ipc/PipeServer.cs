using System.IO;
using System.IO.Pipes;
using KeyClick.AutomationHost.Uia;
using KeyClick.Contracts.Ipc;

namespace KeyClick.AutomationHost.Ipc;

/// <summary>
/// User-scoped Named Pipe server hosting IPC requests for <see cref="IUiaWorker"/>.
/// </summary>
public sealed class PipeServer
{
    private readonly string _pipeName;
    private readonly IUiaWorker _worker;

    public PipeServer(string pipeName, IUiaWorker worker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pipeName);
        _pipeName = pipeName;
        _worker = worker;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using NamedPipeServerStream server = new(
                _pipeName,
                PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

            try
            {
                await server.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await HandleClientAsync(server, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task HandleClientAsync(Stream pipeStream, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            IpcEnvelope? envelope;
            try
            {
                envelope = await MessageProtocol.ReadEnvelopeAsync(pipeStream, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or EndOfStreamException)
            {
                break;
            }

            if (envelope is null)
            {
                break;
            }

            IpcEnvelope response = await DispatchAsync(envelope, cancellationToken).ConfigureAwait(false);
            try
            {
                await MessageProtocol.WriteEnvelopeAsync(pipeStream, response, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException)
            {
                break;
            }
        }
    }

    private async Task<IpcEnvelope> DispatchAsync(IpcEnvelope envelope, CancellationToken cancellationToken)
    {
        try
        {
            switch (envelope.Kind)
            {
                case IpcMessageKind.Ping:
                    PingRequest ping = MessageProtocol.DeserializePayload<PingRequest>(envelope);
                    return MessageProtocol.CreateEnvelope(
                        envelope.RequestId,
                        IpcMessageKind.Pong,
                        new PongResponse(ping.TimestampUtcTicks, Environment.ProcessId));

                case IpcMessageKind.ScanRequest:
                    ScanRequest scanRequest = MessageProtocol.DeserializePayload<ScanRequest>(envelope);
                    ScanResult scanResult = await _worker.ScanAsync(scanRequest, cancellationToken).ConfigureAwait(false);
                    return MessageProtocol.CreateEnvelope(envelope.RequestId, IpcMessageKind.ScanResult, scanResult);

                case IpcMessageKind.ExecuteRequest:
                    ExecuteRequest executeRequest = MessageProtocol.DeserializePayload<ExecuteRequest>(envelope);
                    ExecuteResult executeResult = await _worker.ExecuteAsync(executeRequest, cancellationToken).ConfigureAwait(false);
                    return MessageProtocol.CreateEnvelope(envelope.RequestId, IpcMessageKind.ExecuteResult, executeResult);

                case IpcMessageKind.ClearSession:
                    ClearSessionRequest clearRequest = MessageProtocol.DeserializePayload<ClearSessionRequest>(envelope);
                    await _worker.ClearSessionAsync(clearRequest, cancellationToken).ConfigureAwait(false);
                    return MessageProtocol.CreateEnvelope(envelope.RequestId, IpcMessageKind.ClearSessionAck, clearRequest);

                default:
                    return MessageProtocol.CreateEnvelope(
                        envelope.RequestId,
                        IpcMessageKind.Error,
                        $"Unsupported IPC message kind: {envelope.Kind}");
            }
        }
        catch (Exception ex)
        {
            return MessageProtocol.CreateEnvelope(envelope.RequestId, IpcMessageKind.Error, ex.Message);
        }
    }
}
