using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// The parts of a Sigstore bundle (<c>application/vnd.dev.sigstore.bundle</c> v0.1 to v0.3, protobuf-specs
/// <c>sigstore_bundle.proto</c> in its proto3 JSON form) its signature is verified with.
/// </summary>
/// <param name="NeedsInclusionProof">Whether each log entry must carry an inclusion proof with a checkpoint: from v0.2 on. A v0.1 entry must carry a signed entry timestamp instead.</param>
/// <param name="Certificates">The DER certificates, the signing one first: <c>verificationMaterial.certificate</c> (v0.3), or <c>verificationMaterial.x509CertificateChain.certificates</c> (v0.1, v0.2). None when the bundle is signed with a managed key: its <c>verificationMaterial.publicKey</c> holds only an unauthenticated hint at which.</param>
/// <param name="Content">The <c>messageSignature</c> or <c>dsseEnvelope</c>, not verified.</param>
/// <param name="LogEntries">The <c>verificationMaterial.tlogEntries</c>, none of them verified.</param>
/// <param name="TimestampResponses">The DER RFC 3161 responses of <c>verificationMaterial.timestampVerificationData.rfc3161Timestamps</c>, none of them verified.</param>
internal sealed record SigstoreBundle(
    bool NeedsInclusionProof,
    IReadOnlyList<byte[]> Certificates,
    SignedContent Content,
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

    private static readonly string[] VerifierKinds = ["certificate", "x509CertificateChain", "publicKey"];

    /// <summary>Gets the DER signing certificate of a bundle that has one.</summary>
    public byte[] Certificate => Certificates[0];

    /// <summary>Gets the signature's bytes.</summary>
    public byte[] Signature => Content.Signature;

    /// <summary>Reads a bundle.</summary>
    /// <param name="json">The bundle's JSON bytes.</param>
    /// <returns>The bundle, or <see langword="null" /> when it is not a Sigstore bundle of a version from v0.1 to v0.3 holding either a message signature or a DSSE envelope with one signature, a certificate or key hint, and at least one transparency log entry or RFC 3161 timestamp.</returns>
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
            SigstoreBundle bundle = new(
                needsInclusionProof,
                CertificatesOf(material),
                ContentOf(root),
                [.. Proto3Json.ItemsOf(material, "tlogEntries").Select(LogEntryOf)],
                TimestampResponsesOf(material));
            return bundle.LogEntries.Count + bundle.TimestampResponses.Count > 0 ? bundle : null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        {
            return null;
        }
    }

    // The three are one protobuf "oneof": a bundle holds exactly one.
    private static List<byte[]> CertificatesOf(JsonElement material)
    {
        var kind = VerifierKinds.Single(name => Proto3Json.MemberOf(material, name) is not null);
        var verifier = material.GetProperty(kind);
        return kind switch
        {
            "certificate" => [RawBytesOf(verifier)],
            "x509CertificateChain" => CertificatesInChain(verifier),
            _ => verifier.ValueKind == JsonValueKind.Object ? [] : throw new FormatException(),
        };
    }

    private static List<byte[]> CertificatesInChain(JsonElement x509CertificateChain)
    {
        List<byte[]> chain = [.. x509CertificateChain.GetProperty("certificates").EnumerateArray().Select(RawBytesOf)];
        return chain.Count > 0 ? chain : throw new FormatException();
    }

    private static byte[] RawBytesOf(JsonElement certificate) => certificate.GetProperty("rawBytes").GetBytesFromBase64();

    // The two are one protobuf "oneof": a bundle holds exactly one.
    private static SignedContent ContentOf(JsonElement root) =>
        (Proto3Json.MemberOf(root, "messageSignature"), Proto3Json.MemberOf(root, "dsseEnvelope")) switch
        {
            ({ } message, null) => MessageSignatureOf(message),
            (null, { } envelope) => DsseEnvelopeOf(envelope),
            _ => throw new FormatException(),
        };

    private static MessageSignature MessageSignatureOf(JsonElement message)
    {
        var digest = message.GetProperty("messageDigest");
        return new(digest.GetProperty("algorithm").GetString() ?? string.Empty, digest.GetProperty("digest").GetBytesFromBase64(), message.GetProperty("signature").GetBytesFromBase64());
    }

    private static DsseEnvelope DsseEnvelopeOf(JsonElement envelope) =>
        new(
            envelope.GetProperty("payloadType").GetString() ?? string.Empty,
            envelope.GetProperty("payload").GetBytesFromBase64(),
            envelope.GetProperty("signatures").EnumerateArray().Single().GetProperty("sig").GetBytesFromBase64());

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
