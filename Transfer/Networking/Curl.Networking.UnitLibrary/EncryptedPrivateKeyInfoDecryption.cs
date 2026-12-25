using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Text;

using Curl.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Decrypts a PKCS #8 <c>EncryptedPrivateKeyInfo</c> (an <c>ENCRYPTED PRIVATE KEY</c> PEM
/// block, RFC 5958 section 3) to the <c>PrivateKeyInfo</c> it holds: the BCL decrypts PKCS #8 only into the RSA,
/// EC and other key types it holds itself (ADR-0354), and takes other ciphers than curl's libraries (ADR-1934). It takes PBES2 (RFC 8018 section 6.2)
/// with PBKDF2 over HMAC-SHA-1, -256, -384 or -512 and a cipher of <see cref="Pbes2Cipher" />, which covers
/// what <c>openssl pkcs8 -topk8</c> and <c>openssl genpkey</c> write, and PKCS#12's own SHA-1 schemes with three-key and two-key triple DES (RFC 7292 appendix C), which older tools write (ADR-1891).
/// The schemes and ciphers of OpenSSL's legacy provider are refused, as curl's OpenSSL build refuses them, unless they are asked for,
/// as its LibreSSL build takes them (<see cref="LegacyPasswordEncryption" />, ADR-1932).
/// </summary>
internal static class EncryptedPrivateKeyInfoDecryption
{
    /// <summary>The PBES2 encryption scheme (RFC 8018 section 6.2), whose parameters name the cipher.</summary>
    public const string Pbes2Oid = "1.2.840.113549.1.5.13";

    private const string Pbkdf2Oid = "1.2.840.113549.1.5.12";

    private const int DesBlockLength = 8;

    // pbeWithSHAAnd3-KeyTripleDES-CBC and pbeWithSHAAnd2-KeyTripleDES-CBC, with their key lengths in bytes.
    private static readonly Dictionary<string, int> Pkcs12TripleDesKeyLengths = new()
    {
        ["1.2.840.113549.1.12.1.3"] = 24,
        ["1.2.840.113549.1.12.1.4"] = 16,
    };

    // RFC 8018 appendix B.1: the PRF is HMAC-SHA-1 when the parameters name none.
    private static readonly Dictionary<string, HashAlgorithmName> Prfs = new()
    {
        ["1.2.840.113549.2.7"] = HashAlgorithmName.SHA1,
        ["1.2.840.113549.2.9"] = HashAlgorithmName.SHA256,
        ["1.2.840.113549.2.10"] = HashAlgorithmName.SHA384,
        ["1.2.840.113549.2.11"] = HashAlgorithmName.SHA512,
    };

    /// <summary>Decrypts the <c>EncryptedPrivateKeyInfo</c> of a <c>--key</c> file if the library has its scheme and cipher (ADR-1934).</summary>
    /// <param name="library">The library to decrypt as.</param>
    /// <param name="encryptedPrivateKeyInfo">The DER (or BER) of the <c>EncryptedPrivateKeyInfo</c>.</param>
    /// <param name="passphrase">The passphrase.</param>
    /// <returns>The <c>PrivateKeyInfo</c> it holds.</returns>
    /// <exception cref="CryptographicException">
    /// The structure is malformed, the library does not have its scheme or cipher, or the passphrase is wrong.
    /// </exception>
    public static byte[] DecryptAs(ClientCertificateLibrary library, byte[] encryptedPrivateKeyInfo, string passphrase)
    {
        RequireThat(
            library != ClientCertificateLibrary.LibreSsl || Pkcs12EncryptionSchemes.LibreSslTakesKey(encryptedPrivateKeyInfo),
            "LibreSSL does not have the scheme of the encrypted private key.");
        return Decrypt(encryptedPrivateKeyInfo, passphrase, withLegacySchemes: library != ClientCertificateLibrary.OpenSsl);
    }

