using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Writes a PKCS#12 file (RFC 7292) again without its encryption and MAC, so that the base class library's loader, and through it
/// Windows' own import, gets no private key that was not decrypted and read here first: that import ends the process for some keys that
/// do not decrypt (ADR-1933). It opens files under ciphers that loader does not have, too (ADR-1915). The bags inside a bag are written
/// beside it, so every loader finds the same ones (BL-7372). It checks no MAC: the caller has done that.
/// </summary>
internal static class Pkcs12Decryption
{
    /// <summary>Decrypts the safes and the first private key, and leaves the other keys out, as the <c>PKCS12_parse</c> of OpenSSL and LibreSSL does.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <param name="withLegacySchemes">Whether to decrypt the legacy schemes too, as LibreSSL does.</param>
    /// <returns>The file with every safe plain and no MAC. It holds a private key in the clear, so the caller zeroes it.</returns>
    /// <exception cref="AsnContentException">What was decrypted is no safe or private key, or the file is malformed.</exception>
    /// <exception cref="CryptographicException">The passphrase does not decrypt it, or it names an encryption that is not supported.</exception>
    public static byte[] WithFirstKeyAlone(byte[] contents, string passphrase, bool withLegacySchemes = false) =>
        WithFirstKeyAlone(contents, passphrase, withLegacySchemes, out _);

    /// <summary>
    /// As <see cref="WithFirstKeyAlone(byte[], string, bool)" />, saying too whether the key is one whose signatures the server
    /// must refuse (<see cref="Pkcs12RsaKeyParts" />). LibreSSL's such key is left as it is, for the loader to refuse.
    /// </summary>
    public static byte[] WithFirstKeyAlone(byte[] contents, string passphrase, bool withLegacySchemes, out bool signsWrongly)
    {
        FirstKeyAlone keys = new(passphrase, withLegacySchemes);
        var file = WithoutEncryptionAndMac(contents, passphrase, withLegacySchemes, keys);
        signsWrongly = keys.SignsWrongly;
        return file;
    }

    /// <summary>
    /// Decrypts the safes and every private key, the legacy schemes included, and leaves out a key that does not decrypt, as Windows'
    /// own import does where it does not end the process. A key inside a nested bag is left out, as that import takes none (BL-7372).
    /// </summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <param name="passphrase">The passphrase, empty for none.</param>
    /// <returns>The file with every safe plain and no MAC. It holds private keys in the clear, so the caller zeroes it.</returns>
    /// <exception cref="AsnContentException">What was decrypted is no safe, or the file is malformed.</exception>
    /// <exception cref="CryptographicException">The passphrase does not decrypt a safe or any of the keys, or a safe's encryption is not supported.</exception>
    public static byte[] WithEveryUsableKey(byte[] contents, string passphrase)
    {
        UsableKeys keys = new(passphrase);
        var file = WithoutEncryptionAndMac(contents, passphrase, withLegacySchemes: true, keys);
        return keys.HasNoneOfThoseFound ? throw new CryptographicException("None of the PKCS#12 file's private keys decrypts.") : file;
    }

