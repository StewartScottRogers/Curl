using System.Security.Cryptography;

namespace Curl.Extension.Sigstore;

/// <summary>A SHA-2 digest named as Sigstore names it: <c>SHA2_256</c> in protobuf messages, <c>sha256</c> in Rekor v1 entries and in-toto statements.</summary>
internal static class NamedSha2Digest
{
    private static readonly Dictionary<string, HashAlgorithmName> HashesByName = new(StringComparer.Ordinal)
    {
        ["SHA2_256"] = HashAlgorithmName.SHA256,
        ["sha256"] = HashAlgorithmName.SHA256,
        ["SHA2_384"] = HashAlgorithmName.SHA384,
        ["sha384"] = HashAlgorithmName.SHA384,
        ["SHA2_512"] = HashAlgorithmName.SHA512,
        ["sha512"] = HashAlgorithmName.SHA512,
    };

    /// <summary>Tells whether <paramref name="digest" /> is the digest of <paramref name="data" />.</summary>
    /// <param name="algorithm">The hash's name, in either spelling.</param>
    /// <param name="digest">The digest.</param>
    /// <param name="data">The bytes.</param>
    /// <returns><see langword="true" /> when it is; <see langword="false" /> also for a hash other than SHA-256, SHA-384 and SHA-512.</returns>
    public static bool IsOf(string? algorithm, ReadOnlySpan<byte> digest, ReadOnlySpan<byte> data) =>
        HashNamed(algorithm) is { } hash && CryptographicOperations.HashData(hash, data).AsSpan().SequenceEqual(digest);

    /// <summary>Gives the hash of a name.</summary>
    /// <param name="algorithm">The name, in either spelling.</param>
    /// <returns>The hash, or <see langword="null" /> for a name other than those of SHA-256, SHA-384 and SHA-512.</returns>
    public static HashAlgorithmName? HashNamed(string? algorithm) =>
        HashesByName.TryGetValue(algorithm ?? string.Empty, out var hash) ? hash : null;
}
