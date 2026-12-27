using System.Text;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Tells whether a reply refusing the upgrade has a body only the server's close can end, which
/// curl 8.24.0's <c>-v</c> says before its refusal (measured, BL-7456).
/// </summary>
internal static class WsEndOfMessage
{
    /// <summary>curl's line for such a reply.</summary>
    internal const string MissingLine = "no chunk, no close, no size. Assume close to signal end";

    /// <summary>
    /// Decides it: an HTTP/1.1 reply of 200 or more, not 204, 304 or a <c>HEAD</c>'s, with no
    /// <c>Content-Length</c> curl reads, no <c>Transfer-Encoding</c> and no <c>Connection: close</c>.
    /// </summary>
    /// <param name="head">The whole head.</param>
    /// <param name="statusCode">Its status code.</param>
    /// <param name="lengths">What its <c>Content-Length</c> headers said.</param>
    /// <param name="noBody"><c>-I</c>.</param>
    /// <returns><see langword="true" /> when curl writes <see cref="MissingLine" />.</returns>
    internal static bool IsMissing(byte[] head, int statusCode, WsContentLengthCheck lengths, bool noBody) =>
        !noBody
            && CanHaveBody(statusCode)
            && head.AsSpan().StartsWith("HTTP/1.1 "u8)
            && lengths.DeclaredLength is null
            && lengths.OverflowLineStarts.Count == 0
            && !Encoding.Latin1.GetString(head).Split('\n').Any(FramesOrCloses);

    private static bool CanHaveBody(int statusCode) => statusCode >= 200 && statusCode is not (204 or 304);

    private static bool FramesOrCloses(string line) =>
        line.StartsWith("Transfer-Encoding:", StringComparison.OrdinalIgnoreCase)
            || (line.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase) && line.Contains("close", StringComparison.OrdinalIgnoreCase));
}