    private static byte[] WithoutEncryptionAndMac(byte[] contents, string passphrase, bool withLegacySchemes, IPrivateKeyChoice keys)
    {
        var safes = Pkcs12Structure.ReadSafes(contents);
        AsnWriter writer = new(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            while (safes.HasData)
            {
                var safeContents = Pkcs12FirstPrivateKey.ReadSafeContents(safes.ReadSequence(), passphrase, withLegacySchemes);
                WriteData(writer, WithoutKeyEncryption(safeContents, keys));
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
    private static byte[] WithoutKeyEncryption(byte[] safeContents, IPrivateKeyChoice keys)
    {
        var bags = new AsnReader(safeContents, AsnEncodingRules.BER).ReadSequence();
        AsnWriter writer = new(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            WriteBags(writer, bags, keys);
        }

        var written = writer.Encode();
        writer.Reset();
        return written;
    }

    // Writes each bag in turn, those inside a bag in its place; a null choice leaves every key out.
    private static void WriteBags(AsnWriter writer, AsnReader bags, IPrivateKeyChoice? keys)
    {
        while (bags.HasData)
        {
            WriteBag(writer, bags.ReadEncodedValue(), keys);
        }
    }

    private static void WriteBag(AsnWriter writer, ReadOnlyMemory<byte> encodedBag, IPrivateKeyChoice? keys)
    {
        var bag = new AsnReader(encodedBag, AsnEncodingRules.BER).ReadSequence();
        var (bagType, value) = Pkcs12Structure.ReadTypedValue(bag);
        if (bagType == Pkcs12Structure.SafeContentsBagOid)
        {
            WriteBags(writer, value.ReadSequence(), keys?.ForNestedBags);
        }
        else if (bagType is Pkcs12Structure.KeyBagOid or Pkcs12Structure.ShroudedKeyBagOid)
        {
            WriteChosenKey(writer, keys, bagType, value, bag);
        }
        else
        {
            writer.WriteEncodedValue(encodedBag.Span);
        }
    }

    private static void WriteChosenKey(AsnWriter writer, IPrivateKeyChoice? keys, string bagType, AsnReader value, AsnReader bag)
    {
        if (keys?.PrivateKeyInfoOf(bagType, value.ReadEncodedValue().ToArray()) is { } privateKeyInfo)
        {
            WriteKeyBag(writer, privateKeyInfo, bag);
        }
    }

    // The PrivateKeyInfo of a key bag. A wrong key decrypts to anything under a cipher without padding, and now and then under one with it.
    private static byte[] ReadPrivateKeyInfo(string bagType, byte[] value, string passphrase, bool withLegacySchemes)
    {
        var privateKeyInfo = bagType == Pkcs12Structure.KeyBagOid ? value : EncryptedPrivateKeyInfoDecryption.Decrypt(value, passphrase, withLegacySchemes);

        // PrivateKeyInfo ::= SEQUENCE { version INTEGER, privateKeyAlgorithm AlgorithmIdentifier, privateKey OCTET STRING, ... }.
        var fields = new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadSequence();
        fields.ReadInteger();
        fields.ReadSequence().ReadObjectIdentifier();
        fields.ReadOctetString();
        return privateKeyInfo;
    }

    private static void WriteKeyBag(AsnWriter writer, byte[] privateKeyInfo, AsnReader attributes)
    {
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

    /// <summary>Decides which of a file's private keys the copy holds.</summary>
    private interface IPrivateKeyChoice
    {
        /// <summary>Decrypts the next key of the file.</summary>
        /// <param name="bagType"><see cref="Pkcs12Structure.KeyBagOid" /> or <see cref="Pkcs12Structure.ShroudedKeyBagOid" />.</param>
        /// <param name="value">What the bag holds.</param>
        /// <returns>The <c>PrivateKeyInfo</c>, or <see langword="null" /> to leave the key out.</returns>
        byte[]? PrivateKeyInfoOf(string bagType, byte[] value);

        /// <summary>What decides for the keys inside a nested bag, or <see langword="null" /> to leave them all out.</summary>
        IPrivateKeyChoice? ForNestedBags { get; }
    }

    private sealed class FirstKeyAlone(string passphrase, bool withLegacySchemes) : IPrivateKeyChoice
    {
        private bool _hasFoundKey;

        public IPrivateKeyChoice? ForNestedBags => this;

        public bool SignsWrongly { get; private set; }

        public byte[]? PrivateKeyInfoOf(string bagType, byte[] value)
        {
            if (_hasFoundKey)
            {
                return null;
            }

            _hasFoundKey = true;
            var read = ReadPrivateKeyInfo(bagType, value, passphrase, withLegacySchemes);
            var (consistent, signsWrongly) = Pkcs12RsaKeyParts.MadeConsistent(read);
            SignsWrongly = signsWrongly && !withLegacySchemes;
            var named = Pkcs12EcKeyCurve.Named(signsWrongly && withLegacySchemes ? read : consistent);
            return Pkcs12DsaPrivateValue.Widened(named, OperatingSystem.IsWindows());
        }
    }

    private sealed class UsableKeys(string passphrase) : IPrivateKeyChoice
    {
        private int _found;

        private int _unusable;

        public bool HasNoneOfThoseFound => _found > 0 && _found == _unusable;

        public IPrivateKeyChoice? ForNestedBags => null;

        public byte[]? PrivateKeyInfoOf(string bagType, byte[] value)
        {
            _found++;
            try
            {
                return ReadPrivateKeyInfo(bagType, value, passphrase, withLegacySchemes: true);
            }
            catch (Exception exception) when (exception is AsnContentException or CryptographicException)
            {
                _unusable++;
                return null;
            }
        }
    }
}
