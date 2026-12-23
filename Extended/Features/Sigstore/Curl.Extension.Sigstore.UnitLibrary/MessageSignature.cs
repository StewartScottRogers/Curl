namespace Curl.Extension.Sigstore;

/// <summary>A bundle's <c>messageSignature</c>: a signature over the artifact.</summary>
/// <param name="DigestAlgorithm">The <c>messageDigest.algorithm</c>, such as <c>SHA2_256</c>.</param>
/// <param name="Digest">The <c>messageDigest.digest</c> bytes.</param>
/// <param name="Signature">The <c>signature</c> bytes.</param>
internal sealed record MessageSignature(string DigestAlgorithm, byte[] Digest, byte[] Signature) : SignedContent(Signature)
{
    /// <inheritdoc />
    public override string? MismatchWith(ReadOnlySpan<byte> artifact) =>
        NamedSha2Digest.IsOf(DigestAlgorithm, Digest, artifact) ? null : "the download's SHA-2 digest is not the bundle's message digest";

    /// <inheritdoc />
    public override ReadOnlySpan<byte> SignedBytesFor(ReadOnlySpan<byte> artifact) => artifact;

    /// <inheritdoc />
    public override bool HasSignedBytesDigest(string? algorithm, byte[] digest) =>
        NamedSha2Digest.HashNamed(algorithm).Equals(NamedSha2Digest.HashNamed(DigestAlgorithm)) && digest.AsSpan().SequenceEqual(Digest);

    /// <inheritdoc />
    public override bool HasPayloadDigest(string? algorithm, byte[] digest) => false;
}
