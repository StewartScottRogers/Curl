using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Finds the first private key of a PKCS#12 file (RFC 7292) as its PKCS #8 <c>PrivateKeyInfo</c>, the one key OpenSSL's
/// <c>PKCS12_parse</c> takes, for the keys <see cref="HandBuiltPrivateKeyReader" /> reads and the BCL's PKCS#12 loader
/// refuses (ADR-1891). It checks no MAC: the caller has already had the BCL's loader open the same file with the same passphrase.
/// </summary>
internal static class Pkcs12FirstPrivateKey
{
    private static readonly Asn1Tag EncryptedContent = new(TagClass.ContextSpecific, 0);

    /// <summary>Reads the first private key.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <param name="withLegacySchemes">Whether to decrypt the legacy schemes too, as LibreSSL does.</param>
    /// <returns>The <c>PrivateKeyInfo</c>, or <see langword="null" /> when the file holds no key.</returns>
    /// <exception cref="CryptographicException">The file is malformed, encrypted by an unsupported scheme, or not opened by the passphrase.</exception>
    public static byte[]? Read(byte[] contents, string passphrase, bool withLegacySchemes = false)
    {
        try
        {
            var safes = Pkcs12Structure.ReadSafes(contents);
            while (safes.HasData)
            {
                if (Pkcs12Structure.FirstKeyBag(ReadSafeContents(safes.ReadSequence(), passphrase, withLegacySchemes)) is { } key)
                {
                    return key.BagType == Pkcs12Structure.KeyBagOid ? key.Value : EncryptedPrivateKeyInfoDecryption.Decrypt(key.Value, passphrase, withLegacySchemes);
                }
            }

            return null;
        }
        catch (AsnContentException exception)
        {
            throw new CryptographicException("The PKCS#12 file is malformed.", exception);
        }
    }

    /// <summary>Reads the octets of a safe of plain data, or of encrypted data once decrypted.</summary>
    /// <param name="contentInfo">A reader of what the safe's <c>ContentInfo</c> holds.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <param name="withLegacySchemes">Whether to decrypt the legacy schemes too, as LibreSSL does.</param>
    /// <returns>The safe's <c>SafeContents</c>.</returns>
    /// <exception cref="AsnContentException">The safe is malformed.</exception>
    /// <exception cref="CryptographicException">The safe is of another type, encrypted by an unsupported scheme, or not opened by the passphrase.</exception>
    public static byte[] ReadSafeContents(AsnReader contentInfo, string passphrase, bool withLegacySchemes = false)
    {
        var (contentType, content) = Pkcs12Structure.ReadTypedValue(contentInfo);
        return contentType switch
        {
            Pkcs12Structure.DataOid => content.ReadOctetString(),
            Pkcs12Structure.EncryptedDataOid => DecryptData(content.ReadSequence(), passphrase, withLegacySchemes),
            _ => throw new CryptographicException("The PKCS#12 file holds content that is neither data nor encrypted data."),
        };
    }

    // EncryptedData ::= SEQUENCE { version INTEGER, SEQUENCE { contentType, contentEncryptionAlgorithm, [0] IMPLICIT OCTET STRING } },
    // whose algorithm and octets are those of an EncryptedPrivateKeyInfo.
    private static byte[] DecryptData(AsnReader encryptedData, string passphrase, bool withLegacySchemes)
    {
        encryptedData.ReadInteger();
        var contentInfo = encryptedData.ReadSequence();
        contentInfo.ReadObjectIdentifier();
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(contentInfo.ReadEncodedValue().Span);
            writer.WriteOctetString(contentInfo.ReadOctetString(EncryptedContent));
        }

        return EncryptedPrivateKeyInfoDecryption.Decrypt(writer.Encode(), passphrase, withLegacySchemes);
    }
}
