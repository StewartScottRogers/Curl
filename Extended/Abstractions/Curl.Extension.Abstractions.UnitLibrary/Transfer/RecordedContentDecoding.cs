namespace Curl.Extension.Abstractions.Transfer;

/// <summary>
/// Decodes a response body kept as it was received, as curl's handler decodes one under <c>--compressed</c>. A hook
/// that answers from a recording (<c>--replay</c>) gets it from the host, which has the handler's decoder.
/// </summary>
/// <param name="headers">The response's header fields, whose <c>Content-Encoding</c> names the codings.</param>
/// <param name="body">The body as received.</param>
/// <param name="output">Where the decoded bytes go.</param>
/// <param name="maximumDeliveredSize">The <c>--max-filesize</c> limit on the decoded bytes, or <see langword="null" />.</param>
/// <param name="cancellationToken">Cancels the writes.</param>
/// <returns>Success, or the handler's failure; either way with the number of decoded bytes written.</returns>
public delegate Task<TransferResult> RecordedContentDecoding(
    IReadOnlyList<KeyValuePair<string, string>> headers,
    ReadOnlyMemory<byte> body,
    Stream output,
    long? maximumDeliveredSize,
    CancellationToken cancellationToken);
