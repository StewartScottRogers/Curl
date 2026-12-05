using System.Globalization;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Url;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The managed engine's <see cref="ICurlUrlHandle" /> (<c>CURLU</c>, ADR-0601): the parts of one URL,
/// parsed by Curl's <see cref="CurlUrl" /> parser and read back as upstream curl 8.22.0's
/// <c>curl_url_get</c> reads them, every part and every get flag.
/// </summary>
/// <remarks>
/// <see cref="Set" /> parses a whole URL (<see cref="CurlUrlPart.Url" />), a relative one against the
/// URL held, or sets or clears one part with <see cref="UrlPartSetter" />, as <c>curl_url_set</c> does
/// (ADR-0602); <see cref="Duplicate" /> is <c>curl_url_dup</c>.
/// </remarks>
internal sealed class ManagedCurlUrlHandle : ICurlUrlHandle
{
    private const string FileScheme = "file";
    private const string NilPath = "(nil)";
    private const int MaxHostLabelLength = 63;

    /// <summary>The longest string a set accepts for any part (upstream's <c>CURL_MAX_INPUT_LENGTH</c>).</summary>
    private const int MaximumInputLength = 8_000_000;

    private const string DefaultScheme = "https";

    /// <summary>The <see cref="CurlUrlCode" /> for each <see cref="CurlUrlRejection" />, by its number.</summary>
    private static readonly CurlUrlCode[] RejectionCodes =
    [
        CurlUrlCode.Ok,
        CurlUrlCode.MalformedInput,
        CurlUrlCode.BadSlashes,
        CurlUrlCode.NoHost,
        CurlUrlCode.BadPortNumber,
        CurlUrlCode.BadIPv6,
        CurlUrlCode.BadHostname,
        CurlUrlCode.BadFileUrl,
        CurlUrlCode.UserNotAllowed,
        CurlUrlCode.Backslash,
        CurlUrlCode.BadUser,
        CurlUrlCode.BadPassword,
        CurlUrlCode.BadPath,
        CurlUrlCode.BadQuery,
        CurlUrlCode.BadFragment,
    ];

