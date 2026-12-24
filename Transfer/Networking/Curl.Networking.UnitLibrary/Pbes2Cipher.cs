using System.Formats.Asn1;
using System.Globalization;
using System.Security.Cryptography;

using Curl.Cryptography;

namespace Curl.Networking;

/// <summary>
/// The ciphers a password-encrypted private key or PKCS#12 file may name in its PBES2 parameters (RFC 8018 section 6.2), by object
/// identifier: those of OpenSSL's default provider that <c>openssl pkcs12 -export</c> writes with (ADR-1915). AES and triple DES come
/// from the base class library, Camellia, ARIA and SM4 from <c>Curl.Cryptography</c>, and the modes from <see cref="BlockCipherModes" />.
/// </summary>
internal static class Pbes2Cipher
{
    private const int DesBlockLength = 8;

    private const string AesArc = "2.16.840.1.101.3.4.1.";

    private const string CamelliaArc = "0.3.4401.5.3.1.9.";

    private const string AriaArc = "1.2.410.200046.1.1.";

    private const string Sm4Arc = "1.2.156.10197.1.104.";

    private static readonly int[] KeyLengths = [16, 24, 32];

    private static readonly Dictionary<string, Cipher> Ciphers = OfDefaultProvider();

    private enum Mode
    {
        Ecb,
        Cbc,
        Cfb,
        Ofb,
        Ctr,
        KeyWrapWithPadding,
    }

    private enum Family
    {
        Aes,
        TripleDes,
        Aria,
        Camellia,
        Sm4,
    }

    /// <summary>Tells whether there is a cipher of the name.</summary>
    /// <param name="oid">The object identifier.</param>
    /// <returns>Whether <see cref="Decrypt" /> takes it.</returns>
    public static bool IsKnown(string oid) => Ciphers.ContainsKey(oid);

