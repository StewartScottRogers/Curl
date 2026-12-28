using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// A URL parsed as curl 8.21.0's URL API parses the URL given to a transfer: the text
/// exactly as typed, and each part as curl holds it (ADR-0010).
/// </summary>
/// <remarks>
/// <para>
/// The parts follow libcurl's <c>curl_url_get</c> (<see href="https://curl.se/libcurl/c/curl_url_get.html" />)
/// and <c>lib/urlapi.c</c> at curl 8.21.0, parsed with the flags libcurl uses for a
/// transfer: a URL with no scheme has one guessed from its host, and an unknown scheme
/// is accepted here and refused later by the dispatcher.
/// </para>
/// <para>
/// The <see cref="Uri" /> members handlers read (<see cref="Scheme" />, <see cref="Host" />,
/// <see cref="IdnHost" />, <see cref="Port" />, <see cref="IsDefaultPort" />,
/// <see cref="AbsolutePath" />, <see cref="Query" />, <see cref="Fragment" /> and
/// <see cref="OriginalString" />) exist here under the same names. Where curl and
/// <see cref="Uri" /> disagree, the value is curl's: the host keeps its case, the path
/// keeps <c>%2F</c> and, when parsed with path-as-is, its dot segments, and
/// <see cref="Query" /> and <see cref="Fragment" /> do not carry their <c>?</c> or <c>#</c>.
/// </para>
/// <para>
/// Two values are equal when every part, <see cref="OriginalString" /> included, is equal.
/// </para>
/// </remarks>
public sealed record CurlUrl
{
    internal CurlUrl(
        string originalString,
        string scheme,
        CurlUrlAuthority authority,
        string absolutePath,
        string? query,
        string? fragment)
    {
        OriginalString = originalString;
        Scheme = scheme;
        User = authority.User;
        Password = authority.Password;
        Options = authority.Options;
        Host = authority.Host;
        IdnHost = authority.IdnHost;
        ZoneId = authority.ZoneId;
        int? defaultPort = CurlUrlScheme.DefaultPort(scheme);
        Port = authority.Port ?? defaultPort ?? -1;
        IsDefaultPort = authority.Port is null || authority.Port == defaultPort;
        PortWasWritten = authority.Port is not null;
        AbsolutePath = absolutePath;
        Query = query;
        Fragment = fragment;
    }

    /// <summary>Gets the URL exactly as it was typed.</summary>
    public string OriginalString { get; }

    /// <summary>
    /// Gets the scheme in lower case, such as <c>http</c> or <c>file</c>; the guessed
    /// one when the URL was typed without a scheme.
    /// </summary>
    public string Scheme { get; }

    /// <summary>
    /// Gets the user name as written before the <c>@</c>, still percent-encoded, or
    /// <see langword="null" /> when the URL has no <c>@</c>. An empty user, as in
    /// <c>http://@host/</c> or <c>http://:secret@host/</c>, is the empty string.
    /// </summary>
    public string? User { get; }

    /// <summary>
    /// Gets the password as written after the first <c>:</c> of the user information, or
    /// <see langword="null" /> when there is no <c>:</c> there.
    /// </summary>
    public string? Password { get; }

    /// <summary>
    /// Gets the login options written after a <c>;</c> in the user information, such as
    /// <c>AUTH=PLAIN</c>, or <see langword="null" />. Only <c>imap</c>, <c>pop3</c> and
    /// <c>smtp</c> and their TLS forms have options; for any other scheme a <c>;</c> is
    /// part of the user name or password, as it is in curl.
    /// </summary>
    public string? Options { get; }

    /// <summary>
    /// Gets <see cref="Options" /> percent-decoded, as the mail protocols read them: curl 8.24.0 takes
    /// <c>;AUTH=%2A</c> in a URL as <c>AUTH=*</c> (STD-583). A <c>%</c> that starts no escape is kept.
    /// </summary>
    public string? DecodedOptions => Options is null ? null : Uri.UnescapeDataString(Options);

    /// <summary>
    /// Gets the host as curl holds it: a name percent-decoded and in the case it was
    /// typed, an IPv4 address in dotted-quad form (<c>0x7f.1</c> becomes
    /// <c>127.0.0.1</c>), or an IPv6 address in brackets, normalised and without its
    /// zone id. Empty for a <c>file</c> URL.
    /// </summary>
    public string Host { get; }

    /// <summary>
    /// Gets the host to resolve: <see cref="Host" /> with a name that is not ASCII
    /// converted to punycode, or an IPv6 address without brackets and with
    /// <c>%</c> and the zone id appended when there is one.
    /// </summary>
    public string IdnHost { get; }

    /// <summary>
    /// Gets the IPv6 zone id, such as <c>eth0</c> from <c>[fe80::1%25eth0]</c>, or
    /// <see langword="null" /> when there is none.
    /// </summary>
    public string? ZoneId { get; }

