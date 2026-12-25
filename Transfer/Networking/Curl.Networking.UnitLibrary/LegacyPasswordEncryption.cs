using System.Security.Cryptography;
using System.Text;

using Curl.Cryptography;

namespace Curl.Networking;

/// <summary>
/// The passphrase-based encryption schemes older than PBES2 that name their cipher themselves: those of PBES1 (RFC 8018 section 6.1) and
/// PKCS#12's own with RC2 and RC4 (RFC 7292 appendix C). curl's LibreSSL build reads files under them (ADR-1932); its OpenSSL build
/// refuses them (ADR-1893).
/// </summary>
internal static class LegacyPasswordEncryption
{
    private const int BlockLength = 8;

    // The hash that derives the key and whether the cipher is RC2 with a 64-bit key, rather than DES.
    private static readonly Dictionary<string, (HashAlgorithmName Hash, bool IsRc2)> Pbes1Schemes = new()
    {
        ["1.2.840.113549.1.5.3"] = (HashAlgorithmName.MD5, false),
        ["1.2.840.113549.1.5.6"] = (HashAlgorithmName.MD5, true),
        ["1.2.840.113549.1.5.10"] = (HashAlgorithmName.SHA1, false),
        ["1.2.840.113549.1.5.11"] = (HashAlgorithmName.SHA1, true),
    };

    // The key length in bytes and whether the cipher is RC4, rather than RC2.
    private static readonly Dictionary<string, (int KeyLength, bool IsRc4)> Pkcs12Schemes = new()
    {
        ["1.2.840.113549.1.12.1.1"] = (16, true),
        ["1.2.840.113549.1.12.1.2"] = (5, true),
        ["1.2.840.113549.1.12.1.5"] = (16, false),
        ["1.2.840.113549.1.12.1.6"] = (5, false),
    };

    /// <summary>Tells whether there is a scheme of the name.</summary>
    /// <param name="scheme">The object identifier.</param>
    /// <returns>Whether <see cref="Decrypt" /> takes it.</returns>
    public static bool IsKnown(string scheme) => Pbes1Schemes.ContainsKey(scheme) || Pkcs12Schemes.ContainsKey(scheme);

    /// <summary>Decrypts the content of a key or a PKCS#12 safe.</summary>
    /// <param name="scheme">The object identifier of a scheme that <see cref="IsKnown" />.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="iterations">The iteration count, at least 1.</param>
    /// <param name="ciphertext">The encrypted content.</param>
    /// <param name="passphrase">The passphrase, whose UTF-8 bytes are PBES1's password and whose UTF-16 ones PKCS#12's, or <see langword="null" /> for none.</param>
    /// <returns>The content, without its padding.</returns>
    /// <exception cref="CryptographicException">The passphrase does not decrypt the content.</exception>
    public static byte[] Decrypt(string scheme, byte[] salt, int iterations, byte[] ciphertext, string? passphrase)
    {
        if (Pbes1Schemes.TryGetValue(scheme, out var pbes1))
        {
            return DecryptPbes1(pbes1.Hash, pbes1.IsRc2, salt, iterations, ciphertext, passphrase);
        }

        var (keyLength, isRc4) = Pkcs12Schemes[scheme];
        var key = new byte[keyLength];
        Pkcs12KeyDerivation.DeriveWithSha1(passphrase, salt, iterations, Pkcs12KeyDerivation.EncryptionKey, key);
        try
        {
            return isRc4 ? ApplyRc4(key, ciphertext) : DecryptPkcs12Rc2(key, salt, iterations, ciphertext, passphrase);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    // PBKDF1 (RFC 8018 section 5.1): the first eight bytes derived are the key and the next eight the initialization vector.
    private static byte[] DecryptPbes1(HashAlgorithmName hash, bool isRc2, byte[] salt, int iterations, byte[] ciphertext, string? passphrase)
    {
        byte[] derived = [.. Encoding.UTF8.GetBytes(passphrase ?? string.Empty), .. salt];
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            var next = CryptographicOperations.HashData(hash, derived);
            CryptographicOperations.ZeroMemory(derived);
            derived = next;
        }

        using SymmetricAlgorithm cipher = isRc2 ? RC2.Create() : DES.Create();
        try
        {
            return DecryptCbc(cipher, derived.AsSpan(0, BlockLength), derived.AsSpan(BlockLength, BlockLength), ciphertext);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(derived);
        }
    }

    private static byte[] DecryptPkcs12Rc2(byte[] key, byte[] salt, int iterations, byte[] ciphertext, string? passphrase)
    {
        var initializationVector = new byte[BlockLength];
        Pkcs12KeyDerivation.DeriveWithSha1(passphrase, salt, iterations, Pkcs12KeyDerivation.InitializationVector, initializationVector);
        using var cipher = RC2.Create();
        return DecryptCbc(cipher, key, initializationVector, ciphertext);
    }

    private static byte[] DecryptCbc(SymmetricAlgorithm cipher, ReadOnlySpan<byte> key, ReadOnlySpan<byte> initializationVector, byte[] ciphertext)
    {
        cipher.SetKey(key);
        return cipher.DecryptCbc(ciphertext, initializationVector);
    }

    private static byte[] ApplyRc4(byte[] key, byte[] ciphertext)
    {
        using Rc4 cipher = new(key);
        var content = new byte[ciphertext.Length];
        cipher.ApplyKeyStream(ciphertext, content);
        return content;
    }
}
