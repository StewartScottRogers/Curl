using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Finds a response's redirect target, the source of <c>%{redirect_url}</c> and of the
/// next hop under <c>-L</c>: its first non-empty <c>Location</c> value, resolved against the
/// request URL as curl 8.21.0 resolves it (measured, BL-179 Notes).
/// </summary>
/// <remarks>
/// <para>
/// An absolute value (one with a scheme, whether curl serves it or not) is read into its parts and written back,
/// as <see cref="NormalizeAbsolute" /> says; one that is not a valid URL is kept whole. Its bytes from
/// 0x80 are marked (<see cref="HeaderByteText" />), so <c>%{redirect_url}</c> and, once followed,
/// <c>%{url_effective}</c> write each back as that one byte, as curl 8.22.0 does (CGR-062, ADR-0923).
/// </para>
/// <para>
/// Any other value is a reference resolved by RFC 3986 section 5.2: scheme-relative
/// (<c>//host/x</c>), absolute-path (<c>/x</c>), relative-path (<c>x</c>, <c>../x</c>),
/// query-only (<c>?q</c>) and fragment-only (<c>#f</c>). Before resolving, its spaces (<c>+</c> in
/// the query, <c>%20</c> elsewhere), control bytes and non-ASCII bytes are percent-encoded and its percent escapes uppercased, as curl does
/// to a relative <c>Location</c> and not to an absolute one.
/// </para>
/// </remarks>
internal static class HttpRedirectLocation
{
    private const string HeaderName = "Location";

    private const string FileScheme = "file";

    /// <summary>The longest scheme curl reads (<c>MAX_SCHEME_LEN</c>).</summary>
    private const int MaximumSchemeLength = 40;

    private static readonly char[] AuthorityEnds = ['/', '?', '#'];

    private static readonly SearchValues<char> SchemeCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789+-.");

    /// <summary>
    /// Finds where a response redirects to.
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="head">The final response's head.</param>
    /// <returns>
    /// The resolved target, or <see langword="null" /> when no <c>Location</c> header has a
    /// value, or for a 101, after which curl 8.24.0 leaves <c>%{redirect_url}</c> empty (BL-7318). Any other status counts: curl 8.22.0 writes <c>%{redirect_url}</c> for a <c>Location</c>
    /// on a 200, 201 or 404 too, with or without <c>-L</c>, and follows only a 3xx (BL-2212).
    /// </returns>
    internal static string? Find(CurlUrl requestUrl, HttpResponseHead head) => Find(requestUrl, head, Encoding.Latin1);

    /// <summary>
    /// Finds where a response redirects to, a relative target keeping the request URL's path as its
    /// bytes in <paramref name="encoding" />.
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="head">The final response's head.</param>
    /// <param name="encoding">The command-line text encoding the request URL was typed in.</param>
    /// <returns>The resolved target, or <see langword="null" /> when no <c>Location</c> header has a value.</returns>
    internal static string? Find(CurlUrl requestUrl, HttpResponseHead head, Encoding encoding)
    {
        if (head.StatusLine.StatusCode == (int)HttpStatusCode.SwitchingProtocols)
        {
            return null;
        }

        string? location = head.Headers.FirstOrDefault(IsNonEmptyLocation)?.Value;
        return location is null ? null : Resolve(requestUrl, location, encoding, OperatingSystem.IsWindows());
    }

    /// <summary>
    /// Gives the target of a request sent again to its own URL, which curl 8.22.0 writes as
    /// <c>%{redirect_url}</c> when <c>--max-redirs</c> refuses an authentication retry or a resend
    /// after a 417 (measured, BL-5951 Notes): the request URL rebuilt from its parts, with the
    /// scheme in lower case, the user information as typed, the host as curl holds it with any zone
    /// id, a port that was typed even when it is the default, the path without dot segments even
    /// under <c>--path-as-is</c>, and no empty query or fragment.
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <returns>The URL the resend would go to.</returns>
    internal static string OfResend(CurlUrl requestUrl)
    {
        string origin = HttpUrlText.Origin(requestUrl);
        if (requestUrl.ZoneId is { } zone)
        {
            origin = origin.Replace("]", "%25" + zone + "]", StringComparison.Ordinal);
        }

        if (requestUrl.PortWasWritten && requestUrl.IsDefaultPort)
        {
            origin = string.Create(CultureInfo.InvariantCulture, $"{origin}:{requestUrl.Port}");
        }

        return origin + RemoveDotSegments(requestUrl.AbsolutePath) + NonEmptyPart('?', requestUrl.Query) + NonEmptyPart('#', requestUrl.Fragment);
    }

