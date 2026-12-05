using System.Text;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Parses the URL of a transfer as curl 8.21.0's <c>parseurl</c> in <c>lib/urlapi.c</c>
/// does with the flags libcurl uses for a transfer: schemes are guessed, unknown schemes
/// are accepted, and dot segments are removed unless path-as-is is set.
/// </summary>
internal static class CurlUrlParser
{
    /// <summary>The longest URL curl accepts, in UTF-8 bytes (<c>CURL_MAX_INPUT_LENGTH</c>).</summary>
    private const int MaximumLength = 8_000_000;

    /// <summary>The most slashes curl accepts between a scheme and its host.</summary>
    private const int MaximumSlashes = 3;

    /// <summary>The slashes before an authority that may be empty (<c>CURLU_NO_AUTHORITY</c>).</summary>
    private const int AuthoritySlashes = 2;

    private const string FileScheme = "file";

    /// <summary>The length of <c>localhost</c> and of <c>127.0.0.1</c>, the hosts a <c>file</c> URL accepts.</summary>
    private const int LocalHostLength = 9;

    /// <summary>
    /// Parses <paramref name="text" />, or returns <see langword="null" /> when curl rejects
    /// it, with <paramref name="rejection" /> saying why. Empty text is
    /// <see cref="CurlUrlRejection.MalformedInput" />, as libcurl 8.22.0 rejects an empty <c>CURLOPT_URL</c>
    /// (BL-3336). With <paramref name="disallowUser" />,
    /// user information in the authority is rejected before its host and port are checked. With
    /// <paramref name="allowEmptyHost" />, as libcurl's <c>CURLU_NO_AUTHORITY</c>, at most two
    /// slashes follow the scheme and an empty authority is an empty host. With
    /// <paramref name="fileSchemeWithoutSlash" />, as <c>Curl_is_absolute_url</c> when it does not guess
    /// schemes, text starting <c>file:</c> is a <c>file</c> URL even with no <c>/</c> after the colon.
    /// With <paramref name="refuseUnconvertibleName" />, as for the URL of a transfer, a host name that
    /// cannot be converted to punycode is <see cref="CurlUrlRejection.BadHostname" /> (ADR-0734).
    /// </summary>
    public static CurlUrl? Parse(
        string text,
        bool pathAsIs,
        bool driveLetters,
        bool disallowUser,
        out CurlUrlRejection rejection,
        bool allowEmptyHost = false,
        bool fileSchemeWithoutSlash = false,
        bool refuseUnconvertibleName = false)
    {
        if (IsMalformedInput(text))
        {
            rejection = CurlUrlRejection.MalformedInput;

            return null;
        }

        string? scheme = ReadScheme(text, driveLetters, fileSchemeWithoutSlash);
        if (scheme != FileScheme)
        {
            return ParseWithAuthority(text, scheme, new AuthorityRules(pathAsIs, disallowUser, allowEmptyHost, refuseUnconvertibleName), out rejection);
        }

        return ParseFile(text, pathAsIs, driveLetters, out rejection);
    }

    /// <summary>
    /// Why libcurl's setopt refuses a transfer URL by its length alone: <see cref="CurlUrlRejection.UrlTooLong" /> above
    /// <see cref="MaximumLength" /> bytes, <see cref="CurlUrlRejection.UrlAtLengthLimit" /> at exactly that many, else
    /// <see langword="null" /> (CGR-196).
    /// </summary>
    public static CurlUrlRejection? TransferLengthRejection(string text)
    {
        int length = Encoding.UTF8.GetByteCount(text);
        if (length == MaximumLength)
        {
            return CurlUrlRejection.UrlAtLengthLimit;
        }

        return length > MaximumLength ? CurlUrlRejection.UrlTooLong : null;
    }

