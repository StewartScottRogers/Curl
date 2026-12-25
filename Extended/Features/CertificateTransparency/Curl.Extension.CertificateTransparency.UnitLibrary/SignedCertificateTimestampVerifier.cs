using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Extension.Abstractions.CertificateTransparency;

namespace Curl.Extension.CertificateTransparency;

/// <summary>
/// Decides whether a server's certificate carries a valid SCT (RFC 6962 §5.2, RFC 9162 §8.1.3): an embedded SCT from a
/// log in the list, no later than now, whose signature the log's key verifies over the reconstructed precertificate entry.
/// </summary>
internal static class SignedCertificateTimestampVerifier
{
    /// <summary>The refusal when the server sent its certificate alone.</summary>
    internal const string NoIssuer = "Certificate Transparency: the server sent no issuer certificate to check its SCTs against";

    /// <summary>The refusal when no SCT is valid.</summary>
    internal const string NoValidTimestamp = "Certificate Transparency: the server certificate carries no valid SCT from a known log";

    /// <summary>The refusal when the certificate or its SCT list cannot be read.</summary>
    internal const string Malformed = "Certificate Transparency: the server certificate's SCT list is malformed";

    /// <summary>Checks the chain.</summary>
    /// <param name="peerCertificates">The DER certificates the server sent, its own first and its issuer next.</param>
    /// <param name="keysByLogId">Each known log's DER public key, by log ID in upper-case hexadecimal.</param>
    /// <param name="now">The time no SCT may be later than.</param>
    /// <returns><see langword="null" /> when at least one SCT is valid, otherwise why the chain is refused.</returns>
    internal static string? RefusalOf(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, IReadOnlyDictionary<string, byte[]> keysByLogId, DateTimeOffset now)
    {
        if (peerCertificates.Count < 2)
        {
            return NoIssuer;
        }

        try
        {
            return HasValidTimestamp(peerCertificates[0], peerCertificates[1], keysByLogId, now) ? null : NoValidTimestamp;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException or FormatException)
        {
            return Malformed;
        }
    }

    private static bool HasValidTimestamp(ReadOnlyMemory<byte> leaf, ReadOnlyMemory<byte> issuer, IReadOnlyDictionary<string, byte[]> keysByLogId, DateTimeOffset now)
    {
        var latest = (ulong)now.ToUnixTimeMilliseconds();
        return EmbeddedTimestampVerification.HasTrustedTimestamp(
            leaf,
            IssuerKeyOf(issuer),
            timestamp => timestamp.Timestamp <= latest ? keysByLogId.GetValueOrDefault(Convert.ToHexString(timestamp.LogId.Span)) : null);
    }

    private static byte[] IssuerKeyOf(ReadOnlyMemory<byte> issuer)
    {
        using var certificate = X509CertificateLoader.LoadCertificate(issuer.Span);
        return certificate.PublicKey.ExportSubjectPublicKeyInfo();
    }
}
