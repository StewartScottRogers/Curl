using System.Collections.Frozen;

namespace Curl.Cli;

/// <summary>
/// Reads the value of <c>--proto</c> and <c>--proto-redir</c> into the set of schemes it allows, and the
/// value of <c>--proto-default</c> into one scheme, with curl 8.22.0's syntax and refusals.
/// </summary>
/// <remarks>
/// <para>
/// A set value is a comma-separated list read left to right. <c>--proto</c> starts from every scheme in
/// <see cref="KnownSchemes"/> and, with extensions on, every scheme they serve (BL-6411, ADR-1545);
/// <c>--proto-redir</c> starts from curl's redirect set, <see cref="DefaultRedirectSchemes"/> (curl 8.24.0, BL-7530).
/// Neither keeps what an earlier occurrence of the option left. Empty items are skipped. An item may
/// start with one modifier: <c>+</c> adds the scheme (the same as none), <c>-</c> removes it, <c>=</c> makes it
/// the only one. The name after the modifier is matched case-insensitively, and <c>all</c> stands for every
/// known scheme, except that for <c>--proto-redir</c> it stands for curl's schemes only, so an extension's scheme is
/// allowed on a redirect only when named (ADR-2013). The first name curl does not know ends the reading: the caller refuses the option with
/// <see cref="CommandLineRefusal.UnrecognizedProtocol(string, string, bool)"/>, repeating at most the name's
/// first 31 characters. A value that leaves the set empty is refused as badly used.
/// </para>
/// <para>
/// Measured against the Windows curl 8.22.0 on 2026-10-13 (BL-2143, AF-0184): <c>x</c>, <c>http,bogus</c>,
/// <c>=bogus</c>, <c>-bogus</c>, <c>x,-all</c>, <c>ipfs</c>, <c>rtmp</c> and <c>smb</c> print
/// <c>curl: unrecognized protocol '&lt;name&gt;'</c>, then <c>is badly used here</c> and the try-help line, and
/// exit 2 sending nothing, for <c>--proto-redir</c> too; <c>++http</c> repeats <c>+http</c>, <c>+</c> and
/// <c>=,http</c> repeat <c>''</c>, and a long name is cut to 31 characters; <c>-s</c> drops the first line and
/// <c>-sS</c> keeps it; <c>HTTP</c> is taken. curl 8.21.0 only warned and went on (BL-522).
/// </para>
/// <para>
/// <c>smb</c> and <c>smbs</c> are unrecognized here on every platform, as curl 8.23.0 dropped SMB: the 8.23.0
/// Schannel reference printed <c>curl: unrecognized protocol 'smb'</c>, <c>curl: option --proto: is badly used here</c>
/// and the try-help line for <c>--proto =smb</c> and exited 2 on 2026-12-02 (BL-6189, ADR-1528).
/// </para>
/// </remarks>
internal static class CommandLineProtocolSet
{
    /// <summary>The longest name curl 8.22.0 repeats in its unrecognized-protocol line.</summary>
    private const int LongestRepeatedName = 31;

    /// <summary>
    /// The schemes curl 8.21.0 knows for these options: the <c>Protocols:</c> line of the Windows (Schannel)
    /// build's <c>curl -V</c>, less <c>ipfs</c> and <c>ipns</c>, which that build's curl tool handles itself and
    /// its libcurl does not know
    /// The same set on every platform, so a command line reads the same everywhere
    /// (ADR-0189).
    /// </summary>
    internal static FrozenSet<string> KnownSchemes { get; } = FrozenSet.Create(
        StringComparer.OrdinalIgnoreCase,
        "dict", "file", "ftp", "ftps", "gopher", "gophers", "http", "https", "imap", "imaps", "ldap", "ldaps",
        "mqtt", "mqtts", "pop3", "pop3s", "rtsp", "scp", "sftp", "smtp", "smtps", "telnet", "tftp", "ws",
        "wss");

    /// <summary>
    /// The schemes <c>--proto</c>, <c>--proto-redir</c> and <c>--proto-default</c> know:
    /// <see cref="KnownSchemes"/> less <c>smb</c> and <c>smbs</c>, which curl 8.22.0 refuses there as
    /// unrecognized or unsupported (BL-3888, BL-3889).
    /// </summary>
    private static FrozenSet<string> ProtoSchemes { get; } =
        KnownSchemes;

    /// <summary>The schemes a redirect may go to when <c>--proto-redir</c> says nothing else, curl's <c>redir_protos</c>.</summary>
    private static FrozenSet<string> DefaultRedirectSchemes { get; } = FrozenSet.Create(StringComparer.Ordinal, "http", "https", "ftp", "ftps");

