using System.Collections.Frozen;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Reads curl's <c>--curves</c> value as LibreSSL 4.4.1's <c>SSL_CTX_set1_groups_list</c> reads it, for the HTTP/3 hello of
/// curl.se's Windows build (measured with curl 8.24.0, BL-7322, ADR-1923): names matched with their case, separated by <c>:</c>
/// alone, with no prefixes and no <c>DEFAULT</c>. A repeated group is offered again, and the first two groups each get a key share.
/// </summary>
internal static class LibreSslGroupList
{
    private const int KeyShareCount = 2;

    // LibreSSL's names for the groups Curl.Tls has a TLS 1.3 key share for.
    private static readonly FrozenDictionary<string, ushort> GroupsByName = new Dictionary<string, ushort>(StringComparer.Ordinal)
    {
        ["X25519MLKEM768"] = TlsNamedGroup.X25519MlKem768,
        ["X25519"] = TlsNamedGroup.X25519,
        ["P-256"] = TlsNamedGroup.Secp256r1,
        ["prime256v1"] = TlsNamedGroup.Secp256r1,
        ["P-384"] = TlsNamedGroup.Secp384r1,
        ["secp384r1"] = TlsNamedGroup.Secp384r1,
        ["P-521"] = TlsNamedGroup.Secp521r1,
        ["secp521r1"] = TlsNamedGroup.Secp521r1,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    /// <summary>Reads a <c>--curves</c> value.</summary>
    /// <param name="value">The value, verbatim.</param>
    /// <returns>The groups to offer and the ones to send a key share for, or <see langword="null" /> when an entry is not one of the names.</returns>
    public static OfferedGroups? Parse(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var groups = new List<ushort>();
        foreach (var name in value.Split(':'))
        {
            if (!GroupsByName.TryGetValue(name, out var group))
            {
                return null;
            }

            groups.Add(group);
        }

        return new OfferedGroups(groups, [.. groups.Take(KeyShareCount)]);
    }
}
