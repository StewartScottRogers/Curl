using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// What a transparency log entry's body says was signed. Without comparing it with the bundle, an entry lifted from
/// anywhere in the log would vouch for this bundle.
/// </summary>
/// <param name="HashAlgorithm">The hash the digest was made with, in the bundle's spelling, such as <c>SHA2_256</c>.</param>
/// <param name="Digest">The digest of the signed bytes.</param>
/// <param name="Signature">The signature.</param>
/// <param name="Certificate">The DER signing certificate.</param>
internal sealed record LoggedSignature(string HashAlgorithm, byte[] Digest, byte[] Signature, byte[] Certificate)
{
    /// <summary>Tells whether a log entry is for a bundle's signature.</summary>
    /// <param name="canonicalizedBody">The entry's body: Rekor's <c>hashedrekord</c> 0.0.1 or 0.0.2, or <c>rekord</c> 0.0.1.</param>
    /// <param name="bundle">The bundle.</param>
    /// <returns><see langword="true" /> when the body names the bundle's digest, signature and certificate.</returns>
    public static bool IsFor(byte[] canonicalizedBody, SigstoreBundle bundle) =>
        Parse(canonicalizedBody) is { } logged
        && logged.HashAlgorithm == bundle.DigestAlgorithm
        && logged.Digest.AsSpan().SequenceEqual(bundle.Digest)
        && logged.Signature.AsSpan().SequenceEqual(bundle.Signature)
        && logged.Certificate.AsSpan().SequenceEqual(bundle.Certificate);

    private static LoggedSignature? Parse(byte[] canonicalizedBody)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalizedBody);
            var body = document.RootElement;
            var spec = body.GetProperty("spec");
            return $"{body.GetProperty("kind").GetString()} {body.GetProperty("apiVersion").GetString()}" switch
            {
                "hashedrekord 0.0.1" or "rekord 0.0.1" => InVersion1(spec),
                "hashedrekord 0.0.2" => InHashedRekordVersion2(spec.GetProperty("hashedRekordV002")),
                _ => null,
            };
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException or CryptographicException)
        {
            return null;
        }
    }

    private static LoggedSignature InVersion1(JsonElement spec)
    {
        var hash = spec.GetProperty("data").GetProperty("hash");
        var signature = spec.GetProperty("signature");
        return new(
            hash.GetProperty("algorithm").GetString() == "sha256" ? "SHA2_256" : string.Empty,
            Convert.FromHexString(hash.GetProperty("value").GetString()!),
            signature.GetProperty("content").GetBytesFromBase64(),
            CertificateIn(signature.GetProperty("publicKey").GetProperty("content").GetBytesFromBase64()));
    }

    private static LoggedSignature InHashedRekordVersion2(JsonElement record)
    {
        var data = record.GetProperty("data");
        var signature = record.GetProperty("signature");
        return new(
            data.GetProperty("algorithm").GetString()!,
            data.GetProperty("digest").GetBytesFromBase64(),
            signature.GetProperty("content").GetBytesFromBase64(),
            signature.GetProperty("verifier").GetProperty("x509Certificate").GetProperty("rawBytes").GetBytesFromBase64());
    }

    private static byte[] CertificateIn(byte[] pem)
    {
        using var certificate = X509Certificate2.CreateFromPem(Encoding.UTF8.GetString(pem));
        return certificate.RawData;
    }
}
