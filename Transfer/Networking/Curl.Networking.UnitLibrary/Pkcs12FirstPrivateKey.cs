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
    private const string DataOid = "1.2.840.113549.1.7.1";

    private const string EncryptedDataOid = "1.2.840.113549.1.7.6";

    private const string KeyBagOid = "1.2.840.113549.1.12.10.1.1";

    private const string ShroudedKeyBagOid = "1.2.840.113549.1.12.10.1.2";

    private static readonly Asn1Tag ExplicitContent = new(TagClass.ContextSpecific, 0, isConstructed: true);

    private static readonly Asn1Tag EncryptedContent = new(TagClass.ContextSpecific, 0);

    /// <summary>Reads the first private key.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <returns>The <c>PrivateKeyInfo</c>, or <see langword="null" /> when the file holds no key.</returns>
    /// <exception cref="CryptographicException">The file is malformed, encrypted by an unsupported scheme, or not opened by the passphrase.</exception>
    public static byte[]? Read(byte[] contents, string passphrase)
    {
        try
        {
            // PFX ::= SEQUENCE { version INTEGER, authSafe ContentInfo, macData MacData OPTIONAL }
            var pfx = new AsnReader(contents, AsnEncodingRules.BER).ReadSequence();
            pfx.ReadInteger();
            var safes = new AsnReader(ReadContentInfo(pfx.ReadSequence(), passphrase), AsnEncodingRules.BER).ReadSequence();
            while (safes.HasData)
            {
                if (FirstKeyOf(ReadContentInfo(safes.ReadSequence(), passphrase), passphrase) is { } key)
                {
                    return key;
                }
            }

            return null;
        }
        catch (AsnContentException exception)
        {
            throw new CryptographicException("The PKCS#12 file is malformed.", exception);
        }
    }

    // ContentInfo ::= SEQUENCE { contentType OBJECT IDENTIFIER, content [0] EXPLICIT ANY }: the octets of plain data, or of
    // encrypted data once decrypted.
    private static byte[] ReadContentInfo(AsnReader contentInfo, string passphrase)
    {
        var contentType = contentInfo.ReadObjectIdentifier();
        var content = contentInfo.ReadSequence(ExplicitContent);
        return contentType switch
        {
            DataOid => content.ReadOctetString(),
            EncryptedDataOid => DecryptData(content.ReadSequence(), passphrase),
            _ => throw new CryptographicException("The PKCS#12 file holds content that is neither data nor encrypted data."),
        };
    }

    // EncryptedData ::= SEQUENCE { version INTEGER, SEQUENCE { contentType, contentEncryptionAlgorithm, [0] IMPLICIT OCTET STRING } },
    // whose algorithm and octets are those of an EncryptedPrivateKeyInfo.
    private static byte[] DecryptData(AsnReader encryptedData, string passphrase)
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

        return EncryptedPrivateKeyInfoDecryption.Decrypt(writer.Encode(), passphrase);
    }

    // SafeContents ::= SEQUENCE OF SEQUENCE { bagId OBJECT IDENTIFIER, bagValue [0] EXPLICIT ANY, bagAttributes SET OPTIONAL }.
    private static byte[]? FirstKeyOf(byte[] safeContents, string passphrase)
    {
        var bags = new AsnReader(safeContents, AsnEncodingRules.BER).ReadSequence();
        while (bags.HasData)
        {
            var bag = bags.ReadSequence();
            var bagId = bag.ReadObjectIdentifier();
            var bagValue = bag.ReadSequence(ExplicitContent).ReadEncodedValue().ToArray();
            if (bagId == KeyBagOid)
            {
                return bagValue;
            }

            if (bagId == ShroudedKeyBagOid)
            {
                return EncryptedPrivateKeyInfoDecryption.Decrypt(bagValue, passphrase);
            }
        }

        return null;
    }
}
