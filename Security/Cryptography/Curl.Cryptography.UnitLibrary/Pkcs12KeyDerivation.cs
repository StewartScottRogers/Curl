using System.Security.Cryptography;
using System.Text;

namespace Curl.Cryptography;

/// <summary>
/// PKCS#12's own password-based key derivation (RFC 7292 appendix B.2), which its <c>pbeWithSHAAnd...</c> schemes use with SHA-1
/// and its MAC with the MAC's hash. The base class library runs it only inside its PKCS#12 and PKCS #8 import, never by itself.
/// </summary>
/// <remarks>
/// Constant-time in the password's characters; its length and the iteration count shape the running time. Every buffer that
/// holds the password or a value derived from it is zeroed before the call returns.
/// </remarks>
public static class Pkcs12KeyDerivation
{
    /// <summary>The diversifier that derives a MAC key.</summary>
    public const byte MacKey = 3;

    /// <summary>The diversifier that derives an encryption key.</summary>
    public const byte EncryptionKey = 1;

    /// <summary>The diversifier that derives a CBC initialization vector.</summary>
    public const byte InitializationVector = 2;


    /// <summary>Fills <paramref name="destination" /> with bytes derived from the password with SHA-1.</summary>
    /// <param name="password">The password, taken as UTF-16 in big-endian order with a terminating null character, as appendix B.1 says; <see langword="null" /> for no bytes at all, which some tools take an empty password for.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="iterations">How often SHA-1 is applied to make each 20 bytes, at least 1.</param>
    /// <param name="diversifier"><see cref="EncryptionKey" /> or <see cref="InitializationVector" />.</param>
    /// <param name="destination">Receives the derived bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations" /> is below 1.</exception>
    public static void DeriveWithSha1(string? password, ReadOnlySpan<byte> salt, int iterations, byte diversifier, Span<byte> destination) =>
        Derive(HashAlgorithmName.SHA1, password, salt, iterations, diversifier, destination);

    /// <summary>Fills <paramref name="destination" /> with bytes derived from the password with the hash.</summary>
    /// <param name="hash">SHA-1, SHA-256, SHA-384 or SHA-512.</param>
    /// <param name="password">The password, as <see cref="DeriveWithSha1" /> takes it.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="iterations">How often the hash is applied to make each digest's length of bytes, at least 1.</param>
    /// <param name="diversifier"><see cref="MacKey" />, <see cref="EncryptionKey" /> or <see cref="InitializationVector" />.</param>
    /// <param name="destination">Receives the derived bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations" /> is below 1.</exception>
    public static void Derive(HashAlgorithmName hash, string? password, ReadOnlySpan<byte> salt, int iterations, byte diversifier, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        byte[] passwordBytes = new byte[password is null ? 0 : (2 * password.Length) + 2];
        Encoding.BigEndianUnicode.GetBytes(password.AsSpan(), passwordBytes);
        byte[] digest = CryptographicOperations.HashData(hash, []);

        // The v of appendix B.2: the hash's block length, 64 bytes up to SHA-256 and 128 above it.
        int blockLength = digest.Length > SHA256.HashSizeInBytes ? 128 : 64;
        int saltLength = LengthInWholeBlocks(salt.Length, blockLength);

        // D || I of appendix B.2: a block of the diversifier, the salt repeated, the password repeated.
        byte[] input = new byte[blockLength + saltLength + LengthInWholeBlocks(passwordBytes.Length, blockLength)];
        byte[] increment = new byte[blockLength];
        try
        {
            input.AsSpan(0, blockLength).Fill(diversifier);
            Repeat(salt, input.AsSpan(blockLength, saltLength));
            Repeat(passwordBytes, input.AsSpan(blockLength + saltLength));
            while (true)
            {
                HashRepeatedly(hash, input, iterations, digest);
                int taken = Math.Min(digest.Length, destination.Length);
                digest.AsSpan(0, taken).CopyTo(destination);
                destination = destination[taken..];
                if (destination.IsEmpty)
                {
                    return;
                }

                Repeat(digest, increment);
                AddToEachBlock(input.AsSpan(blockLength), increment);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(passwordBytes);
            CryptographicOperations.ZeroMemory(input);
            CryptographicOperations.ZeroMemory(digest);
            CryptographicOperations.ZeroMemory(increment);
        }
    }

    private static int LengthInWholeBlocks(int length, int blockLength) => (length + blockLength - 1) / blockLength * blockLength;

    private static void HashRepeatedly(HashAlgorithmName hash, byte[] input, int iterations, byte[] digest)
    {
        CryptographicOperations.HashData(hash, input, digest);
        for (int iteration = 1; iteration < iterations; iteration++)
        {
            CryptographicOperations.HashData(hash, digest, digest);
        }
    }

    // Fills the destination with the source over and over; an empty source has an empty destination.
    private static void Repeat(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        for (int index = 0; index < destination.Length; index++)
        {
            destination[index] = source[index % source.Length];
        }
    }

    // Each block becomes (block + increment + 1) mod 2^(8v), as big-endian integers.
    private static void AddToEachBlock(Span<byte> blocks, ReadOnlySpan<byte> increment)
    {
        for (int start = 0; start < blocks.Length; start += increment.Length)
        {
            int carry = 1;
            for (int index = increment.Length - 1; index >= 0; index--)
            {
                int sum = blocks[start + index] + increment[index] + carry;
                blocks[start + index] = (byte)sum;
                carry = sum >> 8;
            }
        }
    }
}
