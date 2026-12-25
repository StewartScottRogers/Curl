using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// What a transparency log entry's body says was signed. Without comparing it with the bundle, an entry lifted from
/// anywhere in the log would vouch for this bundle.
/// </summary>
/// <param name="HashAlgorithm">The name of the hash the digest was made with, in either of Sigstore's spellings.</param>
/// <param name="Digest">The digest.</param>
/// <param name="IsPayloadDigest">Whether the digest is of a DSSE envelope's payload, not of the bytes that were signed.</param>
/// <param name="Signature">The signature.</param>
/// <param name="Verifier">What the signature verifies with: the DER signing certificate, or the DER <c>SubjectPublicKeyInfo</c> of a managed key.</param>
internal sealed record LoggedSignature(string? HashAlgorithm, byte[] Digest, bool IsPayloadDigest, byte[] Signature, byte[] Verifier)
{
    private static readonly Dictionary<string, Func<JsonElement, LoggedSignature>> ReadersByKindAndVersion = new(StringComparer.Ordinal)
    {
        ["hashedrekord 0.0.1"] = InRekordVersion1,
        ["rekord 0.0.1"] = InRekordVersion1,
        ["hashedrekord 0.0.2"] = InHashedRekordVersion2,
        ["dsse 0.0.1"] = InDsse,
        ["intoto 0.0.2"] = InIntoto,
    };

    /// <summary>Tells whether a log entry is for a bundle's signature.</summary>
    /// <param name="canonicalizedBody">The entry's body: Rekor's <c>hashedrekord</c> 0.0.1 or 0.0.2, <c>rekord</c> 0.0.1, <c>dsse</c> 0.0.1 or <c>intoto</c> 0.0.2.</param>
    /// <param name="bundle">The bundle.</param>
    /// <param name="verifier">The DER certificate or managed key the bundle is verified with.</param>
    /// <returns><see langword="true" /> when the body names the digest of what the bundle signs, its signature and the verifier.</returns>
    public static bool IsFor(byte[] canonicalizedBody, SigstoreBundle bundle, byte[] verifier) =>
        Parse(canonicalizedBody) is { } logged
        && logged.HasDigestOf(bundle.Content)
        && logged.Signature.AsSpan().SequenceEqual(bundle.Signature)
        && logged.Verifier.AsSpan().SequenceEqual(verifier);

    private bool HasDigestOf(SignedContent content) =>
        IsPayloadDigest ? content.HasPayloadDigest(HashAlgorithm, Digest) : content.HasSignedBytesDigest(HashAlgorithm, Digest);

    private static LoggedSignature? Parse(byte[] canonicalizedBody)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalizedBody);
            var body = document.RootElement;
            return ReadersByKindAndVersion.TryGetValue($"{body.GetProperty("kind").GetString()} {body.GetProperty("apiVersion").GetString()}", out var read)
                ? read(body.GetProperty("spec"))
                : null;
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException)
        {
            return null;
        }
    }

    private static LoggedSignature InRekordVersion1(JsonElement spec)
    {
        var signature = spec.GetProperty("signature");
        return new(
            AlgorithmIn(spec.GetProperty("data").GetProperty("hash")),
            HexDigestIn(spec.GetProperty("data").GetProperty("hash")),
            IsPayloadDigest: false,
            signature.GetProperty("content").GetBytesFromBase64(),
            VerifierIn(signature.GetProperty("publicKey").GetProperty("content")));
    }

    private static LoggedSignature InHashedRekordVersion2(JsonElement spec)
    {
        var record = spec.GetProperty("hashedRekordV002");
        var signature = record.GetProperty("signature");
        return new(
            AlgorithmIn(record.GetProperty("data")),
            record.GetProperty("data").GetProperty("digest").GetBytesFromBase64(),
            IsPayloadDigest: false,
            signature.GetProperty("content").GetBytesFromBase64(),
            (Proto3Json.MemberOf(signature.GetProperty("verifier"), "x509Certificate") ?? signature.GetProperty("verifier").GetProperty("publicKey")).GetProperty("rawBytes").GetBytesFromBase64());
    }

    private static LoggedSignature InDsse(JsonElement spec)
    {
        var signature = spec.GetProperty("signatures").EnumerateArray().Single();
        return new(
            AlgorithmIn(spec.GetProperty("payloadHash")),
            HexDigestIn(spec.GetProperty("payloadHash")),
            IsPayloadDigest: true,
            signature.GetProperty("signature").GetBytesFromBase64(),
            VerifierIn(signature.GetProperty("verifier")));
    }

    private static LoggedSignature InIntoto(JsonElement spec)
    {
        var content = spec.GetProperty("content");
        var signature = content.GetProperty("envelope").GetProperty("signatures").EnumerateArray().Single();
        return new(
            AlgorithmIn(content.GetProperty("payloadHash")),
            HexDigestIn(content.GetProperty("payloadHash")),
            IsPayloadDigest: true,
            Convert.FromBase64String(Encoding.UTF8.GetString(signature.GetProperty("sig").GetBytesFromBase64())), // The log encodes the envelope's base64 once more.
            VerifierIn(signature.GetProperty("publicKey")));
    }

    private static string? AlgorithmIn(JsonElement hash) => hash.GetProperty("algorithm").GetString();

    private static byte[] HexDigestIn(JsonElement hash) => Convert.FromHexString(hash.GetProperty("value").GetString()!);

    private static byte[] VerifierIn(JsonElement base64OfPem)
    {
        var pem = Encoding.UTF8.GetString(base64OfPem.GetBytesFromBase64());
        return Convert.FromBase64String(pem[PemEncoding.Find(pem).Base64Data]);
    }
}
