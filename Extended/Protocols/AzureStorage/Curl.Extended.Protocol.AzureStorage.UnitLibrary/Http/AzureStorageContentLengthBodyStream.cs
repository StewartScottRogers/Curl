namespace Curl.Extended.Protocol.AzureStorage.Http;

/// <summary>A body of exactly <c>Content-Length</c> bytes (RFC 9112 §6.3, rule 6).</summary>
/// <param name="reader">The connection's reader.</param>
/// <param name="length">The number of bytes in the body.</param>
internal sealed class AzureStorageContentLengthBodyStream(AzureStorageHttpConnectionReader reader, long length) : AzureStorageHttpBodyStream
{
    private long remaining = length;

    /// <inheritdoc/>
    protected override async ValueTask<int> ReadBodyAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (remaining == 0)
        {
            return 0;
        }

        var read = await reader.ReadAsync(buffer[..(int)Math.Min(buffer.Length, remaining)], cancellationToken);
        if (read == 0)
        {
            throw new AzureStorageHttpException(AzureStorageHttpFailure.BodyShort, $"transfer closed with {remaining} bytes remaining to read");
        }

        remaining -= read;
        return read;
    }
}
