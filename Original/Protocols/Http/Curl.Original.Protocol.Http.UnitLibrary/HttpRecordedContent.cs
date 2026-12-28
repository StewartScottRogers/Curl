using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>Decodes a whole response body kept as it was received, with the decoder a live <c>--compressed</c> transfer uses.</summary>
public static class HttpRecordedContent
{
    /// <summary>Writes <paramref name="body" /> to <paramref name="output" />, decoded by the codings <paramref name="headers" /> name.</summary>
    /// <param name="headers">The response's header fields.</param>
    /// <param name="body">The body as received.</param>
    /// <param name="output">Where the decoded bytes go; the body as it is when no coding is named.</param>
    /// <param name="maximumDeliveredSize">The limit on the decoded bytes, or <see langword="null" />.</param>
    /// <param name="cancellationToken">Cancels the writes.</param>
    /// <returns>Success, or exit 61 or 63 as a live transfer fails; either way with the number of bytes written.</returns>
    public static async Task<TransferResult> DecodeAsync(
        IReadOnlyList<KeyValuePair<string, string>> headers,
        ReadOnlyMemory<byte> body,
        Stream output,
        long? maximumDeliveredSize,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(headers);
        ArgumentNullException.ThrowIfNull(output);
        var codings = headers
            .Where(header => header.Key.Equals("Content-Encoding", StringComparison.OrdinalIgnoreCase))
            .SelectMany(header => header.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        using var decoder = HttpContentDecoder.ForCodings(codings);
        if (decoder is null)
        {
            await output.WriteAsync(body, cancellationToken).ConfigureAwait(false);
            return TransferResult.Success(body.Length);
        }

        decoder.MaximumDeliveredSize = maximumDeliveredSize;
        try
        {
            await decoder.WriteAsync(output, body, cancellationToken).ConfigureAwait(false);
            decoder.Finish();
        }
        catch (HttpTransferException failure)
        {
            return TransferResult.Failure(failure.ExitCode, failure.Message, decoder.BytesDelivered);
        }

        return TransferResult.Success(decoder.BytesDelivered);
    }
}
