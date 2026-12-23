using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Tls;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// Finds, among the certificates a server sent, those on a certification path of its own certificate: the ones a
/// PKIX-TA(0) or DANE-TA(2) record may match (RFC 6698 section 2.1.1, RFC 7671 section 5.2, ADR-1803). A server may
/// send any certificate, so one that did not issue its own says nothing about it.
/// </summary>
internal static class ServerCertificateIssuers
{
    /// <summary>
    /// Walks up from the server's certificate, one level of issuers at a time, whatever order the certificates came in.
    /// An issuer signed the certificate below it, is a CA allowed to sign certificates and to have that many
    /// intermediates below it (RFC 5280 sections 4.2.1.3 and 4.2.1.9), and is in date.
    /// </summary>
    /// <param name="chain">The certificates as DER, the server's own first.</param>
    /// <param name="now">The time the issuers must be valid at.</param>
    /// <returns>The issuers, nearest first; never the server's own certificate as sent first.</returns>
    public static IReadOnlyList<byte[]> Among(IReadOnlyList<byte[]> chain, DateTimeOffset now)
    {
        List<byte[]> issuers = [];
        List<byte[]> unreached = [.. chain.Skip(1)];
        List<byte[]> level = [.. chain.Take(1)];
        for (int intermediatesBelow = 0; level.Count > 0; intermediatesBelow++)
        {
            level = IssuersOfAny(level, unreached, intermediatesBelow, now);
            unreached.RemoveAll(level.Contains);
            issuers.AddRange(level);
        }

        return issuers;
    }

    private static List<byte[]> IssuersOfAny(List<byte[]> issued, List<byte[]> candidates, int intermediatesBelow, DateTimeOffset now) =>
        [.. candidates.Where(candidate =>
            issued.Exists(certificate => CertificateIssuance.IsIssuedBy(certificate, candidate))
            && MayIssue(candidate, intermediatesBelow, now))];

    private static bool MayIssue(byte[] certificate, int intermediatesBelow, DateTimeOffset now)
    {
        try
        {
            using X509Certificate2 parsed = X509CertificateLoader.LoadCertificate(certificate);
            return IsInDate(parsed, now) && IsCaFor(parsed, intermediatesBelow) && MaySignCertificates(parsed);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool IsInDate(X509Certificate2 certificate, DateTimeOffset now) =>
        now.UtcDateTime >= certificate.NotBefore.ToUniversalTime() && now.UtcDateTime <= certificate.NotAfter.ToUniversalTime();

    private static bool IsCaFor(X509Certificate2 certificate, int intermediatesBelow) =>
        certificate.Extensions.OfType<X509BasicConstraintsExtension>().ToArray() is [{ CertificateAuthority: true } constraints]
        && (!constraints.HasPathLengthConstraint || constraints.PathLengthConstraint >= intermediatesBelow);

    // A CA without the key usage extension may sign certificates (RFC 5280 section 6.1.4, step (n)).
    private static bool MaySignCertificates(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509KeyUsageExtension>().All(usage => usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign));
}
