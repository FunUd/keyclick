using System.Buffers.Binary;
using System.Text.Json;

namespace KeyClick.Contracts.Ipc;

/// <summary>
/// Identifies the payload kind carried inside an <see cref="IpcEnvelope"/>.
/// </summary>
public enum IpcMessageKind
{
    Unknown = 0,
    Ping = 1,
    Pong = 2,
    ScanRequest = 3,
    ScanResult = 4,
    ExecuteRequest = 5,
    ExecuteResult = 6,
    ClearSession = 7,
    ClearSessionAck = 8,
    Error = 9
}

/// <summary>
/// Top-level IPC message envelope transmitted over Named Pipes.
/// </summary>
public sealed record IpcEnvelope(
    string RequestId,
    IpcMessageKind Kind,
    string PayloadJson);

/// <summary>
/// Length-prefixed (4-byte little-endian int32) UTF-8 JSON framing protocol over streams.
/// </summary>
public static class MessageProtocol
{
    /// <summary>Maximum allowed frame payload size (8 MiB).</summary>
    public const int MaxMessageBytes = 8 * 1024 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    /// <summary>Serializes a strongly typed payload into an <see cref="IpcEnvelope"/>.</summary>
    public static IpcEnvelope CreateEnvelope<T>(string requestId, IpcMessageKind kind, T payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requestId);
        string json = JsonSerializer.Serialize(payload, SerializerOptions);
        return new IpcEnvelope(requestId, kind, json);
    }

    /// <summary>Deserializes the envelope payload into <typeparamref name="T"/>.</summary>
    public static T DeserializePayload<T>(IpcEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        T? value = JsonSerializer.Deserialize<T>(envelope.PayloadJson, SerializerOptions);
        return value ?? throw new InvalidDataException($"Failed to deserialize IPC payload as {typeof(T).Name}.");
    }

    /// <summary>Writes a length-prefixed JSON envelope to <paramref name="stream"/>.</summary>
    public static async Task WriteEnvelopeAsync(Stream stream, IpcEnvelope envelope, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(envelope);

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(envelope, SerializerOptions);
        if (payload.Length > MaxMessageBytes)
        {
            throw new InvalidOperationException($"IPC message size ({payload.Length} bytes) exceeds limit ({MaxMessageBytes} bytes).");
        }

        byte[] header = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(header, payload.Length);

        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads a length-prefixed JSON envelope from <paramref name="stream"/>, or returns null on clean EOF.</summary>
    public static async Task<IpcEnvelope?> ReadEnvelopeAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] header = new byte[4];
        int headerRead = await ReadExactOrEofAsync(stream, header, cancellationToken).ConfigureAwait(false);
        if (headerRead == 0)
        {
            return null;
        }

        if (headerRead < 4)
        {
            throw new EndOfStreamException("Unexpected end of stream while reading IPC frame header.");
        }

        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length <= 0 || length > MaxMessageBytes)
        {
            throw new InvalidDataException($"Invalid IPC frame length: {length}.");
        }

        byte[] buffer = new byte[length];
        await ReadExactAsync(stream, buffer, cancellationToken).ConfigureAwait(false);

        IpcEnvelope? envelope = JsonSerializer.Deserialize<IpcEnvelope>(buffer, SerializerOptions);
        return envelope ?? throw new InvalidDataException("Deserialized IPC envelope was null.");
    }

    private static async Task<int> ReadExactOrEofAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(totalRead), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return totalRead;
            }

            totalRead += read;
        }

        return totalRead;
    }

    private static async Task ReadExactAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(totalRead), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new EndOfStreamException("Unexpected end of stream while reading IPC frame payload.");
            }

            totalRead += read;
        }
    }
}
