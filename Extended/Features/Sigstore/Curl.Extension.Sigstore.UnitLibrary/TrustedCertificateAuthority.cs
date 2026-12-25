using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore;

/// <summary>A trusted Fulcio or timestamp authority's certificates: self-signed roots, and the intermediates beside them.</summary>
/// <param name="Certificates">The certificates, in any order.</param>
/// <param name="ValidFor">When the authority was in use.</param>
internal sealed record TrustedCertificateAuthority(X509Certificate2Collection Certificates, ValidityPeriod ValidFor)
{
    /// <summary>Tells whether <paramref name="certificate" /> chains to one of the authority's roots at <paramref name="time" />.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="time">The moment every certificate of the chain, and the authority, must be valid.</param>
    /// <param name="extendedKeyUsage">The object identifier of the extended key usage the chain must allow.</param>
    /// <returns><see langword="true" /> when it does. Revocation is not checked and nothing is downloaded.</returns>
    public bool Issued(X509Certificate2 certificate, DateTimeOffset time, string extendedKeyUsage) => IssuerKeyOf(certificate, time, extendedKeyUsage) is not null;

    /// <summary>Gives the key that signed <paramref name="certificate" />, when <see cref="Issued" /> holds for it.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="time">The moment every certificate of the chain, and the authority, must be valid.</param>
    /// <param name="extendedKeyUsage">The object identifier of the extended key usage the chain must allow.</param>
    /// <returns>The issuer's DER <c>SubjectPublicKeyInfo</c>, or <see langword="null" /> when the certificate does not chain to one of the authority's roots.</returns>
    public byte[]? IssuerKeyOf(X509Certificate2 certificate, DateTimeOffset time, string extendedKeyUsage)
    {
        if (!ValidFor.Contains(time))
        {
            return null;
        }

        return KeyAboveInChain(certificate, time, extendedKeyUsage)
            ?? (Certificates.Any(listed => listed.RawData.AsSpan().SequenceEqual(certificate.RawData)) ? KeyOfListedIssuerOf(certificate, time, extendedKeyUsage) : null);
    }

    /// <summary>Tells whether a certificate names an extended key usage. One without any usage names none.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="extendedKeyUsage">The usage's object identifier.</param>
    /// <returns><see langword="true" /> when it does.</returns>
    public static bool Allows(X509Certificate2 certificate, string extendedKeyUsage) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(usages => usages.EnhancedKeyUsages[extendedKeyUsage] is not null);

    private byte[]? KeyAboveInChain(X509Certificate2 certificate, DateTimeOffset time, string extendedKeyUsage)
    {
        using X509Chain chain = new();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.DisableCertificateDownloads = true;
        chain.ChainPolicy.VerificationTime = time.UtcDateTime;
        chain.ChainPolicy.ApplicationPolicy.Add(new Oid(extendedKeyUsage));
        foreach (var authority in Certificates)
        {
            (IsRoot(authority) ? chain.ChainPolicy.CustomTrustStore : chain.ChainPolicy.ExtraStore).Add(authority);
        }

        // A trusted root that is the certificate itself is a chain of one, and its own issuer.
        return chain.Build(certificate) ? chain.ChainElements[Math.Min(1, chain.ChainElements.Count - 1)].Certificate.PublicKey.ExportSubjectPublicKeyInfo() : null;
    }

    // Windows takes a certificate whose authority key identifier is its own subject key identifier for self-signed, and finds
    // no chain to its issuer (measured, ADR-1771). So the last link of a certificate the trusted root itself lists is
    // checked here (RFC 5280 section 6.1.3), and the rest of its chain by the operating system as always.
    private byte[]? KeyOfListedIssuerOf(X509Certificate2 certificate, DateTimeOffset time, string extendedKeyUsage) =>
        Allows(certificate, extendedKeyUsage) && time.UtcDateTime >= certificate.NotBefore.ToUniversalTime() && time.UtcDateTime <= certificate.NotAfter.ToUniversalTime()
            ? Certificates.FirstOrDefault(issuer => HasIssued(issuer, certificate) && KeyAboveInChain(issuer, time, extendedKeyUsage) is not null)?.PublicKey.ExportSubjectPublicKeyInfo()
            : null;

    private static bool HasIssued(X509Certificate2 issuer, X509Certificate2 certificate) =>
        issuer.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData)
        && issuer.Extensions.OfType<X509BasicConstraintsExtension>().Any(constraints => constraints.CertificateAuthority)
        && issuer.Extensions.OfType<X509KeyUsageExtension>().All(usage => usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign))
        && CertificateKeySignature.VerifiesOn(certificate, issuer);

    /// <summary>Tells whether a certificate is a root: one whose subject is its issuer.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    public static bool IsRoot(X509Certificate2 certificate) => certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);
}
