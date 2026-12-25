using System.Formats.Asn1;
using System.Security.Cryptography.X509Certificates;
using Curl.Extension.Abstractions.CertificateTransparency;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies that a certificate transparency log took a signing certificate in (Sigstore client specification, "Certificate"):
/// a signed certificate timestamp embedded in it is by a trusted log (RFC 6962 section 3.2). Without that, a certificate a
/// Fulcio authority issued in secret would be accepted, and the identity's owner could never find out (ADR-1770).
/// </summary>
internal static class CertificateLogging
{
    private const string NotLogged = "the bundle's certificate carries no signed certificate timestamp by a trusted certificate transparency log";

    /// <summary>Verifies the certificate's embedded timestamps.</summary>
    /// <param name="certificate">The signing certificate.</param>
    /// <param name="issuerPublicKey">The DER <c>SubjectPublicKeyInfo</c> of the authority that issued it.</param>
    /// <param name="logs">The trusted logs. When there are none, a certificate without timestamps passes: the trusted root's owner runs no log.</param>
    /// <returns>Why the certificate fails, or <see langword="null" /> when one timestamp verifies.</returns>
    public static string? FailureOf(X509Certificate2 certificate, byte[] issuerPublicKey, IReadOnlyList<CertificateLogKey> logs)
    {
        if (logs.Count == 0 && certificate.Extensions[EmbeddedTimestampVerification.ExtensionOid] is null)
        {
            return null;
        }

        try
        {
            return EmbeddedTimestampVerification.HasTrustedTimestamp(certificate.RawData, issuerPublicKey, timestamp => KeyOfLogNamedBy(timestamp, logs)) ? null : NotLogged;
        }
        catch (Exception exception) when (exception is AsnContentException or FormatException)
        {
            return NotLogged;
        }
    }

    private static byte[]? KeyOfLogNamedBy(SignedCertificateTimestamp timestamp, IReadOnlyList<CertificateLogKey> logs) =>
        logs.FirstOrDefault(log => log.LogId.AsSpan().SequenceEqual(timestamp.LogId.Span) && WasInUse(log, timestamp.Timestamp))?.PublicKey;

    // Capped, because the milliseconds may be past the last time .NET can hold.
    private static bool WasInUse(CertificateLogKey log, ulong milliseconds) =>
        log.ValidFor.Contains(DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Min(milliseconds, (ulong)DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())));
}
