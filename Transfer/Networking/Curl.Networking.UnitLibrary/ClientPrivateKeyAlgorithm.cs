using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Text;

namespace Curl.Networking;

/// <summary>
/// Tells whether a <c>--key</c> is of another type than the <c>--cert</c> certificate's key, as OpenSSL and LibreSSL do before they
/// compare the two (BL-7259, ADR-1892): each keeps one certificate and one key for every type it signs with, so a key of another type
/// is taken and then found to have no certificate, where another key of the same type is not taken at all.
/// </summary>
internal static class ClientPrivateKeyAlgorithm
{
    private const string RsaEncryptionOid = "1.2.840.113549.1.1.1";

    private const string EcPublicKeyOid = "1.2.840.10045.2.1";

    private const string DsaOid = "1.2.840.10040.4.1";

    private const string PrivateKeyLabel = "PRIVATE KEY";

    private const string EncryptedPrivateKeyLabel = "ENCRYPTED PRIVATE KEY";

    // The integers after the version in RSAPrivateKey (RFC 8017 appendix A.1.2) and in OpenSSL's DSAPrivateKey.
    private const int RsaPrivateKeyIntegers = 8;

    private const int DsaPrivateKeyIntegers = 5;

    // The labels of the traditional PEM forms, each of which holds one algorithm.
    private static readonly Dictionary<string, string> TraditionalLabels = new()
    {
        ["RSA PRIVATE KEY"] = RsaEncryptionOid,
        ["EC PRIVATE KEY"] = EcPublicKeyOid,
        ["DSA PRIVATE KEY"] = DsaOid,
    };

    // LibreSSL signs with RSA, PKCS #1 and PSS alike, and EC keys alone (measured with curl 8.24.0's Windows build).
    private static readonly Dictionary<string, string> LibreSslKeyTypes = new()
    {
        [RsaEncryptionOid] = RsaEncryptionOid,
        [HandBuiltPrivateKeyReader.RsaSsaPssOid] = RsaEncryptionOid,
        [EcPublicKeyOid] = EcPublicKeyOid,
    };

    /// <summary>Returns whether the key is of a type the library signs with and it is not the certificate's.</summary>
    /// <param name="certificateKeyAlgorithmOid">The certificate's public key algorithm.</param>
    /// <param name="key">The key file's bytes.</param>
    /// <param name="isDer">Whether the key is DER, by <c>--key-type</c>, rather than PEM.</param>
    /// <param name="passphrase">The passphrase, or <see langword="null" />.</param>
    /// <param name="library">The library to answer as.</param>
    /// <returns><see langword="false" /> too when the key cannot be read, which is another failure.</returns>
    public static bool IsAnotherThan(string certificateKeyAlgorithmOid, byte[] key, bool isDer, string? passphrase, ClientCertificateLibrary library)
    {
        var matchesLibreSsl = library == ClientCertificateLibrary.LibreSsl;
        try
        {
            return (isDer ? OfDer(key) : OfPem(Encoding.UTF8.GetString(key), passphrase, library)) is { } algorithm
                && KeyTypeOf(algorithm, matchesLibreSsl) is { } keyType
                && keyType != KeyTypeOf(certificateKeyAlgorithmOid, matchesLibreSsl);
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return false;
        }
    }

    // The type a library files the algorithm under, or null for one it does not sign with. To OpenSSL each algorithm is its own type,
    // and the EC curves are one.
    private static string? KeyTypeOf(string algorithm, bool matchesLibreSsl) =>
        matchesLibreSsl ? LibreSslKeyTypes.GetValueOrDefault(algorithm)
        : TraditionalLabels.ContainsValue(algorithm) || HandBuiltPrivateKeyReader.Reads(algorithm) ? algorithm
        : null;

    // OpenSSL takes the first private key in the file.
    private static string? OfPem(string keyPem, string? passphrase, ClientCertificateLibrary library)
    {
        var remaining = keyPem.AsSpan();
        while (PemEncoding.TryFind(remaining, out var fields))
        {
            if (OfPemBlock(remaining[fields.Label].ToString(), Convert.FromBase64String(remaining[fields.Base64Data].ToString()), passphrase, library) is { } algorithm)
            {
                return algorithm;
            }

            remaining = remaining[fields.Location.End..];
        }

        return passphrase is null ? null : OfTraditionalEncryptedPem(keyPem, passphrase, library);
    }

    private static string? OfPemBlock(string label, byte[] der, string? passphrase, ClientCertificateLibrary library) => label switch
    {
        PrivateKeyLabel => HandBuiltPrivateKeyReader.AlgorithmOf(der),
        EncryptedPrivateKeyLabel when passphrase is not null => HandBuiltPrivateKeyReader.AlgorithmOf(EncryptedPrivateKeyInfoDecryption.DecryptAs(library, der, passphrase)),
        _ => TraditionalLabels.TryGetValue(label, out var algorithm) && OfDer(der) == algorithm ? algorithm : null,
    };

    // A block with Proc-Type and DEK-Info headers is no PEM block to the BCL; the decryptor throws when there is none.
    private static string? OfTraditionalEncryptedPem(string keyPem, string passphrase, ClientCertificateLibrary library) =>
        OfPem(TraditionalPemKeyDecryptor.Decrypt(keyPem, passphrase), null, library);

    // After the version come an AlgorithmIdentifier in PKCS #8's PrivateKeyInfo, an OCTET STRING in SEC 1's ECPrivateKey, and
    // integers in the traditional RSA and DSA forms, which differ in how many.
    private static string? OfDer(byte[] key)
    {
        var fields = new AsnReader(key, AsnEncodingRules.BER).ReadSequence();
        fields.ReadInteger();
        var second = fields.PeekTag();
        return second.HasSameClassAndValue(Asn1Tag.Sequence) ? HandBuiltPrivateKeyReader.AlgorithmOf(key)
            : second.HasSameClassAndValue(Asn1Tag.PrimitiveOctetString) ? EcPublicKeyOid
            : IntegersIn(fields) switch
            {
                RsaPrivateKeyIntegers => RsaEncryptionOid,
                DsaPrivateKeyIntegers => DsaOid,
                _ => null,
            };
    }

    private static int IntegersIn(AsnReader fields)
    {
        var count = 0;
        while (fields.HasData)
        {
            fields.ReadInteger();
            count++;
        }

        return count;
    }
}