    /// <summary>
    /// Whether curl rejects <paramref name="text" /> as <see cref="CurlUrlRejection.MalformedInput" />: empty or
    /// longer than <see cref="MaximumLength" /> bytes. A control character or a space is not malformed input as a
    /// whole: curl 8.23.0 rejects it by the part it is in, after the <c>--disallow-username-in-url</c> check, as
    /// <see cref="CurlUrlRejection.BadUser" />, <see cref="CurlUrlRejection.BadPassword" />,
    /// <see cref="CurlUrlRejection.BadHostname" />, <see cref="CurlUrlRejection.BadPath" />,
    /// <see cref="CurlUrlRejection.BadQuery" /> or <see cref="CurlUrlRejection.BadFragment" /> (BL-6256, BL-6296).
    /// </summary>
    private static bool IsMalformedInput(string text) =>
        text.Length == 0 || Encoding.UTF8.GetByteCount(text) > MaximumLength;

    /// <summary>Whether <paramref name="character" /> is a control character or a space, which a URL's parts may not hold.</summary>
    private static bool IsControlOrSpace(char character) => character <= ' ' || character == '\x7f';

    /// <summary>
    /// The scheme <see cref="CurlUrlScheme.Read" /> finds, else <see cref="FileSchemeWithoutSlash" />'s. A drive
    /// letter hides a scheme only while schemes are guessed: curl 8.22.0's <c>Curl_is_absolute_url</c> checks
    /// <c>STARTS_WITH_DRIVE_PREFIX</c> only under <c>guess_scheme</c>, so with <paramref name="fileSchemeWithoutSlash" />
    /// (the URL API not guessing) <c>c://h</c> has the scheme <c>c</c> on Windows too (lib1560's huge group, BL-2791).
    /// </summary>
    private static string? ReadScheme(string text, bool driveLetters, bool fileSchemeWithoutSlash) =>
        CurlUrlScheme.Read(text, driveLetters && !fileSchemeWithoutSlash) ?? FileSchemeWithoutSlash(text, fileSchemeWithoutSlash);

    /// <summary><c>file</c> when <paramref name="allowed" /> and the text starts <c>file:</c> in any case, else <see langword="null" />.</summary>
    private static string? FileSchemeWithoutSlash(string text, bool allowed) =>
        allowed && text.StartsWith(FileScheme + ":", StringComparison.OrdinalIgnoreCase) ? FileScheme : null;

    /// <summary>
    /// Parses a URL whose scheme is not <c>file</c>, or that has no scheme: one to three
    /// slashes, then an authority that must name a host unless
    /// <see cref="AuthorityRules.AllowEmptyHost" /> lets it be empty.
    /// </summary>
    private static CurlUrl? ParseWithAuthority(string text, string? scheme, AuthorityRules rules, out CurlUrlRejection rejection)
    {
        string? rest = scheme is null ? text : SkipSchemeAndSlashes(text, scheme, rules.AllowEmptyHost);
        if (rest is null)
        {
            rejection = CurlUrlRejection.BadSlashes;

            return null;
        }

        int hostEnd = AuthorityLength(rest);
        CurlUrlAuthority? authority = hostEnd == 0
            ? EmptyAuthority(rules.AllowEmptyHost, out rejection)
            : CurlUrlAuthority.Parse(rest[..hostEnd], scheme, rules.DisallowUser, rules.RefuseUnconvertibleName, out rejection);

        return authority is null
            ? null
            : Build(text, scheme ?? CurlUrlScheme.Guess(authority.Host), authority, rest[hostEnd..], rules.PathAsIs, out rejection);
    }

    /// <summary>
    /// An authority with nothing in it: an empty host when <paramref name="allowEmptyHost" />, as upstream's
    /// <c>parseurl</c> accepts under <c>CURLU_NO_AUTHORITY</c>, else <see cref="CurlUrlRejection.NoHost" />.
    /// </summary>
    private static CurlUrlAuthority? EmptyAuthority(bool allowEmptyHost, out CurlUrlRejection rejection)
    {
        rejection = allowEmptyHost ? CurlUrlRejection.None : CurlUrlRejection.NoHost;

        return allowEmptyHost ? CurlUrlAuthority.None : null;
    }

