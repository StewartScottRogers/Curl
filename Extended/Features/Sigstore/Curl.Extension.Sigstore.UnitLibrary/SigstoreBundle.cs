using System.Security.Cryptography;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The parts of a Sigstore bundle (<c>application/vnd.dev.sigstore.bundle</c> v0.1 to v0.3, protobuf-specs
/// <c>sigstore_bundle.proto</c> in its proto3 JSON form) a <c>messageSignature</c> is verified with.
/// </summary>
/// <param name="NeedsInclusionProof">Whether each log entry must carry an inclusion proof with a checkpoint: from v0.2 on. A v0.1 entry must carry a signed entry timestamp instead.</param>
/// <param name="Certificate">The DER signing certificate: <c>verificationMaterial.certificate</c> (v0.3), or the first of <c>verificationMaterial.x509CertificateChain.certificates</c> (v0.1, v0.2).</param>
/// <param name="DigestAlgorithm">The <c>messageSignature.messageDigest.algorithm</c>, such as <c>SHA2_256</c>.</param>
/// <param name="Digest">The <c>messageSignature.messageDigest.digest</c> bytes.</param>
/// <param name="Signature">The <c>messageSignature.signature</c> bytes.</param>
/// <param name="LogEntries">The <c>verificationMaterial.tlogEntries</c>, none of them verified.</param>
/// <param name="TimestampResponses">The DER RFC 3161 responses of <c>verificationMaterial.timestampVerificationData.rfc3161Timestamps</c>, none of them verified.</param>
internal sealed record SigstoreBundle(
    bool NeedsInclusionProof,
    byte[] Certificate,
    string DigestAlgorithm,
    byte[] Digest,
    byte[] Signature,
    IReadOnlyList<TransparencyLogEntry> LogEntries,
    IReadOnlyList<byte[]> TimestampResponses)
{
    // Both spellings of a version are in use; a version this library does not know is refused, not guessed at.
    private static readonly Dictionary<string, bool> NeedsInclusionProofByMediaType = new(StringComparer.Ordinal)
    {
        ["application/vnd.dev.sigstore.bundle+json;version=0.1"] = false,
        ["application/vnd.dev.sigstore.bundle.v0.1+json"] = false,
        ["application/vnd.dev.sigstore.bundle+json;version=0.2"] = true,
        ["application/vnd.dev.sigstore.bundle.v0.2+json"] = true,
        ["application/vnd.dev.sigstore.bundle+json;version=0.3"] = true,
        ["application/vnd.dev.sigstore.bundle.v0.3+json"] = true,
    };

    /// <summary>Reads a bundle.</summary>
    /// <param name="json">The bundle's JSON bytes.</param>
    /// <returns>The bundle, or <see langword="null" /> when it is not a Sigstore bundle of a version from v0.1 to v0.3 holding a message signature, a certificate and at least one transparency log entry or RFC 3161 timestamp.</returns>
    public static SigstoreBundle? Parse(ReadOnlyMemory<byte> json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (!NeedsInclusionProofByMediaType.TryGetValue(root.GetProperty("mediaType").GetString() ?? string.Empty, out var needsInclusionProof))
            {
                return null;
            }

            var material = root.GetProperty("verificationMaterial");
            var signature = root.GetProperty("messageSignature");
            var digest = signature.GetProperty("messageDigest");
            SigstoreBundle bundle = new(
                needsInclusionProof,
                CertificateOf(material),
                digest.GetProperty("algorithm").GetString() ?? string.Empty,
                digest.GetProperty("digest").GetBytesFromBase64(),
                signature.GetProperty("signature").GetBytesFromBase64(),
                [.. Proto3Json.ItemsOf(material, "tlogEntries").Select(LogEntryOf)],
                TimestampResponsesOf(material));
            return bundle.LogEntries.Count + bundle.TimestampResponses.Count > 0 ? bundle : null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Tells whether the bundle's message digest is the SHA-256 of <paramref name="artifact" />.</summary>
    /// <param name="artifact">The downloaded bytes.</param>
    /// <returns><see langword="true" /> when the algorithm is <c>SHA2_256</c> and the digest matches.</returns>
    public bool DigestMatches(ReadOnlySpan<byte> artifact) =>
        DigestAlgorithm == "SHA2_256" && CryptographicOperations.FixedTimeEquals(SHA256.HashData(artifact), Digest);

    private static byte[] CertificateOf(JsonElement material) =>
        (material.TryGetProperty("certificate", out var certificate)
            ? certificate
            : material.GetProperty("x509CertificateChain").GetProperty("certificates").EnumerateArray().First())
        .GetProperty("rawBytes").GetBytesFromBase64();

    private static TransparencyLogEntry LogEntryOf(JsonElement entry) =>
        new(
            Proto3Json.BytesOf(Proto3Json.MemberOf(entry, "logId"), "keyId"),
            Proto3Json.Int64Of(entry, "logIndex"),
            DateTimeOffset.FromUnixTimeSeconds(Proto3Json.Int64Of(entry, "integratedTime")),
            Proto3Json.BytesOf(entry, "canonicalizedBody"),
            Proto3Json.BytesOf(Proto3Json.MemberOf(entry, "inclusionPromise"), "signedEntryTimestamp"),
            Proto3Json.MemberOf(entry, "inclusionProof") is { } proof ? InclusionProofOf(proof) : null);

    private static MerkleInclusionProof InclusionProofOf(JsonElement proof) =>
        new(
            Proto3Json.Int64Of(proof, "logIndex"),
            Proto3Json.Int64Of(proof, "treeSize"),
            Proto3Json.BytesOf(proof, "rootHash"),
            [.. Proto3Json.ItemsOf(proof, "hashes").Select(hash => hash.GetBytesFromBase64())],
            Proto3Json.MemberOf(proof, "checkpoint") is { } checkpoint && Proto3Json.MemberOf(checkpoint, "envelope") is { } envelope ? envelope.GetString()! : string.Empty);

    private static IReadOnlyList<byte[]> TimestampResponsesOf(JsonElement material) =>
        Proto3Json.MemberOf(material, "timestampVerificationData") is { } timestamps
            ? [.. Proto3Json.ItemsOf(timestamps, "rfc3161Timestamps").Select(timestamp => timestamp.GetProperty("signedTimestamp").GetBytesFromBase64())]
            : [];
}