    /// <summary>
    /// Reads a <c>--proto</c> or <c>--proto-redir</c> value into the schemes it allows, stopping at the first
    /// name curl does not know.
    /// </summary>
    /// <param name="value">The value exactly as given.</param>
    /// <param name="extensionSchemes">The schemes the extensions serve, which the value may name beside curl's own (BL-6411); none when extensions are off, so such a name is unrecognized as in curl.</param>
    /// <param name="forRedirects">Whether the value is <c>--proto-redir</c>'s, which starts from curl's redirect set.</param>
    /// <param name="unrecognizedName">
    /// The first name curl does not know, without its modifier and cut to its first 31 characters, as curl
    /// repeats it; <see langword="null"/> when every name is known.
    /// </param>
    /// <returns>
    /// The allowed schemes, lowercase; <see langword="null"/> when a name is unrecognized or the value leaves none.
    /// </returns>
    internal static FrozenSet<string>? Read(string value, IReadOnlyList<string> extensionSchemes, bool forRedirects, out string? unrecognizedName)
    {
        FrozenSet<string> known = SchemesWith(extensionSchemes);
        (FrozenSet<string> start, FrozenSet<string> everyScheme) = StartAndAllOf(forRedirects, known);
        HashSet<string> allowed = new(start, StringComparer.Ordinal);
        unrecognizedName = null;
        foreach (string item in value.Split(','))
        {
            unrecognizedName = item.Length == 0 ? null : ApplyItem(allowed, known, everyScheme, item);
            if (unrecognizedName is not null)
            {
                return null;
            }
        }

        return allowed.Count == 0 ? null : allowed.ToFrozenSet(StringComparer.Ordinal);
    }

    /// <summary>What a value starts from and what <c>all</c> stands for in it: for <c>--proto</c> every known scheme twice.</summary>
    private static (FrozenSet<string> Start, FrozenSet<string> All) StartAndAllOf(bool forRedirects, FrozenSet<string> known) =>
        forRedirects ? (DefaultRedirectSchemes, ProtoSchemes) : (known, known);

    /// <summary>The schemes <c>--proto</c> and <c>--proto-redir</c> know: curl's, and the extensions' in lowercase (BL-6411).</summary>
    private static FrozenSet<string> SchemesWith(IReadOnlyList<string> extensionSchemes) =>
        extensionSchemes.Count == 0
            ? ProtoSchemes
            : ProtoSchemes.Concat(extensionSchemes.Select(static scheme => scheme.ToLowerInvariant())).ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The lowercase name of a known scheme, for <c>--proto-default</c>; <see langword="null"/> for a name
    /// curl 8.21.0 does not know, <c>all</c>, <c>smb</c> and <c>smbs</c> included, which it refuses as
    /// unsupported (BL-3889).
    /// </summary>
    /// <param name="name">The value exactly as given.</param>
    /// <returns>The scheme, lowercase, or <see langword="null"/>.</returns>
    internal static string? KnownScheme(string name) => FindIn(ProtoSchemes, name);

    /// <summary>
    /// The lowercase name of a scheme in <see cref="KnownSchemes"/>, <c>smb</c> and <c>smbs</c> included: the
    /// scheme table libcurl's <c>Curl_get_scheme</c> reads, which unit1627 checks; <see langword="null"/> for
    /// any other name.
    /// </summary>
    /// <param name="name">The scheme, in any case.</param>
    /// <returns>The scheme, lowercase, or <see langword="null"/>.</returns>
    internal static string? SchemeLibcurlNames(string name) => FindIn(KnownSchemes, name) ?? FindIn(DroppedSchemes, name);

    /// <summary>The schemes curl 8.23.0 dropped but unit1627's scheme table, upstream data not yet re-measured, still holds.</summary>
    private static FrozenSet<string> DroppedSchemes { get; } = FrozenSet.Create(StringComparer.OrdinalIgnoreCase, "smb", "smbs");

    private static string? FindIn(FrozenSet<string> schemes, string name) =>
        schemes.TryGetValue(name, out string? scheme) ? scheme : null;

    /// <summary>
    /// Applies one non-empty item to <paramref name="allowed"/>, or returns its name, as curl repeats it, when
    /// curl does not know it.
    /// </summary>
    private static string? ApplyItem(HashSet<string> allowed, FrozenSet<string> known, FrozenSet<string> everyScheme, string item)
    {
        char modifier = SplitModifier(item, out string name);
        if (string.Equals(name, "all", StringComparison.OrdinalIgnoreCase))
        {
            ApplyToAll(allowed, everyScheme, modifier);
            return null;
        }

        if (!known.TryGetValue(name, out string? scheme))
        {
            return name[..Math.Min(name.Length, LongestRepeatedName)];
        }

        ApplyToScheme(allowed, modifier, scheme);
        return null;
    }

    /// <summary>
    /// The item's one leading <c>+</c>, <c>-</c> or <c>=</c>, or <c>+</c> when it has none, with
    /// <paramref name="name"/> set to the rest.
    /// </summary>
    private static char SplitModifier(string item, out string name)
    {
        if (item[0] is '+' or '-' or '=')
        {
            name = item[1..];
            return item[0];
        }

        name = item;
        return '+';
    }

    private static void ApplyToScheme(HashSet<string> allowed, char modifier, string scheme)
    {
        if (modifier == '-')
        {
            allowed.Remove(scheme);
            return;
        }

        if (modifier == '=')
        {
            allowed.Clear();
        }

        allowed.Add(scheme);
    }

    private static void ApplyToAll(HashSet<string> allowed, FrozenSet<string> everyScheme, char modifier)
    {
        if (modifier == '-')
        {
            allowed.Clear();
        }
        else
        {
            allowed.UnionWith(everyScheme);
        }
    }
}
