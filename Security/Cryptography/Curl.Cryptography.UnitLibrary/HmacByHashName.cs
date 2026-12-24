using System.Security.Cryptography;

namespace Curl.Cryptography;

/// <summary>
/// HMAC (RFC 2104) with the hash a <see cref="HashAlgorithmName" /> names: MD5, SHA1, SHA224, SHA256, SHA384, SHA512, SHA512/224,
/// SHA512/256, SHA3-224, SHA3-256, SHA3-384 or SHA3-512. Exists because the base class library has no HMAC with SHA-224, SHA-512/224,
/// SHA-512/256 or SHA3-224 on any platform and none with the other SHA-3 hashes on macOS; it runs the rest itself.
/// </summary>
/// <remarks>
/// Constant-time in the key and the data; only their lengths shape the running time. The hand-built MACs zero the padded key and
/// the inner hash after use. Compare MACs with <see cref="CryptographicOperations.FixedTimeEquals" />.
/// </remarks>
public static class HmacByHashName
{
    private const byte InnerPadByte = 0x36;

    private const byte OuterPadByte = 0x5c;

    private static readonly Dictionary<string, (int HashSize, ComputeMac ComputeMac)> Macs = new()
    {
        ["MD5"] = (HMACMD5.HashSizeInBytes, (key, data, destination) => HMACMD5.HashData(key, data, destination)),
        ["SHA1"] = (HMACSHA1.HashSizeInBytes, (key, data, destination) => HMACSHA1.HashData(key, data, destination)),
        ["SHA224"] = (Sha224.HashSize, ComputeOnCompression<Sha224>),
        ["SHA256"] = (HMACSHA256.HashSizeInBytes, (key, data, destination) => HMACSHA256.HashData(key, data, destination)),
        ["SHA384"] = (HMACSHA384.HashSizeInBytes, (key, data, destination) => HMACSHA384.HashData(key, data, destination)),
        ["SHA512"] = (HMACSHA512.HashSizeInBytes, (key, data, destination) => HMACSHA512.HashData(key, data, destination)),
        [Sha512T224.Name] = (Sha512T224.HashSize, ComputeOnCompression<Sha512T224>),
        [Sha512T256.Name] = (Sha512T256.HashSize, ComputeOnCompression<Sha512T256>),
        ["SHA3-224"] = (Sha3.Sha3_224HashSize, ComputeOnSha3),
        ["SHA3-256"] = (Sha3.Sha3_256HashSize, ComputeOnSha3),
        ["SHA3-384"] = (Sha3.Sha3_384HashSize, ComputeOnSha3),
        ["SHA3-512"] = (Sha3.Sha3_512HashSize, ComputeOnSha3),
    };

    private delegate void ComputeMac(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, Span<byte> destination);

    /// <summary>Gives the length in bytes of the hash, and so of its HMAC.</summary>
    /// <param name="hash">One of the hashes above.</param>
    /// <returns>The length.</returns>
    /// <exception cref="ArgumentException"><paramref name="hash" /> is none of them.</exception>
    public static int HashSize(HashAlgorithmName hash) => MacOf(hash).HashSize;

    /// <summary>Writes the HMAC of <paramref name="data" /> under <paramref name="key" /> to <paramref name="destination" />.</summary>
    /// <param name="hash">One of the hashes above.</param>
    /// <param name="key">The key, of any length.</param>
    /// <param name="data">The message.</param>
    /// <param name="destination">Receives the MAC; exactly <see cref="HashSize" /> bytes.</param>
    /// <exception cref="ArgumentException"><paramref name="hash" /> is none of them, or <paramref name="destination" /> is not its length.</exception>
    public static void HashData(HashAlgorithmName hash, ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, Span<byte> destination)
    {
        var (hashSize, computeMac) = MacOf(hash);
        if (destination.Length != hashSize)
        {
            throw new ArgumentException($"HMAC-{hash.Name} needs a {hashSize}-byte destination; this is {destination.Length}.", nameof(destination));
        }

        computeMac(key, data, destination);
    }

    private static (int HashSize, ComputeMac ComputeMac) MacOf(HashAlgorithmName hash) =>
        Macs.TryGetValue(hash.Name ?? string.Empty, out var mac)
            ? mac
            : throw new ArgumentException($"There is no HMAC here with the hash {hash.Name}.", nameof(hash));

    private static void ComputeOnCompression<TCompression>(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, Span<byte> destination)
        where TCompression : struct, IBigEndianCompressionFunction =>
        FixedBlockHmac.Compute<TCompression>(key, [], data, data.Length, data.Length, destination);

    // FIPS 202 section 7: HMAC's block length B is the sponge's rate. The hash is the one as long as the destination.
    private static void ComputeOnSha3(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, Span<byte> destination)
    {
        byte[] pad = new byte[Sha3.Rate(destination.Length)];
        byte[] innerHash = new byte[destination.Length];
        using KeccakSponge sponge = new(pad.Length, Sha3.DomainPadding);
        try
        {
            if (key.Length > pad.Length)
            {
                sponge.Absorb(key);
                sponge.Squeeze(pad.AsSpan(0, destination.Length));
            }
            else
            {
                key.CopyTo(pad);
            }

            HashAfterPad(sponge, pad, InnerPadByte, data, innerHash);
            HashAfterPad(sponge, pad, InnerPadByte ^ OuterPadByte, innerHash, destination);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pad);
            CryptographicOperations.ZeroMemory(innerHash);
        }
    }

    /// <summary>Changes every byte of the pad by exclusive-or, then hashes the pad and the data.</summary>
    private static void HashAfterPad(KeccakSponge sponge, byte[] pad, int change, ReadOnlySpan<byte> data, Span<byte> hash)
    {
        for (int index = 0; index < pad.Length; index++)
        {
            pad[index] ^= (byte)change;
        }

        sponge.Reset();
        sponge.Absorb(pad);
        sponge.Absorb(data);
        sponge.Squeeze(hash);
    }
}
