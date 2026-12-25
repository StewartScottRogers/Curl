using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Reads the status code from the first line of the reply to an upgrade request, and refuses
/// a line curl 8.21.0 refuses, with its exit code and message.
/// </summary>
/// <remarks>
/// Measured (BL-580): a line that does not start with <c>HTTP/</c> in any case fails with 1,
/// <c>Received HTTP/0.9 when not allowed</c>; one that starts with it in another case
/// (<c>http/1.1 101</c>) counts as <c>200</c>. Measured with curl 8.24.0 (STD-540, ADR-1756): <c>HTTP/2</c> or
/// <c>HTTP/3</c>, a blank, three digits and a blank fail with 8,
/// <c>Version mismatch (from HTTP/1 to HTTP/2)</c>; any other line naming 2 or 3 (<c>HTTP/2 200</c>,
/// <c>HTTP/2.0 101</c>) counts as <c>200</c>; any other major version fails with 1,
/// <c>Unsupported HTTP version in response</c>; an HTTP/1 line that is not <c>HTTP/1.0</c> or
/// <c>HTTP/1.1</c>, a blank and three digits with 1, <c>Unsupported HTTP/1 subversion in
/// response</c>. A code below 100 is taken here; <see cref="WsUpgradeResponseReader" /> fails it with 1,
/// <c>Unsupported response code in HTTP response</c>, once the whole head is read.
/// </remarks>
internal static class WsStatusLine
{
    /// <summary>The message for a reply that does not start with <c>HTTP/</c>.</summary>
    internal const string Http09NotAllowed = "Received HTTP/0.9 when not allowed";

    private const string UnsupportedHttpVersion = "Unsupported HTTP version in response";

    private const string UnsupportedHttp1Subversion = "Unsupported HTTP/1 subversion in response";

    internal const string UnsupportedResponseCode = "Unsupported response code in HTTP response";

    private const int TakenAs200 = 200;

    private const int CodeOffset = 9;

    private const int ReasonOffset = CodeOffset + 3;

    /// <summary>Reads the status code from a status line.</summary>
    /// <param name="line">The status line without its line ending.</param>
    /// <returns>The status code.</returns>
    /// <exception cref="WsTransferException">curl refuses the line.</exception>
    internal static int ParseStatusCode(string line)
    {
        if (!line.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase))
        {
            throw Unsupported(Http09NotAllowed);
        }

        if (!line.StartsWith("HTTP/", StringComparison.Ordinal))
        {
            return TakenAs200;
        }

        return line.Length > 5 ? ParseMajorVersion(line) : throw Unsupported(UnsupportedHttpVersion);
    }

    /// <summary>
    /// Gives the HTTP version curl takes an accepted status line as: 1.1 for <c>HTTP/1.1</c>, and 1.0 for
    /// <c>HTTP/1.0</c> and every line counted as <c>200</c> (measured with curl 8.24.0, STD-540).
    /// </summary>
    /// <param name="line">A status line <see cref="ParseStatusCode" /> accepted.</param>
    /// <returns>The version <c>%{http_version}</c> reports.</returns>
    internal static Version VersionTakenFrom(string line) =>
        line.StartsWith("HTTP/1.1", StringComparison.Ordinal) ? System.Net.HttpVersion.Version11 : System.Net.HttpVersion.Version10;

    /// <summary>
    /// Determines whether the bytes received so far can still begin a status line: they match
    /// the start of <c>HTTP/</c> in any case.
    /// </summary>
    /// <param name="received">The bytes received so far.</param>
    /// <returns><see langword="true" /> when the bytes can still begin a status line.</returns>
    internal static bool CanBegin(ReadOnlySpan<byte> received)
    {
        ReadOnlySpan<byte> prefix = "HTTP/"u8;
        int length = Math.Min(received.Length, prefix.Length);
        return System.Text.Ascii.EqualsIgnoreCase(received[..length], prefix[..length]);
    }

    private static int ParseMajorVersion(string line) => line[5] switch
    {
        '1' => ParseHttp1(line),
        '2' or '3' => ParseHttp2OrHttp3(line),
        _ => throw Unsupported(UnsupportedHttpVersion),
    };

    // curl 8.24.0 reads a whole "HTTP/2 200 " as a status line of another version, and anything less as its HTTP/1.0 200.
    private static int ParseHttp2OrHttp3(string line)
    {
        bool isStatusLine = line.Length > 10
            && IsBlank(line[6])
            && !line.AsSpan(7, 3).ContainsAnyExceptInRange('0', '9')
            && IsBlank(line[10]);
        return isStatusLine
            ? throw new WsTransferException(
                CurlExitCode.WeirdServerReply,
                string.Create(CultureInfo.InvariantCulture, $"Version mismatch (from HTTP/1 to HTTP/{line[5]})"))
            : TakenAs200;
    }

    private static int ParseHttp1(string line)
    {
        if (!HasHttp1Shape(line))
        {
            throw Unsupported(UnsupportedHttp1Subversion);
        }

        int statusCode = int.Parse(line.AsSpan(CodeOffset, 3), CultureInfo.InvariantCulture);
        return statusCode;
    }

    private static bool HasHttp1Shape(string line) =>
        line.Length >= ReasonOffset
        && IsHttp1Version(line.AsSpan(5, 3))
        && IsBlank(line[8])
        && !line.AsSpan(CodeOffset, 3).ContainsAnyExceptInRange('0', '9');

    private static bool IsHttp1Version(ReadOnlySpan<char> version) => version is "1.0" or "1.1";

    private static bool IsBlank(char character) => character is ' ' or '\t';

    private static WsTransferException Unsupported(string message) =>
        new(CurlExitCode.UnsupportedProtocol, message);
}
