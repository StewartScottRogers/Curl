using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// The SM4 block cipher (GB/T 32907-2016, in English in draft-ribose-cfrg-sm4): 128-bit blocks, a 128-bit key and 32 rounds.
/// <see cref="EncryptBlock" /> and <see cref="DecryptBlock" /> are single blocks (ECB); <see cref="BlockCipherModes" /> chains them.
/// </summary>
/// <remarks>
/// Constant-time in the key and the data: the substitution reads every entry of the S-box in order and keeps the ones it needs by
/// mask, as ARIA's does (ADR-0395). It exists because curl's builds open PKCS#12 files encrypted with it and the BCL has no SM4
/// (ADR-1915). The round keys are held in the instance and zeroed by <see cref="Dispose" />.
/// </remarks>
public sealed class Sm4 : IDisposable
{
    /// <summary>The length in bytes of a block.</summary>
    public const int BlockSize = 16;

    /// <summary>The length in bytes of a key.</summary>
    public const int KeySize = 16;

    private const int Rounds = 32;

    // Section 6.2: the family key FK.
    private static readonly uint[] FamilyKey = [0xA3B1BAC6, 0x56AA3350, 0x677D9197, 0xB27022DC];

    // Section 6.2.1: the S-box.
    private static ReadOnlySpan<byte> SubstitutionBox =>
    [
        0xD6, 0x90, 0xE9, 0xFE, 0xCC, 0xE1, 0x3D, 0xB7, 0x16, 0xB6, 0x14, 0xC2, 0x28, 0xFB, 0x2C, 0x05,
        0x2B, 0x67, 0x9A, 0x76, 0x2A, 0xBE, 0x04, 0xC3, 0xAA, 0x44, 0x13, 0x26, 0x49, 0x86, 0x06, 0x99,
        0x9C, 0x42, 0x50, 0xF4, 0x91, 0xEF, 0x98, 0x7A, 0x33, 0x54, 0x0B, 0x43, 0xED, 0xCF, 0xAC, 0x62,
        0xE4, 0xB3, 0x1C, 0xA9, 0xC9, 0x08, 0xE8, 0x95, 0x80, 0xDF, 0x94, 0xFA, 0x75, 0x8F, 0x3F, 0xA6,
        0x47, 0x07, 0xA7, 0xFC, 0xF3, 0x73, 0x17, 0xBA, 0x83, 0x59, 0x3C, 0x19, 0xE6, 0x85, 0x4F, 0xA8,
        0x68, 0x6B, 0x81, 0xB2, 0x71, 0x64, 0xDA, 0x8B, 0xF8, 0xEB, 0x0F, 0x4B, 0x70, 0x56, 0x9D, 0x35,
        0x1E, 0x24, 0x0E, 0x5E, 0x63, 0x58, 0xD1, 0xA2, 0x25, 0x22, 0x7C, 0x3B, 0x01, 0x21, 0x78, 0x87,
        0xD4, 0x00, 0x46, 0x57, 0x9F, 0xD3, 0x27, 0x52, 0x4C, 0x36, 0x02, 0xE7, 0xA0, 0xC4, 0xC8, 0x9E,
        0xEA, 0xBF, 0x8A, 0xD2, 0x40, 0xC7, 0x38, 0xB5, 0xA3, 0xF7, 0xF2, 0xCE, 0xF9, 0x61, 0x15, 0xA1,
        0xE0, 0xAE, 0x5D, 0xA4, 0x9B, 0x34, 0x1A, 0x55, 0xAD, 0x93, 0x32, 0x30, 0xF5, 0x8C, 0xB1, 0xE3,
        0x1D, 0xF6, 0xE2, 0x2E, 0x82, 0x66, 0xCA, 0x60, 0xC0, 0x29, 0x23, 0xAB, 0x0D, 0x53, 0x4E, 0x6F,
        0xD5, 0xDB, 0x37, 0x45, 0xDE, 0xFD, 0x8E, 0x2F, 0x03, 0xFF, 0x6A, 0x72, 0x6D, 0x6C, 0x5B, 0x51,
        0x8D, 0x1B, 0xAF, 0x92, 0xBB, 0xDD, 0xBC, 0x7F, 0x11, 0xD9, 0x5C, 0x41, 0x1F, 0x10, 0x5A, 0xD8,
        0x0A, 0xC1, 0x31, 0x88, 0xA5, 0xCD, 0x7B, 0xBD, 0x2D, 0x74, 0xD0, 0x12, 0xB8, 0xE5, 0xB4, 0xB0,
        0x89, 0x69, 0x97, 0x4A, 0x0C, 0x96, 0x77, 0x7E, 0x65, 0xB9, 0xF1, 0x09, 0xC5, 0x6E, 0xC6, 0x84,
        0x18, 0xF0, 0x7D, 0xEC, 0x3A, 0xDC, 0x4D, 0x20, 0x79, 0xEE, 0x5F, 0x3E, 0xD7, 0xCB, 0x39, 0x48,
    ];

    private readonly uint[] encryptionRoundKeys = new uint[Rounds];

    private readonly uint[] decryptionRoundKeys = new uint[Rounds];

    private bool disposed;

