using System.Security.Cryptography;
using System.Text;

namespace Curl.Cryptography;

/// <summary>
/// PKCS#12's own password-based key derivation with SHA-1 (RFC 7292 appendix B.2), which its <c>pbeWithSHAAnd...</c> schemes
/// use. The base class library runs it only inside its PKCS#12 and PKCS #8 import, never by itself.
/// </summary>
/// <remarks>
/// Constant-time in the password's characters; its length and the iteration count shape the running time. Every buffer that
/// holds the password or a value derived from it is zeroed before the call returns.
/// </remarks>
public static class Pkcs12KeyDerivation
{
    /// <summary>The diversifier that derives an encryption key.</summary>
    public const byte EncryptionKey = 1;

    /// <summary>The diversifier that derives a CBC initialization vector.</summary>
    public const byte InitializationVector = 2;

    // SHA-1's block length, the v of appendix B.2.
    private const int BlockLength = 64;

    /// <summary>Fills <paramref name="destination" /> with bytes derived from the password.</summary>
    /// <param name="password">The password, taken as UTF-16 in big-endian order with a terminating null character, as appendix B.1 says; <see langword="null" /> for no bytes at all, which some tools take an empty password for.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="iterations">How often SHA-1 is applied to make each 20 bytes, at least 1.</param>
    /// <param name="diversifier"><see cref="EncryptionKey" /> or <see cref="InitializationVector" />.</param>
    /// <param name="destination">Receives the derived bytes.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="iterations" /> is below 1.</exception>
    public static void DeriveWithSha1(string? password, ReadOnlySpan<byte> salt, int iterations, byte diversifier, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(iterations, 1);
        byte[] passwordBytes = new byte[password is null ? 0 : (2 * password.Length) + 2];
        Encoding.BigEndianUnicode.GetBytes(password.AsSpan(), passwordBytes);
        int saltLength = LengthInWholeBlocks(salt.Length);

        // D || I of appendix B.2: a block of the diversifier, the salt repeated, the password repeated.
        byte[] input = new byte[BlockLength + saltLength + LengthInWholeBlocks(passwordBytes.Length)];
        byte[] digest = new byte[SHA1.HashSizeInBytes];
        byte[] increment = new byte[BlockLength];
        try
        {
            input.AsSpan(0, BlockLength).Fill(diversifier);
            Repeat(salt, input.AsSpan(BlockLength, saltLength));
            Repeat(passwordBytes, input.AsSpan(BlockLength + saltLength));
            while (true)
            {
                HashRepeatedly(input, iterations, digest);
                int taken = Math.Min(digest.Length, destination.Length);
                digest.AsSpan(0, taken).CopyTo(destination);
                destination = destination[taken..];
                if (destination.IsEmpty)
                {
                    return;
                }

                Repeat(digest, increment);
                AddToEachBlock(input.AsSpan(BlockLength), increment);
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

    private static int LengthInWholeBlocks(int length) => (length + BlockLength - 1) / BlockLength * BlockLength;

    private static void HashRepeatedly(byte[] input, int iterations, byte[] digest)
    {
        SHA1.HashData(input, digest);
        for (int iteration = 1; iteration < iterations; iteration++)
        {
            SHA1.HashData(digest, digest);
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

    // Each block becomes (block + increment + 1) mod 2^512, as big-endian integers.
    private static void AddToEachBlock(Span<byte> blocks, ReadOnlySpan<byte> increment)
    {
        for (int start = 0; start < blocks.Length; start += BlockLength)
        {
            int carry = 1;
            for (int index = BlockLength - 1; index >= 0; index--)
            {
                int sum = blocks[start + index] + increment[index] + carry;
                blocks[start + index] = (byte)sum;
                carry = sum >> 8;
            }
        }
    }
}
