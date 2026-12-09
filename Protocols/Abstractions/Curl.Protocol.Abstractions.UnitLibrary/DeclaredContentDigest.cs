using System.Security.Cryptography;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// One hash a storage service declared for the whole object it is sending, worked out over the bytes that arrive so
/// <see cref="StorageDownloadVerification"/> can tell whether they are the bytes the service declared.
/// </summary>
public sealed class DeclaredContentDigest : IDisposable
{
    private readonly byte[] expected;

    private readonly IncrementalHash? hash;

    private readonly Crc32Checksum? checksum;

    private DeclaredContentDigest(string source, byte[] expected, IncrementalHash? hash, Crc32Checksum? checksum)
    {
        Source = source;
        this.expected = expected;
        this.hash = hash;
        this.checksum = checksum;
    }

    /// <summary>Gets what declared the hash, as <c>x-goog-hash md5</c> or <c>Content-MD5</c>, for the message.</summary>
    public string Source { get; }

    /// <summary>Starts checking against a declared hash.</summary>
    /// <param name="source">What declared it (a header name, and the algorithm when the header holds several).</param>
    /// <param name="algorithm">One of <c>md5</c>, <c>sha1</c>, <c>sha256</c>, <c>crc32</c> or <c>crc32c</c>; any other is not checked.</param>
    /// <param name="expected">The declared hash bytes.</param>
    /// <returns>The check, or <see langword="null"/> for an algorithm that is not checked.</returns>
    public static DeclaredContentDigest? Start(string source, string algorithm, byte[] expected) => algorithm switch
    {
        "md5" => new DeclaredContentDigest(source, expected, IncrementalHash.CreateHash(HashAlgorithmName.MD5), null),
        "sha1" => new DeclaredContentDigest(source, expected, IncrementalHash.CreateHash(HashAlgorithmName.SHA1), null),
        "sha256" => new DeclaredContentDigest(source, expected, IncrementalHash.CreateHash(HashAlgorithmName.SHA256), null),
        "crc32" => new DeclaredContentDigest(source, expected, null, new Crc32Checksum(Crc32Checksum.Iso3309Polynomial)),
        "crc32c" => new DeclaredContentDigest(source, expected, null, new Crc32Checksum(Crc32Checksum.CastagnoliPolynomial)),
        _ => null,
    };

    /// <summary>Adds <paramref name="block"/> to the bytes the hash covers.</summary>
    /// <param name="block">The next bytes.</param>
    public void Append(ReadOnlySpan<byte> block)
    {
        hash?.AppendData(block);
        checksum?.Append(block);
    }

    /// <summary>Tells whether every byte appended so far hashes to what the service declared; ends the check.</summary>
    /// <returns><see langword="true"/> when they do.</returns>
    public bool Matches() => CryptographicOperations.FixedTimeEquals(hash?.GetHashAndReset() ?? checksum!.CurrentChecksum(), expected);

    /// <inheritdoc/>
    public void Dispose() => hash?.Dispose();
}
