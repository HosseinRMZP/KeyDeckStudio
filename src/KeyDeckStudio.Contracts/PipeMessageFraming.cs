using System.Buffers.Binary;

namespace KeyDeckStudio.Contracts;

/// <summary>
/// Reads and writes size-prefixed payloads for the local named-pipe transport.
/// </summary>
public static class PipeMessageFraming
{
    private const int LengthPrefixBytes = sizeof(int);

    /// <summary>
    /// Reads one four-byte little-endian length prefix followed by exactly that many payload bytes.
    /// </summary>
    /// <param name="stream">Readable named-pipe stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The bounded payload without its length prefix.</returns>
    /// <exception cref="EndOfStreamException">The stream ends before a complete frame is read.</exception>
    /// <exception cref="InvalidDataException">The declared payload length is zero, negative, or over the protocol limit.</exception>
    public static async Task<byte[]> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var prefix = new byte[LengthPrefixBytes];
        await ReadExactlyAsync(stream, prefix, cancellationToken);

        var payloadLength = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (payloadLength is <= 0 or > PipeProtocolConstants.MaximumMessageBytes)
        {
            throw new InvalidDataException("The named-pipe frame declares an invalid payload length.");
        }

        var payload = GC.AllocateUninitializedArray<byte>(payloadLength);
        await ReadExactlyAsync(stream, payload, cancellationToken);
        return payload;
    }

    /// <summary>
    /// Writes one bounded payload with a four-byte little-endian length prefix.
    /// </summary>
    /// <param name="stream">Writable named-pipe stream.</param>
    /// <param name="payload">Non-empty payload to write.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes after the frame is flushed.</returns>
    /// <exception cref="InvalidDataException">The payload is empty or over the protocol limit.</exception>
    public static async Task WriteAsync(
        Stream stream,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);

        if (payload.IsEmpty || payload.Length > PipeProtocolConstants.MaximumMessageBytes)
        {
            throw new InvalidDataException("The named-pipe payload is empty or exceeds the protocol limit.");
        }

        var prefix = new byte[LengthPrefixBytes];
        BinaryPrimitives.WriteInt32LittleEndian(prefix, payload.Length);

        await stream.WriteAsync(prefix, cancellationToken);
        await stream.WriteAsync(payload, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static async Task ReadExactlyAsync(
        Stream stream,
        Memory<byte> destination,
        CancellationToken cancellationToken)
    {
        var totalBytesRead = 0;
        while (totalBytesRead < destination.Length)
        {
            var bytesRead = await stream.ReadAsync(destination[totalBytesRead..], cancellationToken);
            if (bytesRead == 0)
            {
                throw new EndOfStreamException("The named-pipe frame ended before the declared payload was received.");
            }

            totalBytesRead += bytesRead;
        }
    }
}
