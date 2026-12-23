using System.Security.Cryptography.X509Certificates;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Adds the issuer of a <c>--cert</c> certificate that stands alone, when a trust anchor is it, as OpenSSL does when it is
/// given no chain: the one certificate that issued it and nothing above, since curl trusts a partial chain (measured with
/// curl 8.24.0 on OpenSSL 4.1.1, ADR-1735).
/// </summary>
internal static class ClientCertificateIssuer
{
    /// <summary>Completes a client certificate that has no further certificates with its issuer.</summary>
    /// <param name="clientCertificate">The certificate presented, or <see langword="null" /> for none.</param>
    /// <param name="trustAnchorsFor">Gives the certificates the trust store lists, those of the issuer's name among them; asked only when an issuer is looked for.</param>
    /// <param name="securityLevel">The OpenSSL security level the issuer's key must reach once the server asks for the certificate.</param>
    /// <param name="now">The time a listed issuer is preferred for being valid at.</param>
    /// <returns>The certificate with its issuer after it, or as given: it has a chain, is self-signed, or no anchor issued it.</returns>
    internal static TlsClientCertificate? Complete(TlsClientCertificate? clientCertificate, Func<X500DistinguishedName, IEnumerable<X509Certificate2>> trustAnchorsFor, int securityLevel, DateTimeOffset now)
    {
        if (clientCertificate is not { CertificateChain: [var der] })
        {
            return clientCertificate;
        }

        using var certificate = X509CertificateLoader.LoadCertificate(der);
        return IssuerOf(certificate, trustAnchorsFor, now) is { } issuer
            ? clientCertificate with { CertificateChain = [der, issuer.RawData], IsChainRefused = CertificateSecurityLevel.OfKey(issuer) < securityLevel }
            : clientCertificate;
    }

    // OpenSSL's X509_STORE_CTX_get1_issuer: the first issuer valid now, else the one that expires last.
    private static X509Certificate2? IssuerOf(X509Certificate2 certificate, Func<X500DistinguishedName, IEnumerable<X509Certificate2>> trustAnchorsFor, DateTimeOffset now)
    {
        if (HasName(certificate, certificate.IssuerName))
        {
            return null;
        }

        X509Certificate2[] issuers = [.. trustAnchorsFor(certificate.IssuerName).Where(anchor => Issued(anchor, certificate))];
        return issuers.FirstOrDefault(issuer => issuer.NotBefore <= now && now <= issuer.NotAfter) ?? issuers.MaxBy(issuer => issuer.NotAfter);
    }

    // The names meet and the key identifiers do not differ. The issuer's basic constraints and key usage are not looked at:
    // curl sends one that is no CA and may not sign certificates (measured, ADR-1735).
    private static bool Issued(X509Certificate2 anchor, X509Certificate2 certificate) =>
        HasName(anchor, certificate.IssuerName) && HasIdentifiedKey(anchor, certificate);

    private static bool HasName(X509Certificate2 certificate, X500DistinguishedName name) =>
        certificate.SubjectName.RawData.AsSpan().SequenceEqual(name.RawData);

    private static bool HasIdentifiedKey(X509Certificate2 anchor, X509Certificate2 certificate)
    {
        var wanted = certificate.Extensions.OfType<X509AuthorityKeyIdentifierExtension>().FirstOrDefault()?.KeyIdentifier;
        var own = anchor.Extensions.OfType<X509SubjectKeyIdentifierExtension>().FirstOrDefault()?.SubjectKeyIdentifierBytes;
        return wanted is null || own is null || wanted.Value.Span.SequenceEqual(own.Value.Span);
    }

}
