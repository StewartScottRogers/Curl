using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// The IDEA block cipher (X. Lai, "On the Design and Security of Block Ciphers", 1992): 64-bit blocks, a 128-bit key and eight and a half
/// rounds. <see cref="EncryptBlock" /> and <see cref="DecryptBlock" /> are single blocks (ECB); <see cref="BlockCipherModes" /> chains them.
/// </summary>
/// <remarks>
/// Constant-time in the key and the data: it has no tables, and the multiplication modulo 65537 neither branches nor divides. It exists
/// because curl's LibreSSL build opens PKCS#12 files encrypted with it and the BCL has no IDEA (ADR-1932). The subkeys are held in the
/// instance and zeroed by <see cref="Dispose" />.
/// </remarks>
public sealed class Idea : IDisposable
{
    /// <summary>The length in bytes of a block.</summary>
    public const int BlockSize = 8;

    /// <summary>The length in bytes of a key.</summary>
    public const int KeySize = 16;

    private const int Rounds = 8;

    private const int SubkeysPerRound = 6;

    private const int SubkeyCount = (Rounds * SubkeysPerRound) + 4;

    private const int Modulus = 0x10001;

    private readonly ushort[] encryptionSubkeys = new ushort[SubkeyCount];

    private readonly ushort[] decryptionSubkeys = new ushort[SubkeyCount];

    private bool disposed;

    /// <summary>Runs IDEA's key schedule on <paramref name="key" />.</summary>
    /// <exception cref="ArgumentException"><paramref name="key" /> is not <see cref="KeySize" /> bytes.</exception>
    public Idea(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"IDEA needs a key of {KeySize} bytes; this is {key.Length}.", nameof(key));
        }

        ExpandEncryptionSubkeys(key, encryptionSubkeys);
        InvertSubkeys(encryptionSubkeys, decryptionSubkeys);
    }

    /// <summary>The 52 subkeys for encryption; all zero after <see cref="Dispose" />.</summary>
    internal ReadOnlySpan<ushort> EncryptionSubkeys => encryptionSubkeys;

    /// <summary>The 52 subkeys for decryption; all zero after <see cref="Dispose" />.</summary>
    internal ReadOnlySpan<ushort> DecryptionSubkeys => decryptionSubkeys;

    /// <summary>Encrypts the one block <paramref name="source" /> into <paramref name="destination" />, which may be the same span.</summary>
    /// <exception cref="ArgumentException">A span is not <see cref="BlockSize" /> bytes.</exception>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public void EncryptBlock(ReadOnlySpan<byte> source, Span<byte> destination) => TransformBlock(source, destination, encryptionSubkeys);

    /// <summary>Decrypts the one block <paramref name="source" /> into <paramref name="destination" />, which may be the same span.</summary>
    /// <exception cref="ArgumentException">A span is not <see cref="BlockSize" /> bytes.</exception>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public void DecryptBlock(ReadOnlySpan<byte> source, Span<byte> destination) => TransformBlock(source, destination, decryptionSubkeys);

    /// <summary>Zeroes the subkeys; any later call throws <see cref="ObjectDisposedException" />.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(encryptionSubkeys.AsSpan()));
        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(decryptionSubkeys.AsSpan()));
        disposed = true;
    }

    /// <summary>Multiplies modulo 65537, where 0 stands for 65536.</summary>
    internal static ushort Multiply(ushort left, ushort right)
    {
        // 0 becomes 65536 without a branch.
        ulong product = (((left - 1u) & 0xFFFF) + 1UL) * (((right - 1u) & 0xFFFF) + 1UL);

        // 65536 is -1 to the modulus, so the product is its low half less its high half.
        int remainder = (int)(product & 0xFFFF) - (int)(product >> 16);
        return (ushort)(remainder + (Modulus & (remainder >> 31)));
    }

    /// <summary>The inverse modulo 65537, a prime: the value to the power 65535.</summary>
    internal static ushort Invert(ushort value)
    {
        ushort result = value;
        for (int bit = 1; bit < 16; bit++)
        {
            result = Multiply(Multiply(result, result), value);
        }

        return result;
    }

    // Eight subkeys are the key itself, the next eight the key rotated left by 25 bits, and so on.
    private static void ExpandEncryptionSubkeys(ReadOnlySpan<byte> key, Span<ushort> subkeys)
    {
        UInt128 rotated = BinaryPrimitives.ReadUInt128BigEndian(key);
        for (int index = 0; index < SubkeyCount; index++)
        {
            int position = index % 8;
            subkeys[index] = (ushort)(rotated >> (112 - (16 * position)));
            if (position == 7)
            {
                rotated = UInt128.RotateLeft(rotated, 25);
            }
        }
    }

    private static void InvertSubkeys(ReadOnlySpan<ushort> subkeys, Span<ushort> inverse)
    {
        for (int round = 0; round <= Rounds; round++)
        {
            ReadOnlySpan<ushort> undone = subkeys[(SubkeysPerRound * (Rounds - round))..];
            Span<ushort> undoing = inverse[(SubkeysPerRound * round)..];

            // A round swaps its middle words, so the additions of all but the outermost two change places.
            int swap = round is 0 or Rounds ? 0 : 1;
            undoing[0] = Invert(undone[0]);
            undoing[1 + swap] = (ushort)-undone[1];
            undoing[2 - swap] = (ushort)-undone[2];
            undoing[3] = Invert(undone[3]);
        }

        for (int round = 0; round < Rounds; round++)
        {
            subkeys.Slice((SubkeysPerRound * (Rounds - 1 - round)) + 4, 2).CopyTo(inverse[((SubkeysPerRound * round) + 4)..]);
        }
    }

    private void TransformBlock(ReadOnlySpan<byte> source, Span<byte> destination, ushort[] subkeys)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (source.Length != BlockSize || destination.Length != BlockSize)
        {
            throw new ArgumentException($"IDEA takes and gives blocks of {BlockSize} bytes; these are {source.Length} and {destination.Length}.");
        }

        ushort first = BinaryPrimitives.ReadUInt16BigEndian(source);
        ushort second = BinaryPrimitives.ReadUInt16BigEndian(source[2..]);
        ushort third = BinaryPrimitives.ReadUInt16BigEndian(source[4..]);
        ushort fourth = BinaryPrimitives.ReadUInt16BigEndian(source[6..]);
        ReadOnlySpan<ushort> remaining = subkeys;
        for (int round = 0; round < Rounds; round++)
        {
            first = Multiply(first, remaining[0]);
            second += remaining[1];
            third += remaining[2];
            fourth = Multiply(fourth, remaining[3]);
            ushort left = Multiply((ushort)(first ^ third), remaining[4]);
            ushort right = Multiply((ushort)((second ^ fourth) + left), remaining[5]);
            left += right;
            (first, second, third, fourth) = ((ushort)(first ^ right), (ushort)(third ^ right), (ushort)(second ^ left), (ushort)(fourth ^ left));
            remaining = remaining[SubkeysPerRound..];
        }

        BinaryPrimitives.WriteUInt16BigEndian(destination, Multiply(first, remaining[0]));
        BinaryPrimitives.WriteUInt16BigEndian(destination[2..], (ushort)(third + remaining[1]));
        BinaryPrimitives.WriteUInt16BigEndian(destination[4..], (ushort)(second + remaining[2]));
        BinaryPrimitives.WriteUInt16BigEndian(destination[6..], Multiply(fourth, remaining[3]));
    }
}
