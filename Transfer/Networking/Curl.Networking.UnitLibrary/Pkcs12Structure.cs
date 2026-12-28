using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>Reads the nested containers of a PKCS#12 file (RFC 7292 section 4) that are not encrypted, and decrypts nothing.</summary>
internal static class Pkcs12Structure
{
    /// <summary>The content type of a safe that is not encrypted.</summary>
    public const string DataOid = "1.2.840.113549.1.7.1";

    /// <summary>The content type of a safe encrypted with a password.</summary>
    public const string EncryptedDataOid = "1.2.840.113549.1.7.6";

    /// <summary>The bag of a private key that is not encrypted, a <c>PrivateKeyInfo</c>.</summary>
    public const string KeyBagOid = "1.2.840.113549.1.12.10.1.1";

    /// <summary>The bag of an encrypted private key, an <c>EncryptedPrivateKeyInfo</c>.</summary>
    public const string ShroudedKeyBagOid = "1.2.840.113549.1.12.10.1.2";

    /// <summary>The bag that holds further bags, a <c>SafeContents</c> inside a <c>SafeContents</c>.</summary>
    public const string SafeContentsBagOid = "1.2.840.113549.1.12.10.1.6";

    internal static readonly Asn1Tag ExplicitValue = new(TagClass.ContextSpecific, 0, isConstructed: true);

    /// <summary>Reads the file as far as its safes.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>A reader of the safes, one <c>ContentInfo</c> after another.</returns>
    /// <exception cref="AsnContentException">The file is malformed.</exception>
    /// <exception cref="CryptographicException">The safes are signed rather than plain data.</exception>
    public static AsnReader ReadSafes(byte[] contents) =>
        new AsnReader(ReadAuthenticatedSafe(contents).AuthenticatedSafe, AsnEncodingRules.BER).ReadSequence();

    /// <summary>Reads the octets that hold the file's safes, which its MAC is over.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>The octets, and a reader of what follows them in the file: its MAC, or nothing.</returns>
    /// <exception cref="AsnContentException">The file is malformed.</exception>
    /// <exception cref="CryptographicException">The safes are signed rather than plain data.</exception>
    public static (byte[] AuthenticatedSafe, AsnReader Following) ReadAuthenticatedSafe(byte[] contents)
    {
        // PFX ::= SEQUENCE { version INTEGER, authSafe ContentInfo, macData MacData OPTIONAL }
        var pfx = new AsnReader(contents, AsnEncodingRules.BER).ReadSequence();
        pfx.ReadInteger();
        var (contentType, content) = ReadTypedValue(pfx.ReadSequence());
        return contentType == DataOid
            ? (content.ReadOctetString(), pfx)
            : throw new CryptographicException("The PKCS#12 file's safes are not plain data.");
    }

    /// <summary>Tells whether a file has no MAC.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns><see langword="false" /> too for a malformed file.</returns>
    public static bool HasNoMac(byte[] contents)
    {
        try
        {
            return !ReadAuthenticatedSafe(contents).Following.HasData;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return false;
        }
    }

    /// <summary>Writes the file again without its MAC.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>The file's version and safes alone.</returns>
    /// <exception cref="AsnContentException">The file is malformed.</exception>
    public static byte[] WithoutMac(byte[] contents)
    {
        var pfx = new AsnReader(contents, AsnEncodingRules.BER).ReadSequence();
        var writer = new AsnWriter(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(pfx.ReadEncodedValue().Span);
            writer.WriteEncodedValue(pfx.ReadEncodedValue().Span);
        }

        return writer.Encode();
    }

    /// <summary>Reads a <c>ContentInfo</c> or a <c>SafeBag</c>, each <c>SEQUENCE { type OBJECT IDENTIFIER, value [0] EXPLICIT ANY, ... }</c>.</summary>
    /// <param name="typedValue">A reader of what the sequence holds.</param>
    /// <returns>The type and a reader of the value.</returns>
    /// <exception cref="AsnContentException">The sequence is malformed.</exception>
    public static (string Type, AsnReader Value) ReadTypedValue(AsnReader typedValue)
    {
        var type = typedValue.ReadObjectIdentifier();
        return (type, typedValue.ReadSequence(ExplicitValue));
    }

    /// <summary>Finds the first private key in a safe, encrypted or not, bags inside bags included, as OpenSSL and LibreSSL do.</summary>
    /// <param name="safeContents">The safe's <c>SafeContents</c>, a sequence of bags.</param>
    /// <returns><see cref="KeyBagOid" /> or <see cref="ShroudedKeyBagOid" /> with the bag's value, or <see langword="null" /> without a key.</returns>
    /// <exception cref="AsnContentException">The safe is malformed.</exception>
    public static (string BagType, byte[] Value)? FirstKeyBag(byte[] safeContents) =>
        FirstKeyBagAmong(new AsnReader(safeContents, AsnEncodingRules.BER).ReadSequence());

    private static (string BagType, byte[] Value)? FirstKeyBagAmong(AsnReader bags)
    {
        while (bags.HasData)
        {
            if (KeyBagIn(bags.ReadSequence()) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    // The bag itself when it holds a key, or the first key among the bags it holds.
    private static (string BagType, byte[] Value)? KeyBagIn(AsnReader bag)
    {
        var (bagType, value) = ReadTypedValue(bag);
        return bagType is KeyBagOid or ShroudedKeyBagOid ? (bagType, value.ReadEncodedValue().ToArray())
            : bagType == SafeContentsBagOid ? FirstKeyBagAmong(value.ReadSequence())
            : null;
    }
}
