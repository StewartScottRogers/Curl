using System.Buffers.Binary;
using System.Numerics;
using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// Verifies RSASSA-PSS signatures (RFC 8017, sections 8.1.2 and 9.1.2) with any salt length and
/// with MGF1 over a hash that need not be the message's. The base class library's
/// <see cref="RSASignaturePadding.Pss" /> verifies only a salt as long as the hash, with MGF1 over
/// that same hash. Verification uses the public key alone, so nothing here is secret and nothing
/// need run in constant time.
/// </summary>
public static class RsaPssVerification
{
    private const byte TrailerByte = 0xBC;

    /// <summary>Returns whether <paramref name="signature" /> is a signature of <paramref name="data" /> under <paramref name="publicKey" />.</summary>
    /// <param name="publicKey">The signer's modulus and public exponent, big-endian.</param>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature, as long as the modulus.</param>
    /// <param name="hash">The hash of the message.</param>
    /// <param name="maskHash">The hash MGF1 uses.</param>
    /// <param name="saltLength">
    /// The exact length of the salt in bytes; a signature with a salt of another length fails. <see langword="null" />
    /// takes the length the signature itself has, for a signer whose salt length is not agreed on.
    /// </param>
    /// <returns><see langword="true" /> when the signature verifies.</returns>
    /// <exception cref="ArgumentException"><paramref name="publicKey" /> has no modulus or no exponent.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="saltLength" /> is negative.</exception>
    public static bool Verify(
        RSAParameters publicKey,
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> signature,
        HashAlgorithmName hash,
        HashAlgorithmName maskHash,
        int? saltLength)
    {
        if (publicKey.Modulus is null || publicKey.Exponent is null)
        {
            throw new ArgumentException("The key needs a modulus and a public exponent.", nameof(publicKey));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(saltLength.GetValueOrDefault(), nameof(saltLength));
        var modulus = new BigInteger(publicKey.Modulus, isUnsigned: true, isBigEndian: true);
        var representative = new BigInteger(signature, isUnsigned: true, isBigEndian: true);
        if (signature.Length != modulus.GetByteCount(isUnsigned: true) || representative >= modulus)
        {
            return false;
        }

        var message = BigInteger.ModPow(representative, new BigInteger(publicKey.Exponent, isUnsigned: true, isBigEndian: true), modulus);
        var encodedBits = (int)modulus.GetBitLength() - 1;
        return TryEncodeToLength(message, (encodedBits + 7) / 8, out var encoded)
            && IsEncodingOf(encoded, encodedBits, CryptographicOperations.HashData(hash, data), hash, maskHash, saltLength);
    }

    // I2OSP: the integer as exactly length big-endian bytes, or false when it needs more.
    private static bool TryEncodeToLength(BigInteger value, int length, out byte[] encoded)
    {
        encoded = new byte[length];
        var needed = value.GetByteCount(isUnsigned: true);
        return needed <= length && value.TryWriteBytes(encoded.AsSpan(length - needed), out _, isUnsigned: true, isBigEndian: true);
    }

    // EMSA-PSS-VERIFY: the encoding is maskedDB || H || 0xBC, and DB is zeros || 0x01 || salt.
    private static bool IsEncodingOf(
        byte[] encoded, int encodedBits, byte[] messageHash, HashAlgorithmName hash, HashAlgorithmName maskHash, int? saltLength)
    {
        var hashLength = messageHash.Length;
        if (encoded.Length < hashLength + 2 || encoded[^1] != TrailerByte)
        {
            return false;
        }

        // The bits of the first byte above the encoding's length must be zero.
        var unusedBits = (byte)(0xFF << (8 - (8 * encoded.Length - encodedBits)));
        if ((encoded[0] & unusedBits) != 0)
        {
            return false;
        }

        var block = encoded[..^(hashLength + 1)];
        var embeddedHash = encoded.AsSpan(block.Length, hashLength);
        ApplyMgf1Mask(block, embeddedHash, maskHash);
        block[0] &= (byte)~unusedBits;
        if (!TryFindSalt(block, saltLength, out var salt))
        {
            return false;
        }

        byte[] saltedMessage = [.. new byte[8], .. messageHash, .. salt];
        return embeddedHash.SequenceEqual(CryptographicOperations.HashData(hash, saltedMessage));
    }

    // DB is zeros, then the byte 0x01, then the salt: its first byte that is not zero has to be that 0x01. No length takes any salt.
    private static bool TryFindSalt(ReadOnlySpan<byte> block, int? length, out ReadOnlySpan<byte> salt)
    {
        var separator = block.IndexOfAnyExcept((byte)0);
        salt = block[(separator + 1)..];
        return separator >= 0 && block[separator] == 0x01 && (length is null || length == salt.Length);
    }

    /// <summary>Exclusive-ors MGF1's mask (RFC 8017, appendix B.2.1) over <paramref name="block" />, which masks or unmasks it.</summary>
    /// <param name="block">The bytes to change.</param>
    /// <param name="seed">The seed of the mask: a PSS encoding's hash.</param>
    /// <param name="maskHash">The hash MGF1 uses: SHA1, SHA256, SHA384 or SHA512, or by its name SHA224, SHA512/224 or SHA512/256.</param>
    public static void ApplyMgf1Mask(Span<byte> block, ReadOnlySpan<byte> seed, HashAlgorithmName maskHash)
    {
        byte[] input = [.. seed, 0, 0, 0, 0];
        var offset = 0;
        for (var counter = 0; offset < block.Length; counter++)
        {
            BinaryPrimitives.WriteInt32BigEndian(input.AsSpan(seed.Length), counter);
            var mask = HashForMask(input, maskHash);
            for (var index = 0; index < mask.Length && offset < block.Length; index++)
            {
                block[offset++] ^= mask[index];
            }
        }
    }

    // Only a mask is made with SHA-512/224 and SHA-512/256: no TLS signature scheme hashes a message with either.
    private static byte[] HashForMask(byte[] input, HashAlgorithmName maskHash) => maskHash.Name switch
    {
        Sha512T224.Name => HashOnCompression<Sha512T224>(input),
        Sha512T256.Name => HashOnCompression<Sha512T256>(input),
        _ => DsaSignature.HashData(input, maskHash),
    };

    private static byte[] HashOnCompression<TCompression>(byte[] input)
        where TCompression : struct, IBigEndianCompressionFunction
    {
        var hash = new byte[TCompression.HashSize];
        FixedBlockMerkleDamgard<TCompression>.Hash([], [], input, input.Length, input.Length, hash);
        return hash;
    }
}