    /// <summary>The schemes whose handler takes login options (upstream's <c>PROTOPT_URLOPTIONS</c>).</summary>
    private static readonly HashSet<string> SchemesWithLoginOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "imap", "imaps", "pop3", "pop3s", "smtp", "smtps",
    };

    /// <summary>The reader of each <see cref="CurlUrlPart" />, by its number.</summary>
    private static readonly Func<UrlHandleParts, CurlUrlFlags, UrlPartResult>[] Readers =
    [
        ReadUrl,
        ReadScheme,
        (parts, flags) => Transformed(parts.User, CurlUrlCode.NoUser, flags, CurlUrlPart.User),
        (parts, flags) => Transformed(parts.Password, CurlUrlCode.NoPassword, flags, CurlUrlPart.Password),
        (parts, flags) => Transformed(parts.Options, CurlUrlCode.NoOptions, flags, CurlUrlPart.Options),
        (parts, flags) => Transformed(parts.Host, CurlUrlCode.NoHost, flags, CurlUrlPart.Host),
        (parts, flags) => UrlPartResult.FoundOr(PortText(parts.Port, parts.Scheme, flags), CurlUrlCode.NoPort),
        (parts, flags) => Transformed(parts.Path ?? "/", CurlUrlCode.Ok, flags, CurlUrlPart.Path),
        ReadQuery,
        ReadFragment,
        (parts, flags) => Transformed(parts.ZoneId, CurlUrlCode.NoZoneId, flags, CurlUrlPart.ZoneId),
    ];

    private UrlHandleParts parts;

    /// <summary>A handle holding no part, as <c>curl_url</c> gives.</summary>
    public ManagedCurlUrlHandle()
        : this(UrlHandleParts.Empty)
    {
    }

    /// <summary>A handle holding <paramref name="parts" />.</summary>
    /// <param name="parts">The parts.</param>
    internal ManagedCurlUrlHandle(UrlHandleParts parts) => this.parts = parts;

    /// <inheritdoc />
    public CurlUrlCode Get(CurlUrlPart part, CurlUrlFlags flags, out string? value)
    {
        UrlPartResult result = (uint)part < (uint)Readers.Length
            ? Readers[(int)part](parts, flags)
            : UrlPartResult.Failed(CurlUrlCode.UnknownPart);
        value = result.Value;

        return result.Code;
    }

    /// <inheritdoc />
    public CurlUrlCode Set(CurlUrlPart part, string? value, CurlUrlFlags flags)
    {
        if ((uint)part > (uint)CurlUrlPart.ZoneId)
        {
            return CurlUrlCode.UnknownPart;
        }

        if (value?.Length > MaximumInputLength)
        {
            return CurlUrlCode.MalformedInput;
        }

        if (value is null)
        {
            return Keep(UrlPartSetter.Cleared(parts, part));
        }

        return part == CurlUrlPart.Url ? SetUrl(value, flags) : Keep(UrlPartSetter.Set(parts, part, value, flags));
    }

    /// <inheritdoc />
    public ICurlUrlHandle Duplicate() => new ManagedCurlUrlHandle(parts);

    /// <summary><c>curl_url_cleanup</c>: the handle holds nothing to release.</summary>
    public void Dispose()
    {
    }

    /// <summary>
    /// The port a get gives: the one written, hidden under <c>CURLU_NO_DEFAULT_PORT</c> when it is the
    /// scheme's default; with none written, the scheme's default under <c>CURLU_DEFAULT_PORT</c> (0 for <c>file</c>, as libcurl's file handler has).
    /// </summary>
    private static string? PortText(int? written, string? scheme, CurlUrlFlags flags)
    {
        int? defaultPort = scheme is null ? null : UrlHandleParts.DefaultPortOf(scheme);
        int? defaultShown = string.Equals(scheme, "file", StringComparison.OrdinalIgnoreCase) ? 0 : defaultPort;
        int? shown = written is null ? DefaultPortShown(defaultShown, flags) : WrittenPortShown(written.Value, defaultPort, flags);

        return shown?.ToString(CultureInfo.InvariantCulture);
    }

    private static int? DefaultPortShown(int? defaultPort, CurlUrlFlags flags) =>
        flags.HasFlag(CurlUrlFlags.DefaultPort) ? defaultPort : null;

    private static int? WrittenPortShown(int written, int? defaultPort, CurlUrlFlags flags) =>
        flags.HasFlag(CurlUrlFlags.NoDefaultPort) && defaultPort == written ? null : written;

    private static UrlPartResult Transformed(string? value, CurlUrlCode missing, CurlUrlFlags flags, CurlUrlPart part) =>
        value is null ? UrlPartResult.Failed(missing)
        : part == CurlUrlPart.Host && RefusedByIdn(value, flags)
            ? UrlPartResult.Failed(CurlUrlCode.BadHostname)
            : UrlPartText.Transform(value, flags, part);

    /// <summary>
    /// Whether <c>CURLU_PUNY2IDN</c> (without <c>CURLU_PUNYCODE</c>, <c>CURLU_URLDECODE</c> or
    /// <c>CURLU_URLENCODE</c>) meets a name with a label over 63 characters, which libcurl 8.22.0's IDN
    /// conversion refuses as <see cref="CurlUrlCode.BadHostname" />.
    /// </summary>
    private static bool RefusedByIdn(string host, CurlUrlFlags flags) =>
        flags.HasFlag(CurlUrlFlags.PunycodeToIdn)
        && (flags & (CurlUrlFlags.Punycode | CurlUrlFlags.UrlDecode | CurlUrlFlags.UrlEncode)) == 0
        && host.Split('.').Any(label => label.Length > MaxHostLabelLength);

    private static UrlPartResult ReadScheme(UrlHandleParts parts, CurlUrlFlags flags) =>
        flags.HasFlag(CurlUrlFlags.NoGuessScheme) && parts.SchemeGuessed
            ? UrlPartResult.Failed(CurlUrlCode.NoScheme)
            : UrlPartResult.FoundOr(parts.Scheme, CurlUrlCode.NoScheme);

    /// <summary>A bare <c>?</c> gives no query unless <c>CURLU_GET_EMPTY</c> asks for the empty one.</summary>
    private static UrlPartResult ReadQuery(UrlHandleParts parts, CurlUrlFlags flags) =>
        Transformed(Shown(parts.Query, flags), CurlUrlCode.NoQuery, flags, CurlUrlPart.Query);

    /// <summary>A bare <c>#</c> gives no fragment unless <c>CURLU_GET_EMPTY</c> asks for the empty one.</summary>
    private static UrlPartResult ReadFragment(UrlHandleParts parts, CurlUrlFlags flags) =>
        Transformed(ShownFragment(parts, flags), CurlUrlCode.NoFragment, flags, CurlUrlPart.Fragment);

    private static string? ShownFragment(UrlHandleParts parts, CurlUrlFlags flags) =>
        parts.EmptyFragmentSet ? parts.Fragment : Shown(parts.Fragment, flags);

    private static string? Shown(string? value, CurlUrlFlags flags) =>
        value is { Length: 0 } && !flags.HasFlag(CurlUrlFlags.GetEmpty) ? null : value;

    /// <summary>
    /// The whole URL as upstream's <c>curl_url_get(CURLUPART_URL)</c> builds it: a <c>file</c> URL
    /// from its path, query and fragment; any other from its scheme (<c>https</c> under
    /// <c>CURLU_DEFAULT_SCHEME</c> when none is set; left out under <c>CURLU_NO_GUESS_SCHEME</c> when
    /// guessed), login, host, port, path, query and fragment.
    /// </summary>
    private static UrlPartResult ReadUrl(UrlHandleParts parts, CurlUrlFlags flags)
    {
        string tail = TailOf(parts, flags);
        if (string.Equals(parts.Scheme, FileScheme, StringComparison.OrdinalIgnoreCase))
        {
            // A file URL with no path prints libcurl's NULL %s: "(nil)", measured on libcurl 8.22.0.
            return UrlPartResult.Found("file://" + (parts.Path is null ? NilPath + tail[1..] : tail));
        }

        if (parts.Host is null)
        {
            return UrlPartResult.Failed(CurlUrlCode.NoHost);
        }

        string? scheme = SchemeForUrl(parts, flags);

        return scheme is null ? UrlPartResult.Failed(CurlUrlCode.NoScheme) : NetworkUrl(parts, flags, scheme, tail);
    }

    /// <summary>The path, then the query and fragment when <see cref="Shown" /> shows them.</summary>
    private static string TailOf(UrlHandleParts parts, CurlUrlFlags flags) =>
        (parts.Path ?? "/") + Suffix('?', Shown(parts.Query, flags)) + Suffix('#', ShownFragment(parts, flags));

    /// <summary>The scheme set, else <c>https</c> under <c>CURLU_DEFAULT_SCHEME</c>, else <see langword="null" />.</summary>
    private static string? SchemeForUrl(UrlHandleParts parts, CurlUrlFlags flags) =>
        parts.Scheme ?? (flags.HasFlag(CurlUrlFlags.DefaultScheme) ? DefaultScheme : null);

    /// <summary>A URL that is not a <c>file</c> one, from its scheme, login, host and port and <paramref name="tail" />.</summary>
    private static UrlPartResult NetworkUrl(UrlHandleParts parts, CurlUrlFlags flags, string scheme, string tail)
    {
        UrlPartResult host = HostInUrl(parts, flags);
        if (host.Code != CurlUrlCode.Ok)
        {
            return host;
        }

        string schemeText = flags.HasFlag(CurlUrlFlags.NoGuessScheme) && parts.SchemeGuessed ? string.Empty : scheme + "://";

        return UrlPartResult.Found(
            schemeText + Login(parts, scheme) + host.Value + Suffix(':', PortText(parts.Port, scheme, flags)) + tail);
    }

    /// <summary>
    /// The host as the whole URL writes it: an IPv6 address with <c>%25</c> and its zone id, else the
    /// name escaped under <c>CURLU_URLENCODE</c>, else converted as <see cref="UrlPartText.Punycode" /> does.
    /// </summary>
    private static UrlPartResult HostInUrl(UrlHandleParts parts, CurlUrlFlags flags)
    {
        string host = parts.Host!;
        if (host.StartsWith('['))
        {
            return UrlPartResult.Found(parts.ZoneId is null ? host : $"{host[..^1]}%25{parts.ZoneId}]");
        }

        return flags.HasFlag(CurlUrlFlags.UrlEncode)
            ? UrlPartResult.Found(UrlPartText.Escape(host))
            : RefusedByIdn(host, flags) ? UrlPartResult.Failed(CurlUrlCode.BadHostname) : UrlPartText.Punycode(host, flags);
    }

    /// <summary>
    /// The login as the whole URL writes it: the options left out under a scheme libcurl supports
    /// whose handler takes none (no <c>PROTOPT_URLOPTIONS</c>), as <c>curl_url_get</c> does, so an
    /// <c>imap</c> URL changed to <c>https</c> loses its <c>;options</c>.
    /// </summary>
    private static string Login(UrlHandleParts parts, string scheme)
    {
        string? options = TakesLoginOptions(scheme) ? parts.Options : null;
        bool any = parts.User is not null || parts.Password is not null || options is not null;

        return any ? parts.User + Suffix(':', parts.Password) + Suffix(';', options) + "@" : string.Empty;
    }

    /// <summary>A scheme libcurl does not support (no handler to ask), or one of <see cref="SchemesWithLoginOptions" />.</summary>
    private static bool TakesLoginOptions(string scheme) =>
        SchemesWithLoginOptions.Contains(scheme) || !UrlHandleParts.IsSupportedScheme(scheme);

    private static string Suffix(char separator, string? value) => value is null ? string.Empty : separator + value;

    /// <summary>
    /// A whole URL: an absolute one is parsed; a relative one is resolved against the URL held, when the
    /// handle holds one (<see cref="UrlRelativeReference" />), then parsed, a blank or fragment-only one
    /// keeping an empty query (read with <c>CURLU_GET_EMPTY</c>), as libcurl 8.22.0's <c>redirect_url</c>
    /// keeps the handle's other parts; a blank one on a handle holding no URL is
    /// <see cref="CurlUrlCode.MalformedInput" />, as upstream's <c>set_url</c>.
    /// </summary>
    private CurlUrlCode SetUrl(string value, CurlUrlFlags flags)
    {
        if (HoldsControlByte(value))
        {
            return CurlUrlCode.MalformedInput;
        }

        if (UrlRelativeReference.IsAbsolute(value, flags))
        {
            return HoldsDisallowedSpace(value, flags) ? CurlUrlCode.MalformedInput : ParseAbsolute(value, flags);
        }

        return SetRelativeUrl(value, flags);
    }

    /// <summary>
    /// A whole URL that is not absolute: resolved against the URL held when the handle holds one, else
    /// <see cref="CurlUrlCode.MalformedInput" /> when blank or holding a space <c>junkscan</c> rejects,
    /// else parsed by <see cref="ParseWithoutScheme" />.
    /// </summary>
    private CurlUrlCode SetRelativeUrl(string value, CurlUrlFlags flags)
    {
        if (Get(CurlUrlPart.Url, HeldUrlFlags(value, flags), out string? current) == CurlUrlCode.Ok)
        {
            return Parse(UrlRelativeReference.Resolve(current!, value), flags & ~CurlUrlFlags.PathAsIs);
        }

        return value.Length == 0 || HoldsDisallowedSpace(value, flags) ? CurlUrlCode.MalformedInput : ParseWithoutScheme(value, flags);
    }

    private CurlUrlCode ParseAbsolute(string value, CurlUrlFlags flags)
    {
        if (!IsAcceptedScheme(value, flags))
        {
            return CurlUrlCode.UnsupportedScheme;
        }

        return LacksSlashAfterScheme(value) ? CurlUrlCode.BadSlashes : Parse(value, flags);
    }

    /// <summary>
    /// Whether <paramref name="value" />, a URL with a scheme other than <c>file</c>, has no <c>/</c> after the
    /// scheme&apos;s <c>:</c>, as <c>http:a</c> and <c>http:\a</c> have: upstream refuses those with
    /// <c>CURLUE_BAD_SLASHES</c> (BL-3197).
    /// </summary>
    private static bool LacksSlashAfterScheme(string value)
    {
        int colon = value.IndexOf(':', StringComparison.Ordinal);

        return !value.AsSpan(0, colon).Equals(FileScheme, StringComparison.OrdinalIgnoreCase)
            && !value.AsSpan(colon + 1).StartsWith("/", StringComparison.Ordinal);
    }

    /// <summary>
    /// Whether <paramref name="value" /> holds a control byte (below 0x20, or 0x7f) anywhere, which
    /// curl 8.22.0's <c>junkscan</c> rejects as <see cref="CurlUrlCode.MalformedInput" /> before
    /// <c>parseurl</c> reads the scheme, whatever the flags.
    /// </summary>
    private static bool HoldsControlByte(string value) =>
        value.AsSpan().IndexOfAnyInRange('\u0000', '\u001F') >= 0 || value.Contains('\u007F', StringComparison.Ordinal);

    /// <summary>
    /// Whether <paramref name="value" /> holds a space without <c>CURLU_ALLOW_SPACE</c>, which
    /// <c>junkscan</c> rejects too; a relative reference resolved against the URL held is exempt, as
    /// upstream's <c>redirect_url</c> encodes its spaces as <c>%20</c> before the scan.
    /// </summary>
    private static bool HoldsDisallowedSpace(string value, CurlUrlFlags flags) =>
        !flags.HasFlag(CurlUrlFlags.AllowSpace) && value.Contains(' ', StringComparison.Ordinal);

    /// <summary>
    /// The flags the held URL is read with to resolve <paramref name="relative" />: the set's own without
    /// <c>CURLU_NO_GUESS_SCHEME</c>, and <c>CURLU_GET_EMPTY</c> for a blank or fragment-only reference,
    /// which keeps an empty query.
    /// </summary>
    private static CurlUrlFlags HeldUrlFlags(string relative, CurlUrlFlags flags)
    {
        bool keepsTheQuery = relative.Length == 0 || relative[0] == '#';

        return (flags & ~CurlUrlFlags.NoGuessScheme) | (keepsTheQuery ? CurlUrlFlags.GetEmpty : CurlUrlFlags.None);
    }

    /// <summary>
    /// A URL that does not start with a scheme and a colon (<c>Curl_is_absolute_url</c> found none: it
    /// starts with no letter, a character no scheme holds ends it early, or it runs past
    /// <c>MAX_SCHEME_LEN</c>) is <see cref="CurlUrlCode.BadScheme" /> unless <c>CURLU_GUESS_SCHEME</c> or
    /// <c>CURLU_DEFAULT_SCHEME</c> is set, as upstream's <c>parseurl</c> answers before reading a host.
    /// </summary>
    private CurlUrlCode ParseWithoutScheme(string value, CurlUrlFlags flags)
    {
        if ((flags & (CurlUrlFlags.GuessScheme | CurlUrlFlags.DefaultScheme)) == 0)
        {
            return CurlUrlCode.BadScheme;
        }

        // Under CURLU_DEFAULT_SCHEME upstream's parseurl has the default scheme before it reads the host, so
        // text such as 1ab://a is the host 1ab with an empty port (BL-3295).
        return flags.HasFlag(CurlUrlFlags.DefaultScheme)
            ? Parse(DefaultScheme + "://" + value, flags & ~CurlUrlFlags.DefaultScheme)
            : Parse(value, flags);
    }

    /// <summary>
    /// Parses a whole URL with <see cref="CurlUrl" /> under <c>CURLU_PATH_AS_IS</c> and
    /// <c>CURLU_DISALLOW_USER</c>, its spaces read as <c>%20</c> under <c>CURLU_ALLOW_SPACE</c>, its
    /// path, query and fragment encoded under <c>CURLU_URLENCODE</c> (<see cref="UrlHandleParts.UrlEncoded" />),
    /// each <see cref="CurlUrlRejection" /> mapped to its <see cref="CurlUrlCode" />.
    /// </summary>
    private CurlUrlCode Parse(string value, CurlUrlFlags flags)
    {
        string text = flags.HasFlag(CurlUrlFlags.AllowSpace) ? value.Replace(" ", "%20", StringComparison.Ordinal) : value;
        if (!TryParseUnder(text, flags, out CurlUrl? url, out CurlUrlRejection rejection))
        {
            return RejectionCodes[(int)rejection];
        }

        UrlHandleParts newParts = UrlHandleParts.Of(url!);
        bool spaced = !ReferenceEquals(text, value) && !value.Contains("%20", StringComparison.Ordinal);
        newParts = spaced ? newParts.WithSpaces() : newParts;

        return Accept(flags, flags.HasFlag(CurlUrlFlags.UrlEncode) ? newParts.UrlEncoded() : newParts);
    }

    /// <summary>
    /// Parses <paramref name="text" /> under <c>CURLU_PATH_AS_IS</c>, <c>CURLU_DISALLOW_USER</c> and
    /// <c>CURLU_NO_AUTHORITY</c> as libcurl's own parser, a <c>file</c> URL keeping its backslashes and,
    /// without <c>CURLU_GUESS_SCHEME</c> or <c>CURLU_DEFAULT_SCHEME</c>, needing no <c>/</c> after
    /// <c>file:</c> (<see cref="CurlUrl.TryParseForUrlApi(string, bool, CurlUrlApiFlags, out CurlUrl, out CurlUrlRejection)" />).
    /// </summary>
    private static bool TryParseUnder(string text, CurlUrlFlags flags, out CurlUrl? url, out CurlUrlRejection rejection) =>
        CurlUrl.TryParseForUrlApi(
            text,
            flags.HasFlag(CurlUrlFlags.PathAsIs),
            new CurlUrlApiFlags(
                flags.HasFlag(CurlUrlFlags.DisallowUser),
                flags.HasFlag(CurlUrlFlags.NoAuthority),
                (flags & (CurlUrlFlags.GuessScheme | CurlUrlFlags.DefaultScheme)) != 0),
            out url,
            out rejection);

    /// <summary>
    /// A parsed URL: one with a guessed scheme (under <c>CURLU_GUESS_SCHEME</c>; <see cref="ParseWithoutScheme" />
    /// parses <c>CURLU_DEFAULT_SCHEME</c>'s text with <c>https://</c> in front) is kept; one with a scheme libcurl
    /// does not support is <see cref="CurlUrlCode.UnsupportedScheme" /> unless
    /// <c>CURLU_NON_SUPPORT_SCHEME</c>.
    /// </summary>
    private CurlUrlCode Accept(CurlUrlFlags flags, UrlHandleParts newParts)
    {
        bool supported = newParts.SchemeGuessed || flags.HasFlag(CurlUrlFlags.NonSupportScheme) || UrlHandleParts.IsSupportedScheme(newParts.Scheme!);

        return supported ? Keep(newParts) : CurlUrlCode.UnsupportedScheme;
    }

    /// <summary>
    /// Whether the scheme an absolute URL starts with, up to its first colon, is one libcurl supports or
    /// <c>CURLU_NON_SUPPORT_SCHEME</c> is set: upstream's <c>parseurl</c> answers
    /// <see cref="CurlUrlCode.UnsupportedScheme" /> otherwise, before it reads anything after the colon,
    /// so <c>about:config</c>, <c>mailto:x@y</c> and <c>example.com:80/x</c> fail there.
    /// </summary>
    private static bool IsAcceptedScheme(string value, CurlUrlFlags flags) =>
        flags.HasFlag(CurlUrlFlags.NonSupportScheme)
        || UrlHandleParts.IsSupportedScheme(value[..value.IndexOf(':', StringComparison.Ordinal)].ToLowerInvariant());

    private CurlUrlCode Keep(UrlHandleParts newParts)
    {
        parts = newParts;

        return CurlUrlCode.Ok;
    }

    private CurlUrlCode Keep(UrlSetResult result)
    {
        parts = result.Parts ?? parts;

        return result.Code;
    }
}
