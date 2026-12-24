using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Writes a PKCS#12 file (RFC 7292) again without its encryption and MAC, for a file under a cipher the base class library's loader does
/// not have (ADR-1915). It checks no MAC: the caller has done that. As the <c>PKCS12_parse</c> of OpenSSL and LibreSSL does, it decrypts the first private
/// key alone, and leaves the others out.
/// </summary>
internal static class Pkcs12Decryption
{
    /// <summary>Decrypts the safes and the first private key.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <param name="withLegacySchemes">Whether to decrypt the legacy schemes too, as LibreSSL does.</param>
    /// <returns>The file with every safe plain and no MAC. It holds a private key in the clear, so the caller zeroes it.</returns>
    /// <exception cref="AsnContentException">What was decrypted is no safe, or the file is malformed.</exception>
    /// <exception cref="CryptographicException">The passphrase does not decrypt it, or it names an encryption that is not supported.</exception>
    public static byte[] WithoutEncryptionAndMac(byte[] contents, string passphrase, bool withLegacySchemes = false)
    {
        var safes = Pkcs12Structure.ReadSafes(contents);
        AsnWriter writer = new(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            var hasFoundKey = false;
            while (safes.HasData)
            {
                var safeContents = Pkcs12FirstPrivateKey.ReadSafeContents(safes.ReadSequence(), passphrase, withLegacySchemes);
                WriteData(writer, WithoutKeyEncryption(safeContents, passphrase, withLegacySchemes, ref hasFoundKey));
                CryptographicOperations.ZeroMemory(safeContents);
            }
        }

        var authenticatedSafe = writer.Encode();
        writer.Reset();
        using (writer.PushSequence())
        {
            writer.WriteInteger(3);
            WriteData(writer, authenticatedSafe);
        }

        CryptographicOperations.ZeroMemory(authenticatedSafe);
        var file = writer.Encode();
        writer.Reset();
        return file;
    }

    // SafeContents ::= SEQUENCE OF SafeBag, where SafeBag ::= SEQUENCE { bagId, bagValue [0] EXPLICIT, bagAttributes SET OPTIONAL }.
    private static byte[] WithoutKeyEncryption(byte[] safeContents, string passphrase, bool withLegacySchemes, ref bool hasFoundKey)
    {
        var bags = new AsnReader(safeContents, AsnEncodingRules.BER).ReadSequence();
        AsnWriter writer = new(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            while (bags.HasData)
            {
                var encodedBag = bags.ReadEncodedValue();
                var bag = new AsnReader(encodedBag, AsnEncodingRules.BER).ReadSequence();
                var (bagType, value) = Pkcs12Structure.ReadTypedValue(bag);
                var isKey = bagType is Pkcs12Structure.KeyBagOid or Pkcs12Structure.ShroudedKeyBagOid;
                if (isKey && hasFoundKey)
                {
                    continue;
                }

                hasFoundKey |= isKey;
                if (bagType == Pkcs12Structure.ShroudedKeyBagOid)
                {
                    WriteKeyBag(writer, EncryptedPrivateKeyInfoDecryption.Decrypt(value.ReadEncodedValue().ToArray(), passphrase, withLegacySchemes), bag);
                }
                else
                {
                    writer.WriteEncodedValue(encodedBag.Span);
                }
            }
        }

        var written = writer.Encode();
        writer.Reset();
        return written;
    }

    private static void WriteKeyBag(AsnWriter writer, byte[] privateKeyInfo, AsnReader attributes)
    {
        // PrivateKeyInfo ::= SEQUENCE { version INTEGER, ... }, which a cipher without padding decrypts to only with the right key.
        new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadSequence().ReadInteger();
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(Pkcs12Structure.KeyBagOid);
            using (writer.PushSequence(Pkcs12Structure.ExplicitValue))
            {
                writer.WriteEncodedValue(new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadEncodedValue().Span);
            }

            if (attributes.HasData)
            {
                writer.WriteEncodedValue(attributes.ReadEncodedValue().Span);
            }
        }

        CryptographicOperations.ZeroMemory(privateKeyInfo);
    }

    private static void WriteData(AsnWriter writer, byte[] octets)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(Pkcs12Structure.DataOid);
            using (writer.PushSequence(Pkcs12Structure.ExplicitValue))
            {
                writer.WriteOctetString(octets);
            }
        }
    }
}
