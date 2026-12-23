using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies a Rekor v1 signed entry timestamp, the log's promise to include an entry (Sigstore client specification,
/// "Transparency Log Entry"): an ECDSA SHA-256 signature by the log's key over the RFC 8785 canonical JSON of the entry's
/// <c>body</c>, <c>integratedTime</c>, <c>logID</c> and <c>logIndex</c>. It is what authenticates an
/// <c>integratedTime</c>; an inclusion proof and its checkpoint do not cover that time.
/// </summary>
internal static class SignedEntryTimestamp
{
    /// <summary>Gives the time a trusted log logged the bundle's signature.</summary>
    /// <param name="entry">One of the bundle's transparency log entries.</param>
    /// <param name="bundle">The bundle, whose digest, signature and certificate the entry must be for.</param>
    /// <param name="logs">The trusted logs.</param>
    /// <returns>The entry's integrated time, or <see langword="null" /> when no trusted log signed it for this bundle.</returns>
    public static DateTimeOffset? AuthenticatedTimeOf(TransparencyLogEntry entry, SigstoreBundle bundle, IReadOnlyList<TransparencyLogKey> logs) =>
        logs.Any(log => IsSignedBy(log, entry)) && IsForBundle(entry.CanonicalizedBody, bundle) ? entry.IntegratedTime : null;

    /// <summary>Gives the bytes a log signs for an entry.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The canonical JSON. Base64, hexadecimal and integers need no JSON escape.</returns>
    internal static byte[] SignedBytesOf(TransparencyLogEntry entry) =>
        Encoding.UTF8.GetBytes(string.Create(
            CultureInfo.InvariantCulture,
            $"{{\"body\":\"{Convert.ToBase64String(entry.CanonicalizedBody)}\",\"integratedTime\":{entry.IntegratedTime.ToUnixTimeSeconds()},\"logID\":\"{Convert.ToHexStringLower(entry.LogId)}\",\"logIndex\":{entry.LogIndex}}}"));

    private static bool IsSignedBy(TransparencyLogKey log, TransparencyLogEntry entry) =>
        log.LogId.AsSpan().SequenceEqual(entry.LogId) && log.ValidFor.Contains(entry.IntegratedTime) && SignatureVerifies(log, entry);

    private static bool SignatureVerifies(TransparencyLogKey log, TransparencyLogEntry entry)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(log.PublicKey, out _);
            return key.VerifyData(SignedBytesOf(entry), entry.SignedTimestamp, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
        }
        catch (CryptographicException)
        {
            return false; // Not an ECDSA key, such as a Rekor v2 log's Ed25519 one: such a log signs no entry timestamp.
        }
    }

    // Without this, a signed entry timestamp lifted from any other entry in the log would date this bundle.
    // hashedrekord 0.0.1 and rekord 0.0.1 both hold the three values at these paths.
    private static bool IsForBundle(byte[] canonicalizedBody, SigstoreBundle bundle)
    {
        try
        {
            using var document = JsonDocument.Parse(canonicalizedBody);
            var spec = document.RootElement.GetProperty("spec");
            var hash = spec.GetProperty("data").GetProperty("hash");
            var signature = spec.GetProperty("signature");
            return hash.GetProperty("algorithm").GetString() == "sha256"
                && Convert.FromHexString(hash.GetProperty("value").GetString()!).AsSpan().SequenceEqual(bundle.Digest)
                && signature.GetProperty("content").GetBytesFromBase64().AsSpan().SequenceEqual(bundle.Signature)
                && CertificateIn(signature.GetProperty("publicKey").GetProperty("content").GetBytesFromBase64()).AsSpan().SequenceEqual(bundle.Certificate);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException or CryptographicException)
        {
            return false;
        }
    }

    private static byte[] CertificateIn(byte[] pem)
    {
        using var certificate = X509Certificate2.CreateFromPem(Encoding.UTF8.GetString(pem));
        return certificate.RawData;
    }
}