    /// <summary>Decrypts the content of a key or a PKCS#12 safe.</summary>
    /// <param name="encryptionScheme">A reader of what the <c>encryptionScheme</c> identifier holds: the cipher and its parameters.</param>
    /// <param name="deriveKey">Derives a key of a length in bytes from the passphrase; the key is zeroed after use.</param>
    /// <param name="ciphertext">The encrypted content.</param>
    /// <returns>The content, without its padding.</returns>
    /// <exception cref="KeyNotFoundException">There is no such cipher.</exception>
    /// <exception cref="AsnContentException">The parameters are malformed.</exception>
    /// <exception cref="CryptographicException">The key does not decrypt the content, or the initialization vector is not a block long.</exception>
    public static byte[] Decrypt(AsnReader encryptionScheme, Func<int, byte[]> deriveKey, byte[] ciphertext)
    {
        var cipher = Ciphers[encryptionScheme.ReadObjectIdentifier()];
        var initializationVector = cipher.Mode == Mode.KeyWrapWithPadding ? [] : ReadInitializationVector(encryptionScheme);
        var key = deriveKey(cipher.KeyLength);
        try
        {
            return cipher.Mode == Mode.KeyWrapWithPadding
                ? UnwrapWithAes(key, ciphertext)
                : DecryptBlocks(cipher, key, initializationVector, ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static byte[] ReadInitializationVector(AsnReader parameters)
    {
        var initializationVector = parameters.ReadOctetString();
        parameters.ThrowIfNotEmpty();
        return initializationVector;
    }

    // RFC 5649, whose initial value is fixed, so there are no parameters. OpenSSL 3.5 writes four stray bytes there, and reads past them.
    private static byte[] UnwrapWithAes(byte[] key, byte[] ciphertext)
    {
        using var aes = Aes.Create();
        aes.SetKey(key);
        return aes.DecryptKeyWrapPadded(ciphertext);
    }

    private static byte[] DecryptBlocks(Cipher cipher, byte[] key, byte[] initializationVector, byte[] ciphertext)
    {
        if (cipher.Mode != Mode.Ecb && initializationVector.Length != cipher.BlockLength)
        {
            throw new CryptographicException("The initialization vector is not as long as the cipher's block.");
        }

        var (keyed, encryptBlock, decryptBlock) = Create(cipher.Family, key);
        using (keyed)
        {
            return cipher.Mode switch
            {
                Mode.Ecb => WithoutPadding(BlockCipherModes.DecryptEcb(decryptBlock, cipher.BlockLength, ciphertext), cipher.BlockLength),
                Mode.Cbc => WithoutPadding(BlockCipherModes.DecryptCbc(decryptBlock, initializationVector, ciphertext), cipher.BlockLength),
                Mode.Cfb => BlockCipherModes.DecryptCfb(encryptBlock, initializationVector, ciphertext),
                Mode.Ofb => BlockCipherModes.ApplyOfb(encryptBlock, initializationVector, ciphertext),
                _ => BlockCipherModes.ApplyCtr(encryptBlock, initializationVector, ciphertext),
            };
        }
    }

    // RFC 8018 section 6.1.1: each of the 1 to blockLength padding bytes is their number.
    private static byte[] WithoutPadding(byte[] padded, int blockLength)
    {
        var padding = padded.Length == 0 ? (byte)0 : padded[^1];
        if (padding == 0 || padding > blockLength || padded.AsSpan(padded.Length - padding).ContainsAnyExcept(padding))
        {
            CryptographicOperations.ZeroMemory(padded);
            throw new CryptographicException("The passphrase does not decrypt the content: its padding is wrong.");
        }

        var content = padded[..^padding];
        CryptographicOperations.ZeroMemory(padded);
        return content;
    }

    private static Dictionary<string, Cipher> OfDefaultProvider()
    {
        Dictionary<string, Cipher> ciphers = new()
        {
            ["1.3.14.3.2.17"] = new(Mode.Ecb, 16, DesBlockLength, Family.TripleDes),
            ["1.2.840.113549.3.7"] = new(Mode.Cbc, 24, DesBlockLength, Family.TripleDes),
        };
        Add(ciphers, Sm4Arc, first: 1, Sm4.KeySize, Family.Sm4, Mode.Ecb, Mode.Cbc, Mode.Ofb, Mode.Cfb);
        Add(ciphers, Sm4Arc, first: 7, Sm4.KeySize, Family.Sm4, Mode.Ctr);
        for (var size = 0; size < KeyLengths.Length; size++)
        {
            var keyLength = KeyLengths[size];
            Add(ciphers, AesArc, (20 * size) + 1, keyLength, Family.Aes, Mode.Ecb, Mode.Cbc, Mode.Ofb, Mode.Cfb);
            Add(ciphers, AesArc, (20 * size) + 8, keyLength, Family.Aes, Mode.KeyWrapWithPadding);
            Add(ciphers, AriaArc, (5 * size) + 1, keyLength, Family.Aria, Mode.Ecb, Mode.Cbc, Mode.Cfb, Mode.Ofb, Mode.Ctr);
            Add(ciphers, CamelliaArc, (20 * size) + 1, keyLength, Family.Camellia, Mode.Ecb);
            Add(ciphers, CamelliaArc, (20 * size) + 3, keyLength, Family.Camellia, Mode.Ofb, Mode.Cfb);
            Add(ciphers, CamelliaArc, (20 * size) + 9, keyLength, Family.Camellia, Mode.Ctr);

            // RFC 3657 has its own arc for Camellia in CBC mode.
            Add(ciphers, "1.2.392.200011.61.1.1.1.", size + 2, keyLength, Family.Camellia, Mode.Cbc);
        }

        return ciphers;
    }

    // Each mode's identifier is one after the last.
    private static void Add(Dictionary<string, Cipher> ciphers, string arc, int first, int keyLength, Family family, params ReadOnlySpan<Mode> modes)
    {
        for (var index = 0; index < modes.Length; index++)
        {
            ciphers.Add(arc + (first + index).ToString(CultureInfo.InvariantCulture), new(modes[index], keyLength, Sm4.BlockSize, family));
        }
    }

    private static KeyedCipher Create(Family family, byte[] key)
    {
        switch (family)
        {
            case Family.Aria:
                Aria aria = new(key);
                return new(aria, aria.EncryptBlock, aria.DecryptBlock);
            case Family.Camellia:
                Camellia camellia = new(key);
                return new(camellia, camellia.EncryptBlock, camellia.DecryptBlock);
            case Family.Sm4:
                Sm4 sm4 = new(key);
                return new(sm4, sm4.EncryptBlock, sm4.DecryptBlock);
            default:
                return CreateOfBaseClassLibrary(family, key);
        }
    }

    private static KeyedCipher CreateOfBaseClassLibrary(Family family, byte[] key)
    {
        SymmetricAlgorithm algorithm = family == Family.Aes ? Aes.Create() : TripleDES.Create();

        // Two-key triple DES uses its first key again as the third; the base class library fails on Windows with only two.
        byte[] wholeKey = family == Family.TripleDes ? [.. key, .. key.AsSpan(0, (3 * DesBlockLength) - key.Length)] : [.. key];
        algorithm.SetKey(wholeKey);
        CryptographicOperations.ZeroMemory(wholeKey);
        return new(
            algorithm,
            (source, destination) => algorithm.EncryptEcb(source, destination, PaddingMode.None),
            (source, destination) => algorithm.DecryptEcb(source, destination, PaddingMode.None));
    }

    private sealed record Cipher(Mode Mode, int KeyLength, int BlockLength, Family Family);

    private sealed record KeyedCipher(IDisposable Keyed, BlockTransform EncryptBlock, BlockTransform DecryptBlock);
}