    /// <summary>
    /// Gets the port written in the URL, else the scheme's default port, else -1 for a
    /// scheme that has none (<c>file</c>, and a scheme curl does not know).
    /// </summary>
    public int Port { get; }

    /// <summary>
    /// Gets a value indicating whether <see cref="Port" /> is the scheme's default: no
    /// port was written, or the one written equals the default.
    /// </summary>
    public bool IsDefaultPort { get; }

    /// <summary>
    /// Gets a value indicating whether the URL wrote a port number after its host; an empty
    /// <c>host:</c> writes none.
    /// </summary>
    public bool PortWasWritten { get; }

    /// <summary>
    /// Gets the path as curl sends it: as written, with <c>\</c> turned into <c>/</c>,
    /// <c>/</c> when none was written, and dot segments removed unless the URL was parsed
    /// with path-as-is. Never percent-decoded. A <c>file</c> URL's path loses the slash
    /// before a drive letter on Windows, so <c>file:///C:/x</c> has the path <c>C:/x</c>.
    /// </summary>
    public string AbsolutePath { get; }

    /// <summary>
    /// Gets <see cref="AbsolutePath" /> as an HTTP request line carries it: each of its bytes
    /// above <c>~</c> as <c>%XX</c>, the bytes being <see cref="UrlByteText.ToBytes" />'s, so a
    /// character is its UTF-8 and an argument byte that was not valid UTF-8 (a lone
    /// <c>U+DC80</c> to <c>U+DCFF</c>) is itself: <c>/%FF</c>, as curl 8.18.0 sends
    /// <c>http://h/</c> and the byte <c>0xFF</c> on Linux (CGR-016, BL-3851, ADR-0921).
    /// </summary>
    public string RequestPath => PercentEncodedAboveTilde(AbsolutePath);

    /// <summary>
    /// Gets the text after the <c>?</c>, which may be empty, or <see langword="null" />
    /// when the URL has no <c>?</c>.
    /// </summary>
    public string? Query { get; }

    /// <summary>
    /// Gets the text after the <c>#</c>, which may be empty, or <see langword="null" />
    /// when the URL has no <c>#</c>.
    /// </summary>
    public string? Fragment { get; }

    /// <summary>
    /// Whether curl refuses a host or proxy name that is not ASCII on this platform and locale: off Windows without a
    /// UTF-8 locale libidn2 cannot convert it, and curl exits 3 (CGR-238, BL-7387).
    /// </summary>
    /// <param name="isWindows">Whether the platform is Windows, whose curl converts such a name in any locale.</param>
    /// <param name="getEnvironmentVariable">Reads <c>LC_ALL</c>, <c>LC_CTYPE</c> and <c>LANG</c>; <see langword="null" /> for one not set.</param>
    /// <returns><see langword="true" /> when curl refuses such a name.</returns>
    public static bool LocaleRefusesUnicodeHostName(bool isWindows, Func<string, string?> getEnvironmentVariable) =>
        CurlUrlHost.LocaleRejectsNonAsciiNameOn(isWindows, getEnvironmentVariable);

    /// <summary>
    /// Converts a host or proxy <paramref name="name" /> to the form curl resolves and names in its connect lines:
    /// Punycode, so <c>bücher.example</c> is <c>xn--bcher-kva.example</c> (BL-7406). An ASCII name or an address is
    /// itself.
    /// </summary>
    /// <param name="name">The name, already percent-decoded.</param>
    /// <returns>The ASCII name, or <see langword="null" /> when IDNA cannot convert it, which curl refuses with exit 3.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="name" /> is <see langword="null" />.</exception>
    public static string? ToIdnHost(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return System.Text.Ascii.IsValid(name) ? name : CurlUrlHost.ToUsablePunycode(name);
    }

    /// <summary>
    /// Parses <paramref name="text" /> as curl 8.21.0 parses the URL of a transfer.
    /// </summary>
    /// <param name="text">The URL as typed.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as curl's
    /// <c>--path-as-is</c> (<c>CURLU_PATH_AS_IS</c>) does; <see langword="false" /> to
    /// remove them as RFC 3986 section 5.2.4 describes.
    /// </param>
    /// <param name="url">The parsed URL, or <see langword="null" /> when curl rejects the text.</param>
    /// <returns>
    /// <see langword="true" /> when curl accepts the text. A caller answers
    /// <see langword="false" /> as curl does: the transfer ends with
    /// <see cref="CurlExitCode.UrlMalformat" /> (3) before any handler runs.
    /// </returns>
    /// <remarks>
    /// Drive letters in <c>file</c> URLs follow the platform's curl: accepted on Windows,
    /// rejected elsewhere.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    public static bool TryParse(string text, bool pathAsIs, [NotNullWhen(true)] out CurlUrl? url) =>
        TryParse(text, pathAsIs, OperatingSystem.IsWindows(), out url);

