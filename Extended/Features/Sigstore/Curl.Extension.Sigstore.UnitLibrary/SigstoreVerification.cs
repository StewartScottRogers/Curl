using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies an artifact against a Sigstore bundle's message signature in the order <c>cosign verify-blob</c> does
/// (Sigstore client specification, "Verification"): the message digest, an authenticated signing time, the Fulcio
/// certificate's chain to a trusted root at that time with the code-signing extended key usage, the transparency log
/// entries with their inclusion proofs and checkpoints (ADR-1758), the ECDSA P-256 SHA-256 signature over the artifact by
/// the certificate's key, and the identity and issuer the certificate names.
/// </summary>
internal static class SigstoreVerification
{
    private const string CodeSigningOid = "1.3.6.1.5.5.7.3.3";
    private const string DoesNotChain = "the bundle's certificate does not chain to a trusted Fulcio root for code signing when it was signed";

    /// <summary>Verifies <paramref name="artifact" />.</summary>
    /// <param name="artifact">The downloaded bytes.</param>
    /// <param name="bundle">The bundle.</param>
    /// <param name="trustedRoot">The trusted Fulcio authorities, transparency logs and timestamp authorities.</param>
    /// <param name="identity">The identity the certificate must name.</param>
    /// <param name="issuer">The OIDC issuer the certificate must name, or <see langword="null" /> for any.</param>
    /// <returns>Why the artifact fails, or <see langword="null" /> when it verifies.</returns>
    public static string? FailureOf(ReadOnlySpan<byte> artifact, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot, string identity, string? issuer)
    {
        if (!bundle.DigestMatches(artifact))
        {
            return "the download's SHA-256 is not the bundle's message digest";
        }

        var signingTimes = AuthenticatedTimesOf(bundle, trustedRoot);
        if (signingTimes.Count == 0)
        {
            return "the bundle does not prove when it was signed: no trusted log's signed entry timestamp or trusted authority's RFC 3161 timestamp covers its signature";
        }

        using var certificate = LoadCertificate(bundle.Certificate);
        return certificate is null
            ? DoesNotChain
            : CertifiedSignatureFailureOf(certificate, artifact, bundle, trustedRoot, signingTimes) ?? IdentityFailureOf(certificate, identity, issuer);
    }

    private static string? CertifiedSignatureFailureOf(X509Certificate2 certificate, ReadOnlySpan<byte> artifact, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot, List<DateTimeOffset> signingTimes) =>
        ChainFailureOf(certificate, trustedRoot, signingTimes)
        ?? TransparencyLogEntryVerification.FailureOf(bundle, trustedRoot.TransparencyLogs, signingTimes)
        ?? SignatureFailureOf(certificate, artifact, bundle.Signature);

    private static List<DateTimeOffset> AuthenticatedTimesOf(SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot) =>
    [
        .. bundle.LogEntries.Select(entry => SignedEntryTimestamp.AuthenticatedTimeOf(entry, bundle, trustedRoot.TransparencyLogs))
            .Concat(bundle.TimestampResponses.Select(response => TimestampToken.AuthenticatedTimeOf(response, bundle.Signature, trustedRoot.TimestampAuthorities)))
            .OfType<DateTimeOffset>(),
    ];

    private static string? ChainFailureOf(X509Certificate2 certificate, SigstoreTrustedRoot trustedRoot, List<DateTimeOffset> signingTimes) =>
        signingTimes.All(time => trustedRoot.CertificateAuthorities.Any(authority => authority.Issued(certificate, time, CodeSigningOid))) ? null : DoesNotChain;

    private static string? IdentityFailureOf(X509Certificate2 certificate, string identity, string? issuer)
    {
        if (!SigningCertificateIdentity.NamesOf(certificate).Contains(identity, StringComparer.Ordinal))
        {
            return $"the bundle's certificate does not name the identity {identity}";
        }

        return issuer is null || SigningCertificateIdentity.IssuerOf(certificate) == issuer
            ? null
            : $"the bundle's certificate does not name the issuer {issuer}";
    }

    private static X509Certificate2? LoadCertificate(byte[] der)
    {
        try
        {
            return X509CertificateLoader.LoadCertificate(der);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static string? SignatureFailureOf(X509Certificate2 certificate, ReadOnlySpan<byte> artifact, byte[] signature)
    {
        using var key = certificate.GetECDsaPublicKey();
        return key is not null && key.VerifyData(artifact, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)
            ? null
            : "the bundle's signature does not verify with its certificate's key";
    }
}
