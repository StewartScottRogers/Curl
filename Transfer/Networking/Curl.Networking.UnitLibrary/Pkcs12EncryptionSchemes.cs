using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Networking;

/// <summary>
/// Finds the encryption schemes a library needs to read a PKCS#12 file: those of its safes and of its first private key, the only one
/// OpenSSL and LibreSSL decrypt. It tells which files OpenSSL (ADR-1893), LibreSSL (ADR-1932) and Windows' own import (ADR-1933) refuse.
/// </summary>
internal static class Pkcs12EncryptionSchemes
{
    private const string Sm4CtrOid = "1.2.156.10197.1.104.7";

    // PKCS#12's own triple DES schemes, which are all of its schemes OpenSSL's default provider has.
    private static readonly HashSet<string> Pkcs12TripleDes = ["1.2.840.113549.1.12.1.3", "1.2.840.113549.1.12.1.4"];

    // PBES2's AES, triple DES, DES and RC2, all in CBC mode, which the base class library's loader or Windows' own import decrypts.
    private static readonly HashSet<string> Pbes2CiphersOfWindows =
    [
        "2.16.840.1.101.3.4.1.2",
        "2.16.840.1.101.3.4.1.22",
        "2.16.840.1.101.3.4.1.42",
        "1.2.840.113549.3.7",
        "1.3.14.3.2.7",
        "1.2.840.113549.3.2",
    ];

    /// <summary>
    /// Tells whether OpenSSL refuses the file for a scheme it does not have, or keeps in the legacy provider curl does not load: RC2, RC4,
    /// single DES, Blowfish, CAST5, IDEA and SEED.
    /// </summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns><see langword="false" /> too for a malformed file.</returns>
    public static bool IncludeOneOpenSslRefuses(byte[] contents) =>
        Of(contents).Any(scheme => !Pkcs12TripleDes.Contains(scheme) && !Pbes2Cipher.IsKnown(scheme));

    /// <summary>Tells whether the file is under a scheme neither Windows' own import nor the base class library's loader has, such as Camellia.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns><see langword="false" /> too for a malformed file.</returns>
    public static bool IncludeOneWindowsRefuses(byte[] contents) =>
        !Of(contents).All(scheme => Pkcs12TripleDes.Contains(scheme) || LegacyPasswordEncryption.IsKnown(scheme) || Pbes2CiphersOfWindows.Contains(scheme));

    /// <summary>Finds what LibreSSL says of the first scheme it does not take.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>The message curl prints, or <see langword="null" /> when it takes them all or the file is malformed.</returns>
    public static string? RefusalByLibreSsl(byte[] contents) =>
        Of(contents).Find(scheme => !IsTakenByLibreSsl(scheme)) switch
        {
            null => null,
            Sm4CtrOid => TlsFailureMessages.LibreSslPkcs12CipherParameterError,
            _ => TlsFailureMessages.LibreSslPkcs12CipherUnsupported,
        };

    /// <summary>Tells whether LibreSSL has the scheme of an encrypted private key, in a PKCS#12 file or a <c>--key</c> one.</summary>
    /// <param name="encryptedPrivateKeyInfo">The DER (or BER) of the <c>EncryptedPrivateKeyInfo</c>.</param>
    /// <returns><see langword="false" /> too for a malformed one.</returns>
    public static bool LibreSslTakesKey(byte[] encryptedPrivateKeyInfo)
    {
        try
        {
            return IsTakenByLibreSsl(NameOf(EncryptionOfKey(encryptedPrivateKeyInfo)));
        }
        catch (AsnContentException)
        {
            return false;
        }
    }

    private static bool IsTakenByLibreSsl(string scheme) =>
        Pkcs12TripleDes.Contains(scheme) || LegacyPasswordEncryption.IsKnown(scheme) || Pbes2Cipher.IsTakenByLibreSsl(scheme);

    /// <summary>Lists the schemes by object identifier, a PBES2 scheme by its cipher's.</summary>
    /// <param name="contents">The PKCS#12 file.</param>
    /// <returns>Nothing for a malformed file, and for a key inside an encrypted safe nothing of the key, which is not looked into.</returns>
    private static List<string> Of(byte[] contents)
    {
        List<string> schemes = [];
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
                if (encryption is not null)
                {
                    schemes.Add(NameOf(encryption));
                }
            }

            return schemes;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException)
        {
            return [];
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
    private static string NameOf(AsnReader algorithm)
    {
        var scheme = algorithm.ReadObjectIdentifier();
        if (scheme != EncryptedPrivateKeyInfoDecryption.Pbes2Oid)
        {
            return scheme;
        }

        var parameters = algorithm.ReadSequence();
        parameters.ReadSequence();
        return parameters.ReadSequence().ReadObjectIdentifier();
    }
}