    /// <summary>Decrypts an <c>EncryptedPrivateKeyInfo</c> with the <c>--pass</c> passphrase.</summary>
    /// <param name="encryptedPrivateKeyInfo">The DER (or BER) of the <c>EncryptedPrivateKeyInfo</c>.</param>
    /// <param name="passphrase">
    /// The passphrase, whose UTF-8 bytes are PBKDF2's password and whose UTF-16 ones PKCS#12's. PKCS#12's schemes take an empty one
    /// for a terminating null character or, in the files of some tools, for nothing, so both are tried.
    /// </param>
    /// <param name="withLegacySchemes">Whether to take the legacy schemes and ciphers too, as LibreSSL does.</param>
    /// <returns>The <c>PrivateKeyInfo</c> it holds.</returns>
    /// <exception cref="CryptographicException">
    /// The structure is malformed, its scheme is not one of the above, or the passphrase is wrong.
    /// </exception>
    public static byte[] Decrypt(byte[] encryptedPrivateKeyInfo, string passphrase, bool withLegacySchemes = false)
    {
        return passphrase.Length == 0 && DecryptedToSequenceOrNothing(encryptedPrivateKeyInfo, passphrase, withLegacySchemes) is { } content
            ? content
            : DecryptWith(encryptedPrivateKeyInfo, passphrase.Length == 0 ? null : passphrase, withLegacySchemes);
    }

    // A key and a safe are each a SEQUENCE, which tells the right password from one whose padding is right by chance.
    private static byte[]? DecryptedToSequenceOrNothing(byte[] encryptedPrivateKeyInfo, string passphrase, bool withLegacySchemes)
    {
        try
        {
            var content = DecryptWith(encryptedPrivateKeyInfo, passphrase, withLegacySchemes);
            new AsnReader(content, AsnEncodingRules.BER).ReadSequence();
            return content;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return null;
        }
    }

    private static byte[] DecryptWith(byte[] encryptedPrivateKeyInfo, string? passphrase, bool withLegacySchemes)
    {
        try
        {
            return DecryptInfo(encryptedPrivateKeyInfo, passphrase, withLegacySchemes);
        }
        catch (Exception exception) when (exception is AsnContentException or KeyNotFoundException or ArgumentException)
        {
            throw new CryptographicException("The encrypted private key is malformed or of an unsupported scheme.", exception);
        }
    }

    // EncryptedPrivateKeyInfo ::= SEQUENCE { encryptionAlgorithm AlgorithmIdentifier, encryptedData OCTET STRING }.
    private static byte[] DecryptInfo(byte[] encryptedPrivateKeyInfo, string? passphrase, bool withLegacySchemes)
    {
        var reader = new AsnReader(encryptedPrivateKeyInfo, AsnEncodingRules.BER);
        var info = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        var algorithm = info.ReadSequence();
        var scheme = algorithm.ReadObjectIdentifier();
        var parameters = algorithm.ReadSequence();
        algorithm.ThrowIfNotEmpty();
        var encryptedData = info.ReadOctetString();
        info.ThrowIfNotEmpty();
        return scheme == Pbes2Oid ? DecryptPbes2(parameters, encryptedData, Encoding.UTF8.GetBytes(passphrase ?? string.Empty), withLegacySchemes)
            : withLegacySchemes && LegacyPasswordEncryption.IsKnown(scheme) ? DecryptLegacy(scheme, parameters, encryptedData, passphrase)
            : DecryptPkcs12TripleDes(parameters, encryptedData, passphrase, Pkcs12TripleDesKeyLengths[scheme]);
    }

    // PBEParameter, which PBES1 and PKCS#12's schemes share: SEQUENCE { salt OCTET STRING, iterationCount INTEGER }.
    private static byte[] DecryptLegacy(string scheme, AsnReader parameters, byte[] encryptedData, string? passphrase)
    {
        var salt = parameters.ReadOctetString();
        var iterations = ReadIterationCount(parameters);
        parameters.ThrowIfNotEmpty();
        return LegacyPasswordEncryption.Decrypt(scheme, salt, iterations, encryptedData, passphrase);
    }

