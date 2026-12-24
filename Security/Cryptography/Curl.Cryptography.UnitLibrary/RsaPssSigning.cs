using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Makes RSASSA-PSS signatures (RFC 8017, sections 8.1.1 and 9.1.1) with any salt and with MGF1 over a hash that need
/// not be the message's. The base class library's <see cref="RSASignaturePadding.Pss" /> signs only with a salt as long
/// as the hash and MGF1 over that same hash. <see cref="RsaPssVerification" /> checks what this makes.
/// </summary>
/// <remarks>
/// Only <see cref="RsaCrtPrivateKey" /> touches the key, blinded, in constant time and with its result checked before it
/// is written. The encoded message and the salt are not secret: anyone with the public key reads both from the signature.
/// </remarks>
public static class RsaPssSigning
{
    private const byte TrailerByte = 0xBC;

    /// <summary>Signs <paramref name="data" /> with a fresh random salt of <paramref name="saltLength" /> bytes.</summary>
    /// <param name="key">The private key.</param>
    /// <param name="data">The bytes signed.</param>
    /// <param name="hash">The hash of the message: SHA1, SHA224 (by its name), SHA256, SHA384 or SHA512.</param>
    /// <param name="maskHash">The hash MGF1 uses: any of the same, or by its name SHA512/224 or SHA512/256.</param>
    /// <param name="saltLength">The length of the salt in bytes.</param>
    /// <param name="signature">Receives the signature, exactly <see cref="RsaCrtPrivateKey.ModulusLength" /> bytes.</param>
    /// <exception cref="ArgumentException">The hash is not one of those, or <paramref name="signature" /> has another length.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="saltLength" /> is negative.</exception>
    /// <exception cref="CryptographicException">The modulus is too short for the hash and salt, or the key is inconsistent.</exception>
    /// <exception cref="ObjectDisposedException">The key was disposed.</exception>
    public static void Sign(
        RsaCrtPrivateKey key, ReadOnlySpan<byte> data, HashAlgorithmName hash, HashAlgorithmName maskHash, int saltLength, Span<byte> signature)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(saltLength);
        Sign(key, data, hash, maskHash, RandomNumberGenerator.GetBytes(saltLength), signature);
    }

    /// <summary>Signs <paramref name="data" /> with the salt given; the same salt always gives the same signature.</summary>
    /// <param name="key">The private key.</param>
    /// <param name="data">The bytes signed.</param>
    /// <param name="hash">The hash of the message: SHA1, SHA224 (by its name), SHA256, SHA384 or SHA512.</param>
    /// <param name="maskHash">The hash MGF1 uses: any of the same, or by its name SHA512/224 or SHA512/256.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="signature">Receives the signature, exactly <see cref="RsaCrtPrivateKey.ModulusLength" /> bytes.</param>
    /// <exception cref="ArgumentException">The hash is not one of those, or <paramref name="signature" /> has another length.</exception>
    /// <exception cref="CryptographicException">The modulus is too short for the hash and salt, or the key is inconsistent.</exception>
    /// <exception cref="ObjectDisposedException">The key was disposed.</exception>
    public static void Sign(
        RsaCrtPrivateKey key, ReadOnlySpan<byte> data, HashAlgorithmName hash, HashAlgorithmName maskHash, ReadOnlySpan<byte> salt, Span<byte> signature)
    {
        ArgumentNullException.ThrowIfNull(key);
        byte[] encoded = Encode(DsaSignature.HashData(data, hash), key.ModulusBitLength - 1, hash, maskHash, salt);

        // The encoding is one byte shorter than the modulus when the modulus is one bit longer than whole bytes.
        byte[] representative = new byte[key.ModulusLength];
        encoded.CopyTo(representative.AsSpan(representative.Length - encoded.Length));
        key.ApplyPrivateExponent(representative, signature);
    }

    // EMSA-PSS-ENCODE: the encoding is maskedDB || H || 0xBC, and DB is zeros || 0x01 || salt.
    private static byte[] Encode(byte[] messageHash, int encodedBits, HashAlgorithmName hash, HashAlgorithmName maskHash, ReadOnlySpan<byte> salt)
    {
        byte[] encoded = new byte[(encodedBits + 7) / 8];
        if (encoded.Length < (long)messageHash.Length + salt.Length + 2)
        {
            throw new CryptographicException("The RSA modulus is too short for the hash and the salt.");
        }

        byte[] saltedHash = DsaSignature.HashData([.. new byte[8], .. messageHash, .. salt], hash);
        Span<byte> block = encoded.AsSpan(0, encoded.Length - saltedHash.Length - 1);
        block[^(salt.Length + 1)] = 0x01;
        salt.CopyTo(block[^salt.Length..]);
        RsaPssVerification.ApplyMgf1Mask(block, saltedHash, maskHash);

        // The bits of the first byte above the encoding's length are zero.
        block[0] &= (byte)(0xFF >> ((8 * encoded.Length) - encodedBits));
        saltedHash.CopyTo(encoded.AsSpan(block.Length));
        encoded[^1] = TrailerByte;
        return encoded;
    }
}
