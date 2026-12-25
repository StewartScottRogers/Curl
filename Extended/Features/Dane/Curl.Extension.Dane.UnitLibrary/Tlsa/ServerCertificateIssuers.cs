using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Tls;

namespace Curl.Extension.Dane.Tlsa;

/// <summary>
/// Finds, among the certificates a server sent, those on a certification path of its own certificate: the ones a
/// PKIX-TA(0) or DANE-TA(2) record may match (RFC 6698 section 2.1.1, RFC 7671 section 5.2, ADR-1803). A server may
/// send any certificate, so one that did not issue its own says nothing about it. An issuer Curl cannot tell may vouch
/// for the server is left out (ADR-1821).
/// </summary>
internal static class ServerCertificateIssuers
{
    private const string ServerAuthenticationOid = "1.3.6.1.5.5.7.3.1";
    private const string AnyExtendedKeyUsageOid = "2.5.29.37.0";

    // Key usage, basic constraints, name constraints and extended key usage.
    private static readonly string[] EvaluatedExtensionOids = ["2.5.29.15", "2.5.29.19", "2.5.29.30", "2.5.29.37"];

    /// <summary>
    /// Walks up from the server's certificate, one level of issuers at a time, whatever order the certificates came in.
    /// An issuer signed the certificate below it, is a CA allowed to sign certificates and to have that many
    /// intermediates below it (RFC 5280 sections 4.2.1.3 and 4.2.1.9), is in date, allows the server's names under its name
    /// constraints (<see cref="IssuerNameConstraints" />), may issue for servers when it has an extended key usage, and has
    /// no critical extension this check does not evaluate.
    /// </summary>
    /// <param name="chain">The certificates as DER, the server's own first.</param>
    /// <param name="serverName">The DNS name of the server connected to.</param>
    /// <param name="now">The time the issuers must be valid at.</param>
    /// <returns>The issuers, nearest first; never the server's own certificate as sent first.</returns>
    public static IReadOnlyList<byte[]> Among(IReadOnlyList<byte[]> chain, string serverName, DateTimeOffset now)
    {
        IssuerNameConstraints nameConstraints = new(serverName, chain.FirstOrDefault() ?? []);
        List<byte[]> issuers = [];
        List<byte[]> unreached = [.. chain.Skip(1)];
        List<byte[]> level = [.. chain.Take(1)];
        for (int intermediatesBelow = 0; level.Count > 0; intermediatesBelow++)
        {
            level = IssuersOfAny(level, unreached, issuer => IsInDate(issuer, now) && IsCaFor(issuer, intermediatesBelow) && MayIssueForServer(issuer, nameConstraints));
            unreached.RemoveAll(level.Contains);
            issuers.AddRange(level);
        }

        return issuers;
    }

    private static List<byte[]> IssuersOfAny(List<byte[]> issued, List<byte[]> candidates, Func<X509Certificate2, bool> mayIssue) =>
        [.. candidates.Where(candidate =>
            issued.Exists(certificate => CertificateIssuance.IsIssuedBy(certificate, candidate))
            && IsReadAndAccepted(candidate, mayIssue))];

    private static bool IsReadAndAccepted(byte[] certificate, Func<X509Certificate2, bool> mayIssue)
    {
        try
        {
            using X509Certificate2 parsed = X509CertificateLoader.LoadCertificate(certificate);
            return mayIssue(parsed);
        }
        catch (Exception exception) when (exception is CryptographicException or AsnContentException)
        {
            return false;
        }
    }

    private static bool MayIssueForServer(X509Certificate2 issuer, IssuerNameConstraints nameConstraints) =>
        MaySignCertificates(issuer)
        && MayIssueServerCertificates(issuer)
        && HasNoUnevaluatedCriticalExtension(issuer)
        && nameConstraints.Allow(issuer);

    private static bool IsInDate(X509Certificate2 certificate, DateTimeOffset now) =>
        now.UtcDateTime >= certificate.NotBefore.ToUniversalTime() && now.UtcDateTime <= certificate.NotAfter.ToUniversalTime();

    private static bool IsCaFor(X509Certificate2 certificate, int intermediatesBelow) =>
        certificate.Extensions.OfType<X509BasicConstraintsExtension>().ToArray() is [{ CertificateAuthority: true } constraints]
        && (!constraints.HasPathLengthConstraint || constraints.PathLengthConstraint >= intermediatesBelow);

    // A CA without the key usage extension may sign certificates (RFC 5280 section 6.1.4, step (n)).
    private static bool MaySignCertificates(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509KeyUsageExtension>().All(usage => usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign));

    // An issuer's extended key usage limits what it may issue for, as OpenSSL and Windows read it.
    private static bool MayIssueServerCertificates(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().All(usage =>
            usage.EnhancedKeyUsages[ServerAuthenticationOid] is not null || usage.EnhancedKeyUsages[AnyExtendedKeyUsageOid] is not null);

    // Policy mappings and constraints among them: a verifier rejects a critical extension it does not process (RFC 5280 section 4.2).
    private static bool HasNoUnevaluatedCriticalExtension(X509Certificate2 certificate) =>
        certificate.Extensions.All(extension => !extension.Critical || EvaluatedExtensionOids.Contains(extension.Oid!.Value));
}