    /// <summary>
    /// A query or fragment with the <paramref name="mark" /> before it, or the empty string when
    /// the URL has none or an empty one.
    /// </summary>
    private static string NonEmptyPart(char mark, string? part) =>
        string.IsNullOrEmpty(part) ? string.Empty : mark + part;

    /// <summary>
    /// Resolves a <c>Location</c> value against the request URL.
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="location">The non-empty <c>Location</c> value, without surrounding blanks.</param>
    /// <returns>The target URL as curl reports it.</returns>
    internal static string Resolve(CurlUrl requestUrl, string location) => Resolve(requestUrl, location, Encoding.Latin1, OperatingSystem.IsWindows());

    /// <summary>
    /// Resolves a <c>Location</c> value against the request URL with the drive-letter rules of
    /// the chosen platform, so both can be tested on either.
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="location">The non-empty <c>Location</c> value, without surrounding blanks.</param>
    /// <param name="driveLetters">Whether a <c>file</c> path may start with a drive letter, as on Windows.</param>
    /// <returns>The target URL as curl reports it.</returns>
    internal static string Resolve(CurlUrl requestUrl, string location, bool driveLetters) => Resolve(requestUrl, location, Encoding.Latin1, driveLetters);

    /// <summary>
    /// Resolves a <c>Location</c> value against the request URL, a relative one keeping the request
    /// URL's path as its bytes in <paramref name="encoding" /> (<c>/é/</c> in cp1252 is <c>/%E9/</c>).
    /// </summary>
    /// <param name="requestUrl">The URL the request was sent to.</param>
    /// <param name="location">The non-empty <c>Location</c> value, without surrounding blanks.</param>
    /// <param name="encoding">The command-line text encoding the request URL was typed in.</param>
    /// <param name="driveLetters">Whether a <c>file</c> path may start with a drive letter, as on Windows.</param>
    /// <returns>The target URL as curl reports it.</returns>
    internal static string Resolve(CurlUrl requestUrl, string location, Encoding encoding, bool driveLetters)
    {
        if (HasScheme(location))
        {
            return HeaderByteText.Mark(NormalizeAbsolute(location, driveLetters));
        }

        // curl 8.24.0 does not resolve a scheme-relative value whose authority holds a control byte or DEL: it
        // reports it as sent, and refuses it for that authority when it follows (measured, BL-7318).
        if (IsSchemeRelativeWithControlByteInAuthority(location))
        {
            return location;
        }

        string reference = Encode(location);
        if (reference.StartsWith("//", StringComparison.Ordinal))
        {
            return HeaderByteText.Mark(NormalizeAbsolute(requestUrl.Scheme + ":" + reference, driveLetters));
        }

        (string path, string query, string fragment) = Split(reference);
        return HttpUrlText.Origin(requestUrl) + TargetPath(HttpUrlText.Path(requestUrl, encoding), path) + TargetQuery(HttpUrlText.Query(requestUrl), path, query) + fragment;
    }

