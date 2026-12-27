using System.Formats.Asn1;
using System.Security.Cryptography;

using Curl.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Checks a PKCS#12 file's HMAC with the key RFC 7292 appendix B derives from the passphrase. The base class library's loader checks
/// it too, but refuses the right passphrase when that holds a surrogate pair (BL-7374).
/// </summary>
internal static class Pkcs12MacCheck
{
    private static readonly Dictionary<string, HashAlgorithmName> Hashes = new()
    {
        ["1.3.14.3.2.26"] = HashAlgorithmName.SHA1,
        ["2.16.840.1.101.3.4.2.1"] = HashAlgorithmName.SHA256,
        ["2.16.840.1.101.3.4.2.2"] = HashAlgorithmName.SHA384,
        ["2.16.840.1.101.3.4.2.3"] = HashAlgorithmName.SHA512,
    };

    /// <summary>Whether the file has a MAC of a hash known here, and the passphrase verifies it.</summary>
    public static bool Verifies(byte[] contents, string passphrase)
    {
        try
        {
            // MacData ::= SEQUENCE { mac SEQUENCE { AlgorithmIdentifier, OCTET STRING }, macSalt OCTET STRING, iterations INTEGER DEFAULT 1 }
            var (authenticatedSafe, pfx) = Pkcs12Structure.ReadAuthenticatedSafe(contents);
            var macData = pfx.ReadSequence();
            var digestInfo = macData.ReadSequence();
            if (!Hashes.TryGetValue(digestInfo.ReadSequence().ReadObjectIdentifier(), out var hash))
            {
                return false;
            }

            var expected = digestInfo.ReadOctetString();
            var salt = macData.ReadOctetString();
            var iterations = 1;
            if (macData.HasData && !macData.TryReadInt32(out iterations))
            {
                return false;
            }

            var key = CryptographicOperations.HashData(hash, []);
            Pkcs12KeyDerivation.Derive(hash, passphrase, salt, Math.Max(iterations, 1), Pkcs12KeyDerivation.MacKey, key);
            var isVerified = CryptographicOperations.FixedTimeEquals(CryptographicOperations.HmacData(hash, key, authenticatedSafe), expected);
            CryptographicOperations.ZeroMemory(key);
            return isVerified;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return false;
        }
    }
}
