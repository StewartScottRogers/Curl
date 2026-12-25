using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

using Curl.Cryptography;

namespace Curl.Networking;

/// <summary>
/// The PBMAC1 of a PKCS#12 file (RFC 9579), which <c>openssl pkcs12 -export -pbmac1_pbkdf2</c> writes: an HMAC over the file's safes
/// under a key PBKDF2 derives from the passphrase. The BCL's PKCS#12 loader refuses such a file, so the MAC is checked here
/// (ADR-1912). Every refusal carries the text curl 8.24.0's OpenSSL build prints, measured with OpenSSL 3.5.10 and 4.1.1.
/// </summary>
internal sealed class Pkcs12Pbmac1
{
    private const string Pbmac1Oid = "1.2.840.113549.1.5.14";

    private const string Pbkdf2Oid = "1.2.840.113549.1.5.12";

    // The lengths of a derived key, in bytes, that OpenSSL takes: RFC 9579 section 9 rejects one below 20.
    private const int ShortestKey = 20;

    private const int LongestKey = 64;

    // Each HMAC the PBKDF2 or the MAC may name. RFC 9579 asks for the SHA-2 ones; OpenSSL takes any it has.
    private static readonly Dictionary<string, HashAlgorithmName> Hmacs = new()
    {
        ["1.2.840.113549.2.6"] = HashAlgorithmName.MD5,
        ["1.2.840.113549.2.7"] = HashAlgorithmName.SHA1,
        ["1.2.840.113549.2.8"] = new("SHA224"),
        ["1.2.840.113549.2.9"] = HashAlgorithmName.SHA256,
        ["1.2.840.113549.2.10"] = HashAlgorithmName.SHA384,
        ["1.2.840.113549.2.11"] = HashAlgorithmName.SHA512,
        ["1.2.840.113549.2.12"] = new("SHA512/224"),
        ["1.2.840.113549.2.13"] = new("SHA512/256"),
        ["2.16.840.1.101.3.4.2.13"] = new("SHA3-224"),
        ["2.16.840.1.101.3.4.2.14"] = HashAlgorithmName.SHA3_256,
        ["2.16.840.1.101.3.4.2.15"] = HashAlgorithmName.SHA3_384,
        ["2.16.840.1.101.3.4.2.16"] = HashAlgorithmName.SHA3_512,
    };

    private readonly byte[] _authenticatedSafe;

    private readonly AsnReader _pfx;

    private readonly AsnReader _macData;

    private readonly AsnReader _digestInfo;

    private readonly AsnReader _algorithm;

    private Pkcs12Pbmac1(byte[] authenticatedSafe, AsnReader pfx, AsnReader macData, AsnReader digestInfo, AsnReader algorithm)
    {
        _authenticatedSafe = authenticatedSafe;
        _pfx = pfx;
        _macData = macData;
        _digestInfo = digestInfo;
        _algorithm = algorithm;
    }

    /// <summary>Finds the PBMAC1 of a PKCS#12 file.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>The PBMAC1, not checked yet, or <see langword="null" /> when the file has no MAC or another kind, or is malformed before it.</returns>
    public static Pkcs12Pbmac1? FindIn(byte[] contents)
    {
        try
        {
            // MacData ::= SEQUENCE { mac SEQUENCE { AlgorithmIdentifier, OCTET STRING }, macSalt OCTET STRING, iterations INTEGER DEFAULT 1 }
            var (authenticatedSafe, pfx) = Pkcs12Structure.ReadAuthenticatedSafe(contents);
            if (!pfx.HasData)
            {
                return null;
            }

            var macData = pfx.ReadSequence();
            var digestInfo = macData.ReadSequence();
            var algorithm = digestInfo.ReadSequence();
            return algorithm.ReadObjectIdentifier() == Pbmac1Oid ? new(authenticatedSafe, pfx, macData, digestInfo, algorithm) : null;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return null;
        }
    }

    /// <summary>Checks the MAC, once.</summary>
    /// <param name="name">The file's name, for the message.</param>
    /// <param name="passphrase">The passphrase, <see langword="null" /> for none, which is the same as an empty one here.</param>
    /// <returns><see langword="null" /> when the passphrase gives the file's MAC, or else the message curl prints.</returns>
    public string? Refusal(string name, string? passphrase)
    {
        byte[] expected;
        try
        {
            expected = _digestInfo.ReadOctetString();
            ReadUnusedSaltAndIterations(_macData);
            _digestInfo.ThrowIfNotEmpty();
            _macData.ThrowIfNotEmpty();
            _pfx.ThrowIfNotEmpty();
        }
        catch (AsnContentException)
        {
            return TlsFailureMessages.OpenSslPkcs12NotRead(name);
        }

        try
        {
            return RefusalUnderParameters(expected, passphrase ?? string.Empty);
        }
        catch (AsnContentException)
        {
            return TlsFailureMessages.OpenSslPkcs12MacParametersMalformed;
        }
    }