    private static bool IsSchemeRelativeWithControlByteInAuthority(string location)
    {
        if (!location.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> rest = location.AsSpan(2);
        ReadOnlySpan<char> authority = rest[..(rest.IndexOfAny(AuthorityEnds) is var end and >= 0 ? end : rest.Length)];
        return authority.ContainsAnyInRange('\0', '\x1f') || authority.Contains('\x7f');
    }

    private static bool IsNonEmptyLocation(HttpResponseHeader header) =>
        header.Value.Length > 0 && string.Equals(header.Name, HeaderName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether <paramref name="value" /> starts with an RFC 3986 scheme curl reads, at most
    /// <see cref="MaximumSchemeLength" /> characters, and a colon; with a longer one it is a relative path (STD-636).
    /// </summary>
    private static bool HasScheme(string value)
    {
        int colon = value.IndexOf(':', StringComparison.Ordinal);
        return colon is > 0 and <= MaximumSchemeLength && char.IsAsciiLetter(value[0]) && !value.AsSpan(1, colon - 1).ContainsAnyExcept(SchemeCharacters);
    }

    /// <summary>
    /// Writes an absolute URL back from its parts, as curl's <c>curl_url_get</c> gives <c>%{redirect_url}</c> for any
    /// scheme, served or not (<c>X:/Y</c> is <c>x://Y/</c>): the scheme in lower case, the user information as sent, the
    /// host as curl holds it, the port as a number and only when it has one, an empty path as <c>/</c>, no dot segments
    /// and no empty query or fragment. A value that is not a valid URL, or that has no slash after its scheme
    /// (<c>mailto:x@y</c>), is kept whole (measured with 8.24.0; CGR-062, ADR-0829, STD-636).
    /// </summary>
    private static string NormalizeAbsolute(string url, bool driveLetters)
    {
        int colon = url.IndexOf(':', StringComparison.Ordinal);
        string rest = url[(colon + 1)..];
        if (!rest.StartsWith('/') || !TryParseWithoutSpaces(url, out CurlUrl? parsed))
        {
            return url;
        }

        string scheme = url[..colon].ToLowerInvariant();
        if (scheme == FileScheme)
        {
            return FileScheme + "://" + NormalizeFilePath(rest, driveLetters);
        }

        string afterSlashes = rest.TrimStart('/');
        int authorityEnd = afterSlashes.IndexOfAny(AuthorityEnds);
        int pathStart = authorityEnd < 0 ? afterSlashes.Length : authorityEnd;
        return scheme + "://" + CanonicalAuthority(afterSlashes[..pathStart], parsed) + NormalizePathQueryAndFragment(afterSlashes[pathStart..]);
    }

    /// <summary>
    /// Parses an absolute value as curl 8.24.0 does to write <c>%{redirect_url}</c>: a single letter is a scheme on
    /// Windows too, and one with a space in it does not parse, so it is reported as sent (scheme case, dot segments
    /// and all), though <c>-L</c> follows it (STD-490).
    /// </summary>
    private static bool TryParseWithoutSpaces(string url, [NotNullWhen(true)] out CurlUrl? parsed)
    {
        parsed = null;
        return !url.Contains(' ', StringComparison.Ordinal) && CurlUrl.TryParseForUrlApi(url, pathAsIs: false, default, out parsed, out _);
    }

    /// <summary>
    /// The path of a <c>file</c> URL from what follows its scheme and colon, without its host (<c>//localhost</c>), and
    /// on Windows without the slash before a drive letter: <c>file:///c:/x</c> is <c>file://c:/x</c>.
    /// </summary>
    private static string NormalizeFilePath(string rest, bool driveLetters)
    {
        string path = rest.StartsWith("//", StringComparison.Ordinal) ? WithoutFileHost(rest[2..]) : rest;
        string normalized = NormalizePathQueryAndFragment(path);
        return StartsWithDrive(normalized, driveLetters) ? normalized[1..] : normalized;
    }

    /// <summary>
    /// What follows <c>file://</c> from its path on: a drive letter there starts the path, any other name before a
    /// slash is the host. The URL parser accepts nothing else, so a value without a drive letter has that slash.
    /// </summary>
    private static string WithoutFileHost(string afterSlashes) =>
        StartsWithDriveLetter(afterSlashes) ? "/" + afterSlashes : afterSlashes[afterSlashes.IndexOf('/', StringComparison.Ordinal)..];

    /// <summary>A path, query and fragment with an empty path as <c>/</c>, no dot segments and no empty query or fragment.</summary>
    private static string NormalizePathQueryAndFragment(string text)
    {
        (string path, string query, string fragment) = Split(text);
        return (path.Length == 0 ? "/" : RemoveDotSegments(path)) + (query.Length > 1 ? query : string.Empty) + (fragment.Length > 1 ? fragment : string.Empty);
    }

    /// <summary>
    /// The authority as curl writes it back: the user information as sent, the host percent-decoded, an IPv4 host
    /// in any form as a dotted quad (<c>http://2130706433/</c> is <c>http://127.0.0.1/</c>, STD-397), an IPv6 one in its
    /// shortest form with its zone id, and the port without leading zeros, or none for an empty one.
    /// </summary>
    private static string CanonicalAuthority(string authority, CurlUrl parsed)
    {
        string userInformation = authority[..(authority.LastIndexOf('@') + 1)];
        string host = parsed.ZoneId is { } zone ? parsed.Host.Replace("]", "%25" + zone + "]", StringComparison.Ordinal) : HostAsBytes(authority[userInformation.Length..], parsed.Host);
        return userInformation + host + (parsed.PortWasWritten ? ":" + parsed.Port.ToString(CultureInfo.InvariantCulture) : string.Empty);
    }

    /// <summary>
    /// The host with each of its bytes as one character: the parsed host, whose percent escapes were read as UTF-8, as its
    /// UTF-8 bytes when <paramref name="hostAndPort" /> has escapes, and as it is otherwise.
    /// </summary>
    private static string HostAsBytes(string hostAndPort, string parsedHost) =>
        hostAndPort.Contains('%', StringComparison.Ordinal) ? Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(parsedHost)) : parsedHost;

    /// <summary>
    /// Whether <paramref name="path" /> is a Windows <c>file</c> path naming a drive after its slash, <c>/c:/x</c>.
    /// </summary>
    private static bool StartsWithDrive(string path, bool driveLetters) => driveLetters && StartsWithDriveLetter(path.AsSpan(1));

    /// <summary>
    /// A drive letter as <c>CurlUrlParser</c> reads one: a letter, then <c>:</c> or <c>|</c>, then a slash, a
    /// backslash or the end.
    /// </summary>
    private static bool StartsWithDriveLetter(ReadOnlySpan<char> text) =>
        StartsWithLetterAndDriveSeparator(text) && (text.Length == 2 || IsSlash(text[2]));

    private static bool StartsWithLetterAndDriveSeparator(ReadOnlySpan<char> text) =>
        text.Length >= 2 && char.IsAsciiLetter(text[0]) && IsDriveSeparator(text[1]);

    private static bool IsDriveSeparator(char character) => character is ':' or '|';

    private static bool IsSlash(char character) => character is '/' or '\\';
    /// <summary>
    /// Splits a reference into its path, its query with the <c>?</c>, and its fragment with the
    /// <c>#</c>; a part that is absent is empty.
    /// </summary>
    private static (string Path, string Query, string Fragment) Split(string reference)
    {
        int hash = reference.IndexOf('#', StringComparison.Ordinal);
        string fragment = hash < 0 ? string.Empty : reference[hash..];
        string beforeFragment = hash < 0 ? reference : reference[..hash];
        int question = beforeFragment.IndexOf('?', StringComparison.Ordinal);
        return question < 0
            ? (beforeFragment, string.Empty, fragment)
            : (beforeFragment[..question], beforeFragment[question..], fragment);
    }

    /// <summary>
    /// The target path of RFC 3986 section 5.2.2: the base path for an empty reference path,
    /// the reference path when it is absolute, and the two merged otherwise, dot segments removed.
    /// </summary>
    private static string TargetPath(string basePath, string path)
    {
        if (path.Length == 0)
        {
            return basePath;
        }

        return RemoveDotSegments(path[0] == '/' ? path : basePath[..(basePath.LastIndexOf('/') + 1)] + path);
    }

    /// <summary>
    /// The target query: the reference's own, or the base's when the reference has neither a
    /// path nor a query.
    /// </summary>
    private static string TargetQuery(string baseQuery, string path, string query) =>
        path.Length == 0 && query.Length == 0 ? baseQuery : query;

    /// <summary>
    /// Removes <c>.</c> and <c>..</c> segments from a path that starts with <c>/</c>, as
    /// RFC 3986 section 5.2.4 does; a trailing dot segment leaves a trailing <c>/</c>. A dot
    /// written <c>%2E</c> (any case) counts as one, as curl 8.22.0 sends <c>/a/%2e%2e/b</c> as
    /// <c>/b</c> (CGR-062).
    /// </summary>
    private static string RemoveDotSegments(string path)
    {
        string[] segments = path.Split('/');
        List<string> kept = [];
        for (int index = 1; index < segments.Length; index++)
        {
            string segment = segments[index].Replace("%2E", ".", StringComparison.OrdinalIgnoreCase);
            if (segment == "..")
            {
                RemoveLast(kept);
            }

            if (segment is "." or "..")
            {
                AddIfLast(kept, index == segments.Length - 1);
                continue;
            }

            kept.Add(segments[index]);
        }

        return "/" + string.Join('/', kept);
    }

    private static void RemoveLast(List<string> kept)
    {
        if (kept.Count > 0)
        {
            kept.RemoveAt(kept.Count - 1);
        }
    }

    private static void AddIfLast(List<string> kept, bool isLast)
    {
        if (isLast)
        {
            kept.Add(string.Empty);
        }
    }

    /// <summary>
    /// Percent-encodes a relative reference's spaces (<c>+</c> in the query), its control bytes and its bytes above 0x7E, each as itself, and
    /// uppercases the hexadecimal digits of its percent escapes, as curl 8.21.0 does.
    /// </summary>
    private static string Encode(string reference)
    {
        StringBuilder encoded = new(reference.Length);
        // Every space after the first ? is a +, the fragment's too: /p?a b#c d is /p?a+b#c+d (curl 8.24.0, STD-490).
        int question = reference.IndexOf('?', StringComparison.Ordinal);
        for (int index = 0; index < reference.Length;)
        {
            index += AppendEncoded(encoded, reference, index, question >= 0 && index > question);
        }

        return encoded.ToString();
    }

    /// <summary>
    /// Appends the character at <paramref name="index" />, encoded, and returns how many
    /// characters it took: three for a percent escape, two for a surrogate pair, one otherwise.
    /// </summary>
    private static int AppendEncoded(StringBuilder encoded, string value, int index, bool inQuery)
    {
        char character = value[index];
        if (character == '%' && IsEscape(value, index))
        {
            encoded.Append('%').Append(char.ToUpperInvariant(value[index + 1])).Append(char.ToUpperInvariant(value[index + 2]));
            return 3;
        }

        return AppendUnescaped(encoded, value, index, inQuery);
    }

    /// <summary>
    /// Appends the character at <paramref name="index" />, which does not start a percent
    /// escape: a space as <c>+</c> in the query, a space, control byte (TAB, 0x01-0x1F) or byte above
    /// 0x7E escaped, as curl 8.22.0 escapes them (CGR-061), else itself.
    /// Returns how many characters it took.
    /// </summary>
    private static int AppendUnescaped(StringBuilder encoded, string value, int index, bool inQuery)
    {
        char character = value[index];
        if (character == ' ' && inQuery)
        {
            encoded.Append('+');
            return 1;
        }

        if (character is <= ' ' or > '~')
        {
            return AppendEscaped(encoded, value, index);
        }

        encoded.Append(character);
        return 1;
    }

    private static bool IsEscape(string value, int percent) =>
        percent + 2 < value.Length && char.IsAsciiHexDigit(value[percent + 1]) && char.IsAsciiHexDigit(value[percent + 2]);

    /// <summary>
    /// Appends the UTF-8 percent escapes of the character at <paramref name="index" />, a
    /// surrogate pair taken whole, and returns how many characters it took.
    /// </summary>
    private static int AppendEscaped(StringBuilder encoded, string value, int index)
    {
        // A header value is read as Latin-1, one character per byte: each byte is escaped as itself.
        if (value[index] <= 'ÿ')
        {
            encoded.Append('%').Append(((int)value[index]).ToString("X2", CultureInfo.InvariantCulture));
            return 1;
        }

        int length = char.IsSurrogatePair(value, index) ? 2 : 1;
        foreach (byte octet in Encoding.UTF8.GetBytes(value, index, length))
        {
            encoded.Append('%').Append(octet.ToString("X2", CultureInfo.InvariantCulture));
        }

        return length;
    }
}
