namespace Curl.Original.Protocol.Rtsp;

/// <summary>What <see cref="RtspReplyReader" /> read of a reply head.</summary>
/// <param name="StatusCode">The status code, or 0 when the status line was never read.</param>
/// <param name="SequenceNumber">The reply's <c>CSeq</c>, or 0 when none was read.</param>
/// <param name="ContentLength">The reply's <c>Content-Length</c>, or 0 when none was read.</param>
/// <param name="Length">How many head bytes were received, for <c>%{size_header}</c>.</param>
/// <param name="EndLine">
/// The blank line that ended the head, not yet reported to <c>-v</c>; or
/// <see langword="null" /> when the server closed the connection first.
/// </param>
/// <param name="Remaining">The bytes received after the head: the start of the body.</param>
internal sealed record RtspReplyHead(
    int StatusCode,
    long SequenceNumber,
    long ContentLength,
    int Length,
    byte[]? EndLine,
    byte[] Remaining)
{
    /// <summary>
    /// Gets a value indicating whether the head named <c>Transfer-Encoding: chunked</c>, whose body curl 8.24.0 does not
    /// read for RTSP, whatever <c>Content-Length</c> says (STD-650).
    /// </summary>
    public bool IsChunked { get; init; }

    /// <summary>Gets the value of every <c>WWW-Authenticate</c> header, in order; empty when there is none.</summary>
    public IReadOnlyList<string> Challenges { get; init; } = [];

    /// <summary>
    /// Gets every header line of the head, name and value, in order; empty when there is none.
    /// curl 8.22.0 counts them in <c>%{num_headers}</c> but its <c>%header{}</c> finds none of
    /// them (measured, BL-3960), so the handler reports them as pseudo-headers.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> HeaderLines { get; init; } = [];
}
