using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// PBKDF2 (RFC 8018 section 5.2) with the HMAC of any hash <see cref="HmacByHashName" /> has. The base class library's
/// <see cref="Rfc2898DeriveBytes" /> takes SHA-1, SHA-256, SHA-384 and SHA-512 on every platform and runs those; MD5, SHA-224,
/// SHA-512/224, SHA-512/256 and SHA-3 are derived here.
/// </summary>
/// <remarks>
/// Constant-time in the password; its length, the iteration count and the lengths of the salt and the key shape the running time.
/// The intermediate blocks are zeroed after use.
/// </remarks>
public static class Pbkdf2
{
    private static readonly HashSet<HashAlgorithmName> BaseClassLibraryHashes =
        [HashAlgorithmName.SHA1, HashAlgorithmName.SHA256, HashAlgorithmName.SHA384, HashAlgorithmName.SHA512];

    /// <summary>Fills <paramref name="destination" /> with a key derived from the password.</summary>
    /// <param name="hash">The hash of the pseudorandom function, HMAC.</param>
    /// <param name="password">The password's bytes.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="iterations">How often the HMAC is applied for each block of the key, at least 1.</param>
    /// <param name="destination">Receives the derived key, as long as wanted.</param>
    /// <exception cref="ArgumentException"><see cref="HmacByHashName" /> has no HMAC with <paramref name="hash" />.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations" /> is below 1.</exception>
    public static void DeriveKey(HashAlgorithmName hash, ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, int iterations, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        if (BaseClassLibraryHashes.Contains(hash))
        {
            Rfc2898DeriveBytes.Pbkdf2(password, salt, destination, iterations, hash);
        }
        else
        {
            DeriveKeyByHand(hash, password, salt, iterations, destination);
        }
    }

    private static void DeriveKeyByHand(HashAlgorithmName hash, ReadOnlySpan<byte> password, ReadOnlySpan<byte> salt, int iterations, Span<byte> destination)
    {
        // U1 is the HMAC of the salt and the block's number, each later U that of the one before; the block is their exclusive-or.
        byte[] saltAndNumber = [.. salt, 0, 0, 0, 0];
        byte[] previous = new byte[HmacByHashName.HashSize(hash)];
        byte[] block = new byte[previous.Length];
        try
        {
            for (int number = 1; !destination.IsEmpty; number++)
            {
                BinaryPrimitives.WriteInt32BigEndian(saltAndNumber.AsSpan(salt.Length), number);
                HmacByHashName.HashData(hash, password, saltAndNumber, previous);
                previous.CopyTo(block, 0);
                for (int iteration = 1; iteration < iterations; iteration++)
                {
                    HmacByHashName.HashData(hash, password, previous, previous);
                    Xor(block, previous);
                }

                int taken = Math.Min(block.Length, destination.Length);
                block.AsSpan(0, taken).CopyTo(destination);
                destination = destination[taken..];
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(previous);
            CryptographicOperations.ZeroMemory(block);
        }
    }

    private static void Xor(byte[] block, byte[] other)
    {
        for (int index = 0; index < block.Length; index++)
        {
            block[index] ^= other[index];
        }
    }
}