    /// <summary>
    /// Parses <paramref name="text" /> as <see cref="TryParse(string, bool, out CurlUrl)" />
    /// does, for text already known to be a URL curl accepts.
    /// </summary>
    /// <param name="text">The URL as typed.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as curl's
    /// <c>--path-as-is</c> does.
    /// </param>
    /// <returns>The parsed URL.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    /// <exception cref="FormatException">curl rejects <paramref name="text" />.</exception>
    public static CurlUrl Parse(string text, bool pathAsIs = false) =>
        TryParse(text, pathAsIs, out CurlUrl? url)
            ? url
            : throw new FormatException($"curl rejects the URL \"{text}\".");

    /// <summary>
    /// Parses <paramref name="text" /> as <see cref="TryParse(string, bool, out CurlUrl)" />
    /// does, and says why curl rejects it when it does.
    /// </summary>
    /// <param name="text">The URL as typed.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as curl's
    /// <c>--path-as-is</c> does.
    /// </param>
    /// <param name="url">The parsed URL, or <see langword="null" /> when curl rejects the text.</param>
    /// <param name="rejection">
    /// Why curl rejects the text, or <see cref="CurlUrlRejection.None" /> when it accepts it;
    /// <see cref="CurlUrlRejectionMessages.ToCurlMessage" /> gives the text curl prints.
    /// </param>
    /// <returns><see langword="true" /> when curl accepts the text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    public static bool TryParse(
        string text,
        bool pathAsIs,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection) =>
        TryParse(text, pathAsIs, OperatingSystem.IsWindows(), disallowUser: false, out url, out rejection);

    /// <summary>
    /// Parses <paramref name="text" /> as <see cref="TryParse(string, bool, out CurlUrl, out CurlUrlRejection)" />
    /// does, but rejects user information in the authority, even an empty user, with
    /// <see cref="CurlUrlRejection.UserNotAllowed" /> before its host and port are checked, as
    /// curl's <c>--disallow-username-in-url</c> does (curl 8.21.0, measured, BL-910).
    /// </summary>
    /// <param name="text">The URL as typed.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as curl's
    /// <c>--path-as-is</c> does.
    /// </param>
    /// <param name="url">The parsed URL, or <see langword="null" /> when curl rejects the text.</param>
    /// <param name="rejection">
    /// Why curl rejects the text, or <see cref="CurlUrlRejection.None" /> when it accepts it.
    /// </param>
    /// <returns><see langword="true" /> when curl accepts the text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    public static bool TryParseDisallowingUser(
        string text,
        bool pathAsIs,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection) =>
        TryParse(text, pathAsIs, OperatingSystem.IsWindows(), disallowUser: true, out url, out rejection);

    /// <summary>
    /// Parses <paramref name="text" /> as <see cref="TryParse(string, bool, out CurlUrl, out CurlUrlRejection)" />
    /// does, but under libcurl's <c>CURLU_NO_AUTHORITY</c>: at most two slashes after the scheme
    /// are skipped, any more starting the path, and an empty authority is an empty
    /// <see cref="Host" /> rather than <see cref="CurlUrlRejection.NoHost" />, as curl 8.22.0's
    /// <c>parseurl</c> reads <c>weird:///path</c> (lib1560).
    /// </summary>
    /// <param name="text">The URL as typed.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as <c>CURLU_PATH_AS_IS</c> does.
    /// </param>
    /// <param name="disallowUser">
    /// <see langword="true" /> to reject user information as
    /// <see cref="TryParseDisallowingUser" /> does.
    /// </param>
    /// <param name="url">The parsed URL, or <see langword="null" /> when curl rejects the text.</param>
    /// <param name="rejection">
    /// Why curl rejects the text, or <see cref="CurlUrlRejection.None" /> when it accepts it.
    /// </param>
    /// <returns><see langword="true" /> when curl accepts the text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    public static bool TryParseAllowingEmptyHost(
        string text,
        bool pathAsIs,
        bool disallowUser,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection)
    {
        ArgumentNullException.ThrowIfNull(text);

        url = CurlUrlParser.Parse(text, pathAsIs, OperatingSystem.IsWindows(), disallowUser, out rejection, allowEmptyHost: true);

        return url is not null;
    }

    /// <summary>
    /// Parses <paramref name="text" /> as libcurl 8.22.0's <c>curl_url_set(CURLUPART_URL)</c> does: as
    /// <see cref="TryParseDisallowingUser" /> under <see cref="CurlUrlApiFlags.DisallowUser" />, as
    /// <see cref="TryParseAllowingEmptyHost" /> under <see cref="CurlUrlApiFlags.AllowEmptyHost" />, and with a
    /// <c>file</c> URL's backslashes kept as typed, so on Windows <c>file:///C:\programs\foo</c> has the
    /// path <c>C:\programs\foo</c>; the curl tool alone turns them into slashes (lib1560). Unless
    /// <see cref="CurlUrlApiFlags.GuessesScheme" />, text starting <c>file:</c> is a <c>file</c> URL with no
    /// <c>/</c> after the colon too, so <c>file:foo</c> is <see cref="CurlUrlRejection.BadFileUrl" />.
    /// </summary>
    /// <param name="text">The URL as given.</param>
    /// <param name="pathAsIs">
    /// <see langword="true" /> to keep <c>.</c> and <c>..</c> path segments, as <c>CURLU_PATH_AS_IS</c> does.
    /// </param>
    /// <param name="flags">The URL API flags the parse reads.</param>
    /// <param name="url">The parsed URL, or <see langword="null" /> when libcurl rejects the text.</param>
    /// <param name="rejection">
    /// Why libcurl rejects the text, or <see cref="CurlUrlRejection.None" /> when it accepts it.
    /// </param>
    /// <returns><see langword="true" /> when libcurl accepts the text.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text" /> is <see langword="null" />.</exception>
    public static bool TryParseForUrlApi(
        string text,
        bool pathAsIs,
        CurlUrlApiFlags flags,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection) =>
        TryParseForUrlApi(text, pathAsIs, OperatingSystem.IsWindows(), flags, out url, out rejection);

    /// <summary>
    /// Parses <paramref name="text" /> as <see cref="TryParseForUrlApi(string, bool, CurlUrlApiFlags, out CurlUrl, out CurlUrlRejection)" />
    /// does with the drive-letter rules of the chosen platform, so both can be tested on either.
    /// </summary>
    internal static bool TryParseForUrlApi(
        string text,
        bool pathAsIs,
        bool driveLetters,
        CurlUrlApiFlags flags,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection)
    {
        ArgumentNullException.ThrowIfNull(text);

        url = CurlUrlParser.Parse(
            text,
            pathAsIs,
            driveLetters,
            flags.DisallowUser,
            out rejection,
            flags.AllowEmptyHost,
            fileSchemeWithoutSlash: !flags.GuessesScheme);

        return url is not null;
    }

    /// <summary>
    /// Parses <paramref name="text" /> with the drive-letter rules of the chosen platform,
    /// so both can be tested on either.
    /// </summary>
    internal static bool TryParse(
        string text,
        bool pathAsIs,
        bool driveLetters,
        [NotNullWhen(true)] out CurlUrl? url) =>
        TryParse(text, pathAsIs, driveLetters, out url, out _);

    /// <summary>
    /// Parses <paramref name="text" /> with the drive-letter rules of the chosen platform,
    /// and says why curl rejects it when it does.
    /// </summary>
    internal static bool TryParse(
        string text,
        bool pathAsIs,
        bool driveLetters,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection) =>
        TryParse(text, pathAsIs, driveLetters, disallowUser: false, out url, out rejection);

    /// <summary>
    /// Parses <paramref name="text" /> with the drive-letter rules of the chosen platform,
    /// rejecting user information when <paramref name="disallowUser" /> is set, and says why
    /// curl rejects it when it does.
    /// </summary>
    internal static bool TryParse(
        string text,
        bool pathAsIs,
        bool driveLetters,
        bool disallowUser,
        [NotNullWhen(true)] out CurlUrl? url,
        out CurlUrlRejection rejection)
    {
        ArgumentNullException.ThrowIfNull(text);

        url = CurlUrlParser.Parse(text, pathAsIs, driveLetters, disallowUser, out rejection, refuseUnconvertibleName: true);

        return url is not null;
    }

    /// <summary>
    /// Why libcurl's setopt refuses a transfer URL by its length alone, before parsing it: <see cref="CurlUrlRejection.UrlTooLong" />
    /// above 8,000,000 bytes, <see cref="CurlUrlRejection.UrlAtLengthLimit" /> at exactly 8,000,000, else <see langword="null" />
    /// (CGR-196). The URL API itself accepts 8,000,000 bytes, so <c>TryParse</c> does not apply this.
    /// </summary>
    /// <param name="text">The transfer's URL.</param>
    /// <returns>The rejection, or <see langword="null" />.</returns>
    public static CurlUrlRejection? TransferLengthRejection(string text) => CurlUrlParser.TransferLengthRejection(text);

    private static string PercentEncodedAboveTilde(string text)
    {
        StringBuilder encoded = new(text.Length);
        foreach (byte value in UrlByteText.ToBytes(text))
        {
            if (value <= '~')
            {
                encoded.Append((char)value);
            }
            else
            {
                encoded.Append('%').Append(value.ToString("X2", CultureInfo.InvariantCulture));
            }
        }

        return encoded.ToString();
    }
}