    /// <summary>Runs SM4's key schedule on <paramref name="key" />.</summary>
    /// <exception cref="ArgumentException"><paramref name="key" /> is not <see cref="KeySize" /> bytes.</exception>
    public Sm4(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"SM4 needs a key of {KeySize} bytes; this is {key.Length}.", nameof(key));
        }

        ExpandRoundKeys(key, encryptionRoundKeys);
        for (int round = 0; round < Rounds; round++)
        {
            decryptionRoundKeys[round] = encryptionRoundKeys[Rounds - 1 - round];
        }
    }

    /// <summary>The round keys rk0 to rk31; all zero after <see cref="Dispose" />.</summary>
    internal ReadOnlySpan<uint> EncryptionRoundKeys => encryptionRoundKeys;

    /// <summary>The round keys in decryption's order; all zero after <see cref="Dispose" />.</summary>
    internal ReadOnlySpan<uint> DecryptionRoundKeys => decryptionRoundKeys;

    /// <summary>Encrypts the one block <paramref name="source" /> into <paramref name="destination" />, which may be the same span.</summary>
    /// <exception cref="ArgumentException">A span is not <see cref="BlockSize" /> bytes.</exception>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public void EncryptBlock(ReadOnlySpan<byte> source, Span<byte> destination) => TransformBlock(source, destination, encryptionRoundKeys);

    /// <summary>Decrypts the one block <paramref name="source" /> into <paramref name="destination" />, which may be the same span.</summary>
    /// <exception cref="ArgumentException">A span is not <see cref="BlockSize" /> bytes.</exception>
    /// <exception cref="ObjectDisposedException">The instance has been disposed.</exception>
    public void DecryptBlock(ReadOnlySpan<byte> source, Span<byte> destination) => TransformBlock(source, destination, decryptionRoundKeys);

    /// <summary>Zeroes the round keys; any later call throws <see cref="ObjectDisposedException" />.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(encryptionRoundKeys.AsSpan()));
        CryptographicOperations.ZeroMemory(MemoryMarshal.AsBytes(decryptionRoundKeys.AsSpan()));
        disposed = true;
    }

    // Section 7.3: rk(i) = K(i+4) = K(i) xor T'(K(i+1) xor K(i+2) xor K(i+3) xor CK(i)).
    private static void ExpandRoundKeys(ReadOnlySpan<byte> key, Span<uint> roundKeys)
    {
        uint first = BinaryPrimitives.ReadUInt32BigEndian(key) ^ FamilyKey[0];
        uint second = BinaryPrimitives.ReadUInt32BigEndian(key[4..]) ^ FamilyKey[1];
        uint third = BinaryPrimitives.ReadUInt32BigEndian(key[8..]) ^ FamilyKey[2];
        uint fourth = BinaryPrimitives.ReadUInt32BigEndian(key[12..]) ^ FamilyKey[3];
        for (int round = 0; round < Rounds; round++)
        {
            uint substituted = Substitute(second ^ third ^ fourth ^ ConstantKey(round));
            uint next = first ^ substituted ^ BitOperations.RotateLeft(substituted, 13) ^ BitOperations.RotateLeft(substituted, 23);
            (first, second, third, fourth) = (second, third, fourth, next);
            roundKeys[round] = next;
        }
    }

    // Section 7.3.2: byte j of CK(i) is (4i + j) * 7 mod 256.
    private static uint ConstantKey(int round)
    {
        uint word = 0;
        for (int index = 0; index < 4; index++)
        {
            word = (word << 8) | (byte)(((4 * round) + index) * 7);
        }

        return word;
    }

    private static uint Substitute(uint word) => (uint)Aria.SubstituteBytes(word, SubstitutionBox);

    // Sections 6.1 and 7.1: 32 rounds, and the last four words in reverse order.
    private void TransformBlock(ReadOnlySpan<byte> source, Span<byte> destination, uint[] roundKeys)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (source.Length != BlockSize || destination.Length != BlockSize)
        {
            throw new ArgumentException($"SM4 takes and gives blocks of {BlockSize} bytes; these are {source.Length} and {destination.Length}.");
        }

        uint first = BinaryPrimitives.ReadUInt32BigEndian(source);
        uint second = BinaryPrimitives.ReadUInt32BigEndian(source[4..]);
        uint third = BinaryPrimitives.ReadUInt32BigEndian(source[8..]);
        uint fourth = BinaryPrimitives.ReadUInt32BigEndian(source[12..]);
        foreach (uint roundKey in roundKeys)
        {
            uint substituted = Substitute(second ^ third ^ fourth ^ roundKey);
            uint next = first ^ substituted ^ BitOperations.RotateLeft(substituted, 2) ^ BitOperations.RotateLeft(substituted, 10)
                ^ BitOperations.RotateLeft(substituted, 18) ^ BitOperations.RotateLeft(substituted, 24);
            (first, second, third, fourth) = (second, third, fourth, next);
        }

        BinaryPrimitives.WriteUInt32BigEndian(destination, fourth);
        BinaryPrimitives.WriteUInt32BigEndian(destination[4..], third);
        BinaryPrimitives.WriteUInt32BigEndian(destination[8..], second);
        BinaryPrimitives.WriteUInt32BigEndian(destination[12..], first);
    }
}
