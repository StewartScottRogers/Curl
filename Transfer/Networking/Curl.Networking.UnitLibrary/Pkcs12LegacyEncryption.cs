using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Tells whether a PKCS#12 file is encrypted by a scheme OpenSSL keeps in its legacy provider, which curl does not load, so that its
/// OpenSSL build refuses the file (ADR-1893): RC2, RC4, single DES, Blowfish or CAST5. The BCL's PKCS#12 loader reads several of them.
/// </summary>
internal static class Pkcs12LegacyEncryption
{
    // Every scheme here was measured with a file "openssl pkcs12 -export -legacy" wrote.
    private static readonly HashSet<string> Schemes =
    [
        "1.2.840.113549.1.5.3", // pbeWithMD5AndDES-CBC
        "1.2.840.113549.1.5.6", // pbeWithMD5AndRC2-CBC
        "1.2.840.113549.1.5.10", // pbeWithSHA1AndDES-CBC
        "1.2.840.113549.1.5.11", // pbeWithSHA1AndRC2-CBC
        "1.2.840.113549.1.12.1.1", // pbeWithSHAAnd128BitRC4
        "1.2.840.113549.1.12.1.2", // pbeWithSHAAnd40BitRC4
        "1.2.840.113549.1.12.1.5", // pbeWithSHAAnd128BitRC2-CBC
        "1.2.840.113549.1.12.1.6", // pbeWithSHAAnd40BitRC2-CBC
    ];

    private static readonly HashSet<string> Pbes2Ciphers =
    [
        "1.3.14.3.2.7", // DES-CBC
        "1.2.840.113549.3.2", // RC2-CBC
        "1.3.6.1.4.1.3029.1.2", // Blowfish in CBC mode
        "1.2.840.113533.7.66.10", // CAST5-CBC
    ];

    /// <summary>Returns whether OpenSSL would need such a scheme to read the file's safes and its first private key, the only one it decrypts.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns><see langword="false" /> too for a malformed file, and for a key inside an encrypted safe, which is not looked into.</returns>
    public static bool IsUsedBy(byte[] contents)
    {
        try
        {
            var safes = Pkcs12Structure.ReadSafes(contents);
            var hasFoundKey = false;
            while (safes.HasData)
            {
                var (contentType, content) = Pkcs12Structure.ReadTypedValue(safes.ReadSequence());
                var encryption = contentType == Pkcs12Structure.EncryptedDataOid
                    ? EncryptionOfData(content.ReadSequence())
                    : EncryptionOfFirstKey(content.ReadOctetString(), ref hasFoundKey);
                if (encryption is not null && IsLegacy(encryption))
                {
                    return true;
                }
            }

            return false;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return false;
        }
    }

    // Null when the file's first key was in an earlier safe, is not in this one or is not encrypted.
    private static AsnReader? EncryptionOfFirstKey(byte[] safeContents, ref bool hasFoundKey)
    {
        if (hasFoundKey || Pkcs12Structure.FirstKeyBag(safeContents) is not { } key)
        {
            return null;
        }

        hasFoundKey = true;
        return key.BagType == Pkcs12Structure.ShroudedKeyBagOid ? EncryptionOfKey(key.Value) : null;
    }

    // EncryptedData ::= SEQUENCE { version INTEGER, SEQUENCE { contentType, contentEncryptionAlgorithm, ... } }.
    private static AsnReader EncryptionOfData(AsnReader encryptedData)
    {
        encryptedData.ReadInteger();
        var contentInfo = encryptedData.ReadSequence();
        contentInfo.ReadObjectIdentifier();
        return contentInfo.ReadSequence();
    }

    // EncryptedPrivateKeyInfo ::= SEQUENCE { encryptionAlgorithm AlgorithmIdentifier, encryptedData OCTET STRING }.
    private static AsnReader EncryptionOfKey(byte[] encryptedPrivateKeyInfo) =>
        new AsnReader(encryptedPrivateKeyInfo, AsnEncodingRules.BER).ReadSequence().ReadSequence();

    // PBES2-params ::= SEQUENCE { keyDerivationFunc AlgorithmIdentifier, encryptionScheme AlgorithmIdentifier }.
    private static bool IsLegacy(AsnReader algorithm)
    {
        var scheme = algorithm.ReadObjectIdentifier();
        if (scheme != EncryptedPrivateKeyInfoDecryption.Pbes2Oid)
        {
            return Schemes.Contains(scheme);
        }

        var parameters = algorithm.ReadSequence();
        parameters.ReadSequence();
        return Pbes2Ciphers.Contains(parameters.ReadSequence().ReadObjectIdentifier());
    }
}