    /// <summary>
    /// Returns what follows the scheme and the one to three slashes after it, or
    /// <see langword="null" /> when there are more than three. With
    /// <paramref name="allowEmptyHost" /> at most two are skipped and any after them start the
    /// path, as upstream's <c>parse_scheme</c> does under <c>CURLU_NO_AUTHORITY</c>. A backslash
    /// stays as typed: curl 8.21.0 on Windows was measured to send <c>http://h/a\b</c> as
    /// <c>GET /a\b</c> and to reject a backslash in the host (BL-1996).
    /// </summary>
    private static string? SkipSchemeAndSlashes(string text, string scheme, bool allowEmptyHost)
    {
        string rest = text[(scheme.Length + 1)..];
        int slashes = rest.AsSpan().IndexOfAnyExcept('/');
        if (slashes < 0)
        {
            slashes = rest.Length;
        }

        if (allowEmptyHost)
        {
            return rest[Math.Min(slashes, AuthoritySlashes)..];
        }

        return slashes > MaximumSlashes ? null : rest[slashes..];
    }

    /// <summary>How a URL's authority is read: path-as-is, user information refused, an empty host allowed.</summary>
    private readonly record struct AuthorityRules(bool PathAsIs, bool DisallowUser, bool AllowEmptyHost, bool RefuseUnconvertibleName);

    /// <summary>The length of the authority: up to the first <c>/</c>, <c>?</c> or <c>#</c>.</summary>
    private static int AuthorityLength(string rest)
    {
        int end = rest.AsSpan().IndexOfAny('/', '?', '#');

        return end < 0 ? rest.Length : end;
    }

    /// <summary>
    /// Parses a <c>file</c> URL as curl does on the platform chosen: an authority, when
    /// there is one, must be empty, a drive letter, <c>localhost</c> or
    /// <c>127.0.0.1</c>; a slash before a drive letter is dropped on Windows, and a drive
    /// letter is rejected elsewhere. As curl 8.22.0's <c>parse_file</c>, <c>file:/</c> is too short
    /// to be a file URL and the path must start with a slash or a drive letter, so <c>file:foo</c>,
    /// <c>file:./</c>, <c>file:?q</c> and <c>file:#f</c> are rejected (lib1560; the curl tool,
    /// measured, exits 3 for each).
    /// </summary>
    private static CurlUrl? ParseFile(string text, bool pathAsIs, bool driveLetters, out CurlUrlRejection rejection)
    {
        string afterScheme = text[(FileScheme.Length + 1)..];
        string? rest = afterScheme.Length < 2 ? null : SkipFileAuthority(afterScheme);
        string? path = rest is null || !StartsAsFilePath(rest) ? null : ApplyDriveLetterRule(rest, driveLetters);
        if (path is null)
        {
            rejection = CurlUrlRejection.BadFileUrl;

            return null;
        }

        return Build(text, FileScheme, CurlUrlAuthority.None, path, pathAsIs, out rejection);
    }

    private static bool StartsAsFilePath(string rest) => rest.StartsWith('/') || StartsWithDriveLetter(rest, 0);

    /// <summary>
    /// Drops the slash before a drive letter when drive letters are allowed, and rejects
    /// a path with a drive letter when they are not.
    /// </summary>
    private static string? ApplyDriveLetterRule(string path, bool driveLetters)
    {
        bool slashBeforeDrive = path.StartsWith('/') && StartsWithDriveLetter(path, 1);
        if (driveLetters)
        {
            return slashBeforeDrive ? path[1..] : path;
        }

        return slashBeforeDrive || StartsWithDriveLetter(path, 0) ? null : path;
    }

