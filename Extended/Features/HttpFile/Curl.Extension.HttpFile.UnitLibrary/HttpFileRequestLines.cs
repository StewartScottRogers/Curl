using System.Buffers;
using System.Text;

using Curl.Extension.Abstractions.Arguments;

namespace Curl.Extension.HttpFile;

/// <summary>
/// Turns the request line and header lines of a <c>.http</c> request into the URL and <c>-H</c> values curl is given: the URL as the
/// file writes it, never cut short, and nothing a variable's value can turn into an option, another header or another request
/// (BL-7483). What cannot be sent is refused with the file's name and the line's number.
/// </summary>
internal static class HttpFileRequestLines
{
    private static readonly HashSet<string> Methods = new(StringComparer.OrdinalIgnoreCase)
    {
        "QUERY", "GET", "HEAD", "POST", "PUT", "DELETE", "PATCH", "OPTIONS", "TRACE", "CONNECT",
    };

    // RFC 9110 section 5.6.2's tchar. It leaves out '@', which -H reads as the name of a file of headers.
    private static readonly SearchValues<char> TokenCharacters = SearchValues.Create("!#$%&'*+-.^_`|~0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz");

    private static readonly SearchValues<char> NotInAHost = SearchValues.Create(" \t/\\?#@");

    /// <summary>
    /// Splits a request line into its method (<c>GET</c> when it names none) and its target, without the trailing
    /// <c>HTTP/x</c>. Called before variables are substituted, so no value can move either boundary.
    /// </summary>
    public static (string Method, bool IsNamed, string Target) Split(string line)
    {
        int gap = line.AsSpan().IndexOfAny(' ', '\t');
        bool named = gap > 0 && Methods.Contains(line[..gap]);
        string target = WithoutHttpVersion(named ? line[gap..].Trim() : line);
        return (named ? line[..gap].ToUpperInvariant() : "GET", named, target);
    }

    /// <summary>Returns the URL to request: <paramref name="target" /> with each space as <c>%20</c>, on the <c>Host</c> header's server when it is a path.</summary>
    public static string Url(string target, bool isNamed, IReadOnlyList<string> headers, string location)
    {
        RefuseUnsendableTarget(target, isNamed, location);
        string url = target.Replace(" ", "%20", StringComparison.Ordinal);
        return url.StartsWith('/') ? OnHost(url, HeaderValue(headers, "Host"), location) : url;
    }

    /// <summary>Returns the header to send for a substituted header line, <c>Authorization: Basic</c> credentials encoded.</summary>
    public static string Header(string line, string location)
    {
        int colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            throw Refusal($"http-file: '{line}' is not a header line");
        }

        string name = line[..colon].TrimEnd();
        if (name.AsSpan().ContainsAnyExcept(TokenCharacters))
        {
            throw Refusal($"http-file: {location}: the header name is not a token");
        }

        return line.AsSpan(colon).ContainsAny('\r', '\n', '\0')
            ? throw Refusal($"http-file: {location}: the header value holds a CR, LF or NUL")
            : WithBasicCredentialsEncoded(name, line, colon);
    }

    /// <summary>Returns the trimmed value of the first header named <paramref name="name" />, or <see langword="null" />.</summary>
    public static string? HeaderValue(IReadOnlyList<string> headers, string name)
    {
        // Every header read has a colon (Header).
        string? header = headers.FirstOrDefault(header => header[..header.IndexOf(':', StringComparison.Ordinal)].TrimEnd().Equals(name, StringComparison.OrdinalIgnoreCase));
        return header?[(header.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
    }

    private static void RefuseUnsendableTarget(string target, bool isNamed, string location)
    {
        if (target.Any(char.IsControl))
        {
            throw Refusal($"http-file: {location}: the URL holds a control character");
        }

        // A leading '-' would be read as an option.
        if (target.StartsWith('-'))
        {
            throw Refusal($"http-file: {location}: the URL starts with '-'");
        }

        // Without a method, a space means the line is not one this file format has: 'FROB http://host/'.
        if (!isNamed && target.Contains(' ', StringComparison.Ordinal))
        {
            throw Refusal($"http-file: {location}: not a request line");
        }
    }

    // As REST Client: a path is requested from the Host header's server, over https for ports 443 and 8443.
    private static string OnHost(string path, string? host, string location)
    {
        if (string.IsNullOrEmpty(host) || host.AsSpan().ContainsAny(NotInAHost))
        {
            throw Refusal($"http-file: {location}: a URL that is a path needs a Host header naming the server");
        }

        bool secure = host.EndsWith(":443", StringComparison.Ordinal) || host.EndsWith(":8443", StringComparison.Ordinal);
        return (secure ? "https://" : "http://") + host + path;
    }

    // "Basic user password" and "Basic user:password" are REST Client's shorthands; one word without ':' is already encoded.
    private static string WithBasicCredentialsEncoded(string name, string line, int colon)
    {
        string[] words = line[(colon + 1)..].Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (!name.Equals("Authorization", StringComparison.OrdinalIgnoreCase) || words.Length < 2 || !words[0].Equals("Basic", StringComparison.OrdinalIgnoreCase))
        {
            return line;
        }

        return PlainCredentials(words[1].Trim()) is { } credentials
            ? $"{name}: Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials))}"
            : line;
    }

    private static string? PlainCredentials(string written)
    {
        string[] parts = written.Split(' ', 2);
        if (parts.Length == 2)
        {
            return parts[0] + ":" + parts[1].TrimStart();
        }

        return written.Contains(':', StringComparison.Ordinal) ? written : null;
    }

    private static ArgumentExpansionException Refusal(string message) => new(message, CurlExitCode.FailedInit);

    private static string WithoutHttpVersion(string target)
    {
        int gap = target.AsSpan().LastIndexOfAny(' ', '\t');
        return gap >= 0 && IsHttpVersion(target.AsSpan(gap + 1)) ? target[..gap].TrimEnd(' ', '\t') : target;
    }

    // "HTTP/2" or "HTTP/1.1", in any case.
    private static bool IsHttpVersion(ReadOnlySpan<char> word) =>
        word.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase) && IsVersionNumber(word[5..]);

    private static bool IsVersionNumber(ReadOnlySpan<char> number) =>
        number.Length == 1 ? char.IsAsciiDigit(number[0]) : IsMajorDotMinor(number);

    private static bool IsMajorDotMinor(ReadOnlySpan<char> number) =>
        number.Length == 3 && char.IsAsciiDigit(number[0]) && number[1] == '.' && char.IsAsciiDigit(number[2]);
}
