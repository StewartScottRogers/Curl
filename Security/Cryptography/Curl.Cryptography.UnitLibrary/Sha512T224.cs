using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// The SHA-512/224 compression function (FIPS 180-4 sections 5.3.6.1 and 6.6): SHA-512's compression, which <see cref="Sha384" />
/// holds, from SHA-512/224's initial hash value, with the digest cut to its first 28 bytes. Exists because the BCL has no
/// SHA-512/224 on any platform. Constant-time, as <see cref="Sha384" /> is.
/// </summary>
internal readonly struct Sha512T224 : IBigEndianCompressionFunction
{
    /// <summary>The name a <see cref="HashAlgorithmName" /> gives this hash.</summary>
    public const string Name = "SHA512/224";

    /// <inheritdoc />
    public static int BlockSize => Sha384.BlockSize;

    /// <inheritdoc />
    public static int LengthFieldSize => Sha384.LengthFieldSize;

    /// <inheritdoc />
    public static int StateWords => Sha384.StateWords;

    /// <inheritdoc />
    public static int HashSize => 28;

    /// <inheritdoc />
    public static void Initialize(Span<ulong> state)
    {
        state[0] = 0x8c3d37c819544da2;
        state[1] = 0x73e1996689dcd4d6;
        state[2] = 0x1dfab7ae32ff9c82;
        state[3] = 0x679dd514582f9fcf;
        state[4] = 0x0f6d2b697bd44da8;
        state[5] = 0x77e36f7304c48942;
        state[6] = 0x3f9d85a86a1d36c8;
        state[7] = 0x1112e6ad91d692a1;
    }

    /// <inheritdoc />
    public static void Compress(Span<ulong> state, ReadOnlySpan<byte> block) => Sha384.Compress(state, block);

    /// <inheritdoc />
    public static void WriteDigest(ReadOnlySpan<ulong> state, Span<byte> destination)
    {
        Span<byte> longer = stackalloc byte[Sha384.HashSize];
        Sha384.WriteDigest(state, longer);
        longer[..HashSize].CopyTo(destination);
        CryptographicOperations.ZeroMemory(longer);
    }
}