    // pkcs-12PbeParams ::= SEQUENCE { salt OCTET STRING, iterations INTEGER }.
    private static byte[] DecryptPkcs12TripleDes(AsnReader parameters, byte[] encryptedData, string? passphrase, int keyLength)
    {
        var salt = parameters.ReadOctetString();
        var iterations = ReadIterationCount(parameters);
        parameters.ThrowIfNotEmpty();
        var key = new byte[3 * DesBlockLength];
        var iv = new byte[DesBlockLength];
        Pkcs12KeyDerivation.DeriveWithSha1(passphrase, salt, iterations, Pkcs12KeyDerivation.EncryptionKey, key.AsSpan(0, keyLength));

        // Two-key triple DES uses its first key again as the third; the BCL's CBC fails on Windows with only two.
        key.AsSpan(0, key.Length - keyLength).CopyTo(key.AsSpan(keyLength));
        Pkcs12KeyDerivation.DeriveWithSha1(passphrase, salt, iterations, Pkcs12KeyDerivation.InitializationVector, iv);
        using var cipher = TripleDES.Create();
        cipher.Key = key;
        CryptographicOperations.ZeroMemory(key);
        return cipher.DecryptCbc(encryptedData, iv);
    }

    private static byte[] DecryptPbes2(AsnReader parameters, byte[] encryptedData, byte[] password, bool withLegacyCiphers)
    {
        var (salt, iterations, prf) = ReadPbkdf2(parameters.ReadSequence());
        var encryption = parameters.ReadSequence();
        parameters.ThrowIfNotEmpty();
        try
        {
            return Pbes2Cipher.Decrypt(encryption, keyLength => Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, prf, keyLength), encryptedData, withLegacyCiphers);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(password);
        }
    }

    // keyDerivationFunc AlgorithmIdentifier { PBKDF2, PBKDF2-params }, where PBKDF2-params ::=
    // SEQUENCE { salt OCTET STRING, iterationCount INTEGER, keyLength INTEGER OPTIONAL,
    // prf AlgorithmIdentifier DEFAULT hmacWithSHA1 }. The cipher fixes the key length.
    private static (byte[] Salt, int Iterations, HashAlgorithmName Prf) ReadPbkdf2(AsnReader derivation)
    {
        RequireThat(derivation.ReadObjectIdentifier() == Pbkdf2Oid, "The PBES2 key derivation is not PBKDF2.");
        var pbkdf2 = derivation.ReadSequence();
        derivation.ThrowIfNotEmpty();
        var salt = pbkdf2.ReadOctetString();
        var iterations = ReadIterationCount(pbkdf2);
        if (pbkdf2.HasData && pbkdf2.PeekTag().HasSameClassAndValue(Asn1Tag.Integer))
        {
            pbkdf2.ReadInteger();
        }

        var prf = pbkdf2.HasData ? ReadPrf(pbkdf2.ReadSequence()) : HashAlgorithmName.SHA1;
        pbkdf2.ThrowIfNotEmpty();
        return (salt, iterations, prf);
    }

    private static int ReadIterationCount(AsnReader parameters)
    {
        RequireThat(parameters.TryReadInt32(out var iterations) && iterations > 0, "The iteration count is not a positive 32-bit integer.");
        return iterations;
    }

    // The PRF's AlgorithmIdentifier carries NULL parameters or none.
    private static HashAlgorithmName ReadPrf(AsnReader prfIdentifier)
    {
        var prf = Prfs[prfIdentifier.ReadObjectIdentifier()];
        if (prfIdentifier.HasData)
        {
            prfIdentifier.ReadNull();
        }

        prfIdentifier.ThrowIfNotEmpty();
        return prf;
    }

    private static void RequireThat(bool condition, string message)
    {
        if (!condition)
        {
            throw new CryptographicException(message);
        }
    }
}
