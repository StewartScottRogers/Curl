using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// The SHA-512/256 compression function (FIPS 180-4 sections 5.3.6.2 and 6.7): SHA-512's compression, which <see cref="Sha384" />
/// holds, from SHA-512/256's initial hash value, with the digest cut to its first 32 bytes. Exists because the BCL has no
/// SHA-512/256 on any platform. Constant-time, as <see cref="Sha384" /> is.
/// </summary>
internal readonly struct Sha512T256 : IBigEndianCompressionFunction
{
    /// <summary>The name a <see cref="HashAlgorithmName" /> gives this hash.</summary>
    public const string Name = "SHA512/256";

    /// <inheritdoc />
    public static int BlockSize => Sha384.BlockSize;

    /// <inheritdoc />
    public static int LengthFieldSize => Sha384.LengthFieldSize;

    /// <inheritdoc />
    public static int StateWords => Sha384.StateWords;

    /// <inheritdoc />
    public static int HashSize => 32;

    /// <inheritdoc />
    public static void Initialize(Span<ulong> state)
    {
        state[0] = 0x22312194fc2bf72c;
        state[1] = 0x9f555fa3c84c64c2;
        state[2] = 0x2393b86b6f53b151;
        state[3] = 0x963877195940eabd;
        state[4] = 0x96283ee2a88effe3;
        state[5] = 0xbe5e1e2553863992;
        state[6] = 0x2b0199fc2c85b8aa;
        state[7] = 0x0eb72ddc81c52ca2;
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