    // RFC 9579 section 4: a PBMAC1 has both in its own parameters, and those of MacData are ignored.
    private static void ReadUnusedSaltAndIterations(AsnReader macData)
    {
        macData.ReadOctetString();
        if (macData.HasData)
        {
            macData.ReadInteger();
        }
    }

    // PBMAC1-params ::= SEQUENCE { keyDerivationFunc AlgorithmIdentifier, messageAuthScheme AlgorithmIdentifier }
    private string? RefusalUnderParameters(byte[] expected, string passphrase)
    {
        var parameters = _algorithm.ReadSequence();
        var derivation = parameters.ReadSequence();
        var macHash = HmacNamedBy(parameters.ReadSequence());
        parameters.ThrowIfNotEmpty();
        if (derivation.ReadObjectIdentifier() != Pbkdf2Oid)
        {
            return TlsFailureMessages.OpenSslPkcs12MacDerivationUnknown;
        }

        var (salt, iterations, keyLength, pseudorandomFunction) = ReadPbkdf2Parameters(derivation.ReadSequence());
        return HmacRefusal(macHash)
            ?? DerivationRefusal(salt, keyLength, pseudorandomFunction, iterations)
            ?? (IsMac(expected, macHash!.Value, pseudorandomFunction!.Value, passphrase, salt!, (int)iterations, (int)keyLength)
                ? null
                : TlsFailureMessages.OpenSslPkcs12PassphraseBad);
    }

    private static string? DerivationRefusal(byte[]? salt, BigInteger keyLength, HashAlgorithmName? pseudorandomFunction, BigInteger iterations) =>
        SaltOrKeyLengthRefusal(salt, keyLength) ?? HmacRefusal(pseudorandomFunction) ?? IterationsRefusal(iterations);

    private static string? SaltOrKeyLengthRefusal(byte[]? salt, BigInteger keyLength) =>
        salt is null || keyLength < ShortestKey || keyLength > LongestKey ? TlsFailureMessages.OpenSslPkcs12NotParsed : null;

    private static string? HmacRefusal(HashAlgorithmName? hash) => hash is null ? TlsFailureMessages.OpenSslPkcs12EncryptionUnsupported : null;

    // PBKDF2-params ::= SEQUENCE { salt CHOICE { OCTET STRING, AlgorithmIdentifier }, iterationCount INTEGER, keyLength INTEGER OPTIONAL,
    // prf AlgorithmIdentifier DEFAULT hmacWithSHA1 }. The salt is null when it names a source, the hash when it is unknown.
    private static (byte[]? Salt, BigInteger Iterations, BigInteger KeyLength, HashAlgorithmName? PseudorandomFunction) ReadPbkdf2Parameters(AsnReader pbkdf2)
    {
        byte[]? salt = null;
        if (pbkdf2.PeekTag() == Asn1Tag.Sequence)
        {
            pbkdf2.ReadSequence();
        }
        else
        {
            salt = pbkdf2.ReadOctetString();
        }

        var iterations = pbkdf2.ReadInteger();
        var keyLength = pbkdf2.HasData && pbkdf2.PeekTag() == Asn1Tag.Integer ? pbkdf2.ReadInteger() : 0;
        var pseudorandomFunction = pbkdf2.HasData ? HmacNamedBy(pbkdf2.ReadSequence()) : HashAlgorithmName.SHA1;
        pbkdf2.ThrowIfNotEmpty();
        return (salt, iterations, keyLength, pseudorandomFunction);
    }

    // OpenSSL takes any parameters beside the name, which HMAC has none of.
    private static HashAlgorithmName? HmacNamedBy(AsnReader algorithm) =>
        Hmacs.TryGetValue(algorithm.ReadObjectIdentifier(), out var hash) ? hash : null;

    private static string? IterationsRefusal(BigInteger iterations) =>
        iterations.Sign < 0 ? TlsFailureMessages.OpenSslPkcs12MacIterationsNegative
        : iterations.IsZero || iterations > int.MaxValue ? TlsFailureMessages.OpenSslPkcs12MacIterationsInvalid
        : null;

    private bool IsMac(byte[] expected, HashAlgorithmName macHash, HashAlgorithmName pseudorandomFunction, string passphrase, byte[] salt, int iterations, int keyLength)
    {
        // RFC 9579 section 6: the passphrase is UTF-8 without a terminating null, unlike PKCS#12's own derivation.
        var password = Encoding.UTF8.GetBytes(passphrase);
        var key = new byte[keyLength];
        var mac = new byte[HmacByHashName.HashSize(macHash)];
        try
        {
            Pbkdf2.DeriveKey(pseudorandomFunction, password, salt, iterations, key);
            HmacByHashName.HashData(macHash, key, _authenticatedSafe, mac);
            return CryptographicOperations.FixedTimeEquals(mac, expected);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
            CryptographicOperations.ZeroMemory(key);
        }
    }
}
