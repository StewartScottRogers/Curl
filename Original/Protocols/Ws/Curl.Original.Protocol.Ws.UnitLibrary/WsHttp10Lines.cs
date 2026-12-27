using System.Text;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// The lines curl 8.24.0's <c>-v</c> writes before a line of an HTTP/1.0 reply head (measured over
/// <c>ws</c> and <c>wss</c>, BL-7459).
/// </summary>
internal static class WsHttp10Lines
{
    /// <summary>curl's line before an HTTP/1.0 status line.</summary>
    internal const string AssumeCloseAfterBody = "HTTP 1.0, assume close after body";

    /// <summary>curl's line before a <c>Connection: keep-alive</c> header of an HTTP/1.0 head.</summary>
    internal const string KeepAlive = "HTTP/1.0 connection set to keep alive";

    private const string ConnectionName = "Connection:";

    /// <summary>Finds the line curl writes before the head line at <paramref name="lineStart" />.</summary>
    /// <param name="headSoFar">The bytes up to the end of that line, earlier heads' included.</param>
    /// <param name="lineStart">Where that line starts.</param>
    /// <returns>curl's line, or <see langword="null" /> for none.</returns>
    internal static string? Before(ReadOnlySpan<byte> headSoFar, int lineStart)
    {
        ReadOnlySpan<byte> line = headSoFar[lineStart..];
        if (line.StartsWith("HTTP/"u8))
        {
            return line.StartsWith("HTTP/1.0 "u8) ? AssumeCloseAfterBody : null;
        }

        return IsInHttp10Head(headSoFar[..lineStart]) && KeepsAlive(Encoding.Latin1.GetString(line)) ? KeepAlive : null;
    }

    // Whether the last status line among these lines is HTTP/1.0's.
    private static bool IsInHttp10Head(ReadOnlySpan<byte> linesBefore)
    {
        int statusLine = linesBefore.LastIndexOf("HTTP/"u8);
        return statusLine >= 0 && linesBefore[statusLine..].StartsWith("HTTP/1.0 "u8);
    }

    private static bool KeepsAlive(string line)
    {
        if (!line.StartsWith(ConnectionName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string value = line[ConnectionName.Length..];
        return value.Contains("keep-alive", StringComparison.OrdinalIgnoreCase) && !value.Contains("close", StringComparison.OrdinalIgnoreCase);
    }
}
