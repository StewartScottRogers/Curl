using System.Collections.Frozen;
using System.Net.Security;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The highest OpenSSL security level, 0 to 5, at which each cipher suite, group and signature scheme is still offered,
/// as OpenSSL's <c>ssl_security_default_callback</c> decides it: levels 1 to 5 ask for 80, 112, 128, 192 and 256 bits of
/// security. Measured with curl 8.24.0 on OpenSSL 4.1.1 (BL-7075, ADR-1783).
/// </summary>
internal static class OfferedSecurityLevel
{
    // The smallest DHE prime a server may choose at levels 0 to 5; level 0 still refuses one under 1024 bits.
    private static readonly int[] MinimumDhPrimeBitsOfLevel = [1024, 1024, 2048, 3072, 7680, 15360];

    private static readonly FrozenDictionary<ushort, int> GroupLevels = new Dictionary<ushort, int>
    {
        [TlsNamedGroup.Ffdhe2048] = 2,
        [TlsNamedGroup.Secp256r1] = 3,
        [TlsNamedGroup.X25519] = 3,
        [TlsNamedGroup.BrainpoolP256r1] = 3,
        [TlsNamedGroup.BrainpoolP256r1Tls13] = 3,
        [TlsNamedGroup.Ffdhe3072] = 3,
        [TlsNamedGroup.Ffdhe4096] = 3,
        [TlsNamedGroup.Ffdhe6144] = 3,
        [TlsNamedGroup.MlKem512] = 3,
        [TlsNamedGroup.Secp384r1] = 4,
        [TlsNamedGroup.X448] = 4,
        [TlsNamedGroup.BrainpoolP384r1] = 4,
        [TlsNamedGroup.BrainpoolP384r1Tls13] = 4,
        [TlsNamedGroup.Ffdhe8192] = 4,
        [TlsNamedGroup.MlKem768] = 4,
        [TlsNamedGroup.SecP256r1MlKem768] = 4,
        [TlsNamedGroup.X25519MlKem768] = 4,
        [TlsNamedGroup.Secp521r1] = 5,
        [TlsNamedGroup.BrainpoolP512r1] = 5,
        [TlsNamedGroup.BrainpoolP512r1Tls13] = 5,
        [TlsNamedGroup.MlKem1024] = 5,
        [TlsNamedGroup.SecP384r1MlKem1024] = 5,
    }.ToFrozenDictionary();

    // A scheme is worth its hash, or an EdDSA or ML-DSA one its key. SHA-1's 63 bits reach no level above 0.
    private static readonly FrozenDictionary<ushort, int> SignatureSchemeLevels = new Dictionary<ushort, int>
    {
        [TlsSignatureScheme.RsaPkcs1Sha224] = 2,
        [TlsSignatureScheme.EcdsaSha224] = 2,
        [TlsSignatureScheme.DsaSha224] = 2,
        [TlsSignatureScheme.RsaPkcs1Sha256] = 3,
        [TlsSignatureScheme.EcdsaSecp256r1Sha256] = 3,
        [TlsSignatureScheme.DsaSha256] = 3,
        [TlsSignatureScheme.RsaPssRsaeSha256] = 3,
        [TlsSignatureScheme.RsaPssPssSha256] = 3,
        [TlsSignatureScheme.EcdsaBrainpoolP256r1Tls13Sha256] = 3,
        [TlsSignatureScheme.Ed25519] = 3,
        [TlsSignatureScheme.MlDsa44] = 3,
        [TlsSignatureScheme.RsaPkcs1Sha384] = 4,
        [TlsSignatureScheme.EcdsaSecp384r1Sha384] = 4,
        [TlsSignatureScheme.DsaSha384] = 4,
        [TlsSignatureScheme.RsaPssRsaeSha384] = 4,
        [TlsSignatureScheme.RsaPssPssSha384] = 4,
        [TlsSignatureScheme.EcdsaBrainpoolP384r1Tls13Sha384] = 4,
        [TlsSignatureScheme.Ed448] = 4,
        [TlsSignatureScheme.MlDsa65] = 4,
        [TlsSignatureScheme.RsaPkcs1Sha512] = 5,
        [TlsSignatureScheme.EcdsaSecp521r1Sha512] = 5,
        [TlsSignatureScheme.DsaSha512] = 5,
        [TlsSignatureScheme.RsaPssRsaeSha512] = 5,
        [TlsSignatureScheme.RsaPssPssSha512] = 5,
        [TlsSignatureScheme.EcdsaBrainpoolP512r1Tls13Sha512] = 5,
        [TlsSignatureScheme.MlDsa87] = 5,
    }.ToFrozenDictionary();

    /// <summary>
    /// Returns the highest level a cipher suite is offered at: 5 for a 256-bit cipher and 3 for a 128-bit one, but at most 3
    /// with a SHA-1 MAC and at most 2 without forward secrecy, and 0 for one with no encryption, an anonymous one or a CCM_8 one
    /// (measured with curl 8.24.0 and OpenSSL 3.5.10, BL-7420).
    /// </summary>
    /// <param name="cipherSuite">The suite's code point.</param>
    /// <returns>0, or 2 to 5.</returns>
    internal static int OfSuite(ushort cipherSuite)
    {
        var suite = (TlsCipherSuite)cipherSuite;
        var name = suite.ToString();
        if (IsOfferedAtLevelZeroOnly(name))
        {
            return 0;
        }

        if (name.StartsWith("TLS_RSA_", StringComparison.Ordinal))
        {
            return 2;
        }

        return OpenSslCipherString.StrengthBitsOf(suite) switch
        {
            256 when !name.EndsWith("_SHA", StringComparison.Ordinal) => 5,
            112 => 2,
            _ => 3,
        };
    }

    private static bool IsOfferedAtLevelZeroOnly(string name) =>
        name.Contains("_NULL_", StringComparison.Ordinal) || name.Contains("_anon_", StringComparison.Ordinal) || name.EndsWith("_CCM_8", StringComparison.Ordinal) || name.Contains("_CCM_8_", StringComparison.Ordinal);

    /// <summary>Returns the highest level a group is offered at.</summary>
    /// <param name="group">The group's code point.</param>
    /// <returns>2 to 5, or 0 for a group Curl never offers.</returns>
    internal static int OfGroup(ushort group) => GroupLevels.GetValueOrDefault(group);

    /// <summary>Returns the highest level a signature scheme is offered at.</summary>
    /// <param name="scheme">The scheme's code point.</param>
    /// <returns>2 to 5, or 0 for a SHA-1 scheme or one Curl never offers.</returns>
    internal static int OfSignatureScheme(ushort scheme) => SignatureSchemeLevels.GetValueOrDefault(scheme);

    /// <summary>Returns the length of the smallest DHE prime a TLS 1.2 server may choose at a level.</summary>
    /// <param name="securityLevel">The level, 0 to 5.</param>
    /// <returns>The length in bits.</returns>
    internal static int MinimumDhPrimeBits(int securityLevel) => MinimumDhPrimeBitsOfLevel[securityLevel];
}
