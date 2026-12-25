using System.Collections.Frozen;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Reads curl's <c>--curves</c> value as LibreSSL 4.4.1's <c>SSL_CTX_set1_groups_list</c> reads it, for the HTTP/3 hello of
/// curl.se's Windows build (measured with curl 8.24.0, BL-7322, BL-7330, ADR-1923): names matched with their case, separated by <c>:</c>
/// alone, with no prefixes and no <c>DEFAULT</c>. A repeated group is offered again, and the first two groups each need a key share,
/// which LibreSSL cannot make for groups 1 to 13 hexadecimal (<see cref="TlsNamedGroup.CanLibreSslShare" />).
/// </summary>
internal static class LibreSslGroupList
{
    private const int KeyShareCount = 2;

    // Every name LibreSSL has for a group.
    private static readonly FrozenDictionary<string, ushort> GroupsByName = new Dictionary<string, ushort>(StringComparer.Ordinal)
    {
        ["sect163k1"] = 0x0001,
        ["K-163"] = 0x0001,
        ["sect163r1"] = 0x0002,
        ["sect163r2"] = 0x0003,
        ["B-163"] = 0x0003,
        ["sect193r1"] = 0x0004,
        ["sect193r2"] = 0x0005,
        ["sect233k1"] = 0x0006,
        ["K-233"] = 0x0006,
        ["sect233r1"] = 0x0007,
        ["B-233"] = 0x0007,
        ["sect239k1"] = 0x0008,
        ["sect283k1"] = 0x0009,
        ["K-283"] = 0x0009,
        ["sect283r1"] = 0x000a,
        ["B-283"] = 0x000a,
        ["sect409k1"] = 0x000b,
        ["K-409"] = 0x000b,
        ["sect409r1"] = 0x000c,
        ["B-409"] = 0x000c,
        ["sect571k1"] = 0x000d,
        ["K-571"] = 0x000d,
        ["sect571r1"] = 0x000e,
        ["B-571"] = 0x000e,
        ["secp160k1"] = 0x000f,
        ["secp160r1"] = 0x0010,
        ["secp160r2"] = 0x0011,
        ["secp192k1"] = 0x0012,
        ["prime192v1"] = 0x0013,
        ["P-192"] = 0x0013,
        ["secp224k1"] = TlsNamedGroup.Secp224k1,
        ["secp224r1"] = TlsNamedGroup.Secp224r1,
        ["P-224"] = TlsNamedGroup.Secp224r1,
        ["secp256k1"] = TlsNamedGroup.Secp256k1,
        ["brainpoolP256r1"] = TlsNamedGroup.BrainpoolP256r1,
        ["brainpoolP384r1"] = TlsNamedGroup.BrainpoolP384r1,
        ["brainpoolP512r1"] = TlsNamedGroup.BrainpoolP512r1,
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
