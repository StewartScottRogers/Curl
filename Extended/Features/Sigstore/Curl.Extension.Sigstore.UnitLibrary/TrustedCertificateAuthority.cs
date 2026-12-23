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

    /// <summary>Tells whether a certificate is a root: one whose subject is its issuer.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns><see langword="true" /> when it is.</returns>
    public static bool IsRoot(X509Certificate2 certificate) => certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData);
}