    /// <summary>
    /// Returns what follows <c>file:</c> with its authority, if any, skipped, or
    /// <see langword="null" /> when the authority is not one curl accepts. Backslashes stay
    /// as typed, so <c>file://\server</c> has the authority <c>\server</c> and is rejected
    /// (curl 8.21.0 Schannel, measured, BL-3589).
    /// </summary>
    private static string? SkipFileAuthority(string rest)
    {
        bool hasAuthority = rest.StartsWith("//", StringComparison.Ordinal);
        if (hasAuthority)
        {
            rest = rest[2..];
        }

        if (!hasAuthority || rest.StartsWith('/') || StartsWithDriveLetter(rest, 0))
        {
            return rest;
        }

        return StartsWithLocalHost(rest) ? rest[LocalHostLength..] : null;
    }

    private static bool StartsWithLocalHost(string text) =>
        text.StartsWith("localhost/", StringComparison.OrdinalIgnoreCase)
        || text.StartsWith("127.0.0.1/", StringComparison.Ordinal);

    /// <summary>
    /// A drive letter as curl's <c>STARTS_WITH_URL_DRIVE_PREFIX</c> sees one: a letter,
    /// then <c>:</c> or <c>|</c>, then <c>/</c>, <c>\</c> or the end of the text.
    /// </summary>
    private static bool StartsWithDriveLetter(string text, int index)
    {
        ReadOnlySpan<char> rest = text.AsSpan(index);

        return rest.Length >= 2
            && char.IsAsciiLetter(rest[0])
            && IsDriveSeparator(rest[1])
            && (rest.Length == 2 || IsSlash(rest[2]));
    }

    private static bool IsDriveSeparator(char character) => character == ':' || character == '|';

    private static bool IsSlash(char character) => character == '/' || character == '\\';

    /// <summary>
    /// Splits the fragment at the first <c>#</c> and the query at the first <c>?</c>
    /// before it, then settles the path: <c>/</c> when it is empty or one character, and
    /// without dot segments unless <paramref name="pathAsIs" /> is set. A control character or a space in
    /// any of the three is rejected, the fragment first, then the query, then the path, as curl 8.23.0 does
    /// (<see cref="BlankPartRejection" />).
    /// </summary>
    private static CurlUrl? Build(string text, string scheme, CurlUrlAuthority authority, string tail, bool pathAsIs, out CurlUrlRejection rejection)
    {
        string? fragment = null;
        int hash = tail.IndexOf('#');
        if (hash >= 0)
        {
            fragment = tail[(hash + 1)..];
            tail = tail[..hash];
        }

        string? query = null;
        int question = tail.IndexOf('?');
        if (question >= 0)
        {
            query = tail[(question + 1)..];
            tail = tail[..question];
        }

        rejection = BlankPartRejection(tail, query, fragment);
        if (rejection != CurlUrlRejection.None)
        {
            return null;
        }

        string path = tail.Length <= 1 ? "/" : tail;
        if (!pathAsIs)
        {
            path = CurlUrlDotSegments.Remove(path);
        }

        return new CurlUrl(text, scheme, authority, path, query, fragment);
    }

    /// <summary>
    /// Why curl 8.23.0 rejects a control character or a space in the path, query or fragment, checking the
    /// fragment first, then the query, then the path (measured: <c>http://h/a b?c d#e f</c> is
    /// <c>Bad fragment</c>), or <see cref="CurlUrlRejection.None" /> when none holds one.
    /// </summary>
    private static CurlUrlRejection BlankPartRejection(string path, string? query, string? fragment)
    {
        if (HasBlank(fragment))
        {
            return CurlUrlRejection.BadFragment;
        }

        if (HasBlank(query))
        {
            return CurlUrlRejection.BadQuery;
        }

        return HasBlank(path) ? CurlUrlRejection.BadPath : CurlUrlRejection.None;
    }

    /// <summary>Whether <paramref name="part" /> holds a control character or a space.</summary>
    internal static bool HasBlank(string? part) => part is not null && part.Any(IsControlOrSpace);
}
