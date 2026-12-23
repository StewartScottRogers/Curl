using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore;

/// <summary>
/// Verifies an artifact against a Sigstore bundle in the order <c>cosign verify-blob</c> does (Sigstore client
/// specification, "Verification"): the artifact's digest in the message signature or in-toto statement, an authenticated signing time, the Fulcio
/// certificate's chain to a trusted root at that time with the code-signing extended key usage, its signed certificate
/// timestamp (<see cref="CertificateLogging" />), the transparency log entries with their inclusion proofs and checkpoints (ADR-1758), the ECDSA signature over the artifact or
/// DSSE envelope by the certificate's key, and the identity and issuer the certificate names. A bundle signed with a managed key
/// is verified against the key the user names instead (ADR-1772).
/// </summary>
internal static class SigstoreVerification
{
    private const string UnprovenTime = "the bundle does not prove when it was signed: no trusted log's signed entry timestamp or trusted authority's RFC 3161 timestamp covers its signature";
    private const string CodeSigningOid = "1.3.6.1.5.5.7.3.3";
    private const string DoesNotChain = "the bundle's certificate does not chain to a trusted Fulcio root for code signing when it was signed";

    /// <summary>
    /// Verifies <paramref name="artifact" /> against a bundle signed with a managed key: the digest, the signature by
    /// <paramref name="key" />, an authenticated signing time, and the transparency log entries, which must name that key.
    /// </summary>
    /// <param name="artifact">The downloaded bytes.</param>
    /// <param name="bundle">The bundle. Its key hint is not judged: nothing authenticates it.</param>
    /// <param name="trustedRoot">The trusted transparency logs and timestamp authorities.</param>
    /// <param name="key">The key the user trusts.</param>
    /// <returns>Why the artifact fails, or <see langword="null" /> when it verifies.</returns>
    public static string? FailureWithKeyOf(ReadOnlySpan<byte> artifact, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot, ManagedKey key)
    {
        if (bundle.Certificates.Count > 0)
        {
            return "the bundle is signed with a certificate's key, not with the key of --sigstore-key";
        }

        if (ContentFailureOf(bundle, artifact, trustedRoot) is { } failure)
        {
            return failure;
        }

        if (!key.Verifies(bundle.Content.SignedBytesFor(artifact), bundle.Signature))
        {
            return "the bundle's signature does not verify with the key of --sigstore-key";
        }

        var signingTimes = AuthenticatedTimesOf(bundle, key.PublicKey, trustedRoot);
        return signingTimes.Count == 0 ? UnprovenTime : TransparencyLogEntryVerification.FailureOf(bundle, key.PublicKey, trustedRoot.TransparencyLogs, signingTimes);
    }

    /// <summary>Verifies <paramref name="artifact" /> against a bundle signed with a Fulcio certificate's key.</summary>
    /// <param name="artifact">The downloaded bytes.</param>
    /// <param name="bundle">The bundle.</param>
    /// <param name="trustedRoot">The trusted Fulcio authorities, transparency logs and timestamp authorities.</param>
    /// <param name="identity">The identity the certificate must name.</param>
    /// <param name="issuer">The OIDC issuer the certificate must name, or <see langword="null" /> for any.</param>
    /// <returns>Why the artifact fails, or <see langword="null" /> when it verifies.</returns>
    public static string? FailureOf(ReadOnlySpan<byte> artifact, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot, string identity, string? issuer)
    {
        if ((CertificatesFailureOf(bundle) ?? ContentFailureOf(bundle, artifact, trustedRoot)) is { } failure)
        {
            return failure;
        }

        var signingTimes = AuthenticatedTimesOf(bundle, bundle.Certificate, trustedRoot);
        if (signingTimes.Count == 0)
        {
            return UnprovenTime;
        }

        using var certificate = LoadCertificate(bundle.Certificate);
        return certificate is null
            ? DoesNotChain
            : CertifiedSignatureFailureOf(certificate, artifact, bundle, trustedRoot, signingTimes) ?? IdentityFailureOf(certificate, identity, issuer);
    }

    private static string? CertifiedSignatureFailureOf(X509Certificate2 certificate, ReadOnlySpan<byte> artifact, SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot, List<DateTimeOffset> signingTimes) =>
        IssuanceFailureOf(certificate, trustedRoot, signingTimes)
        ?? TransparencyLogEntryVerification.FailureOf(bundle, bundle.Certificate, trustedRoot.TransparencyLogs, signingTimes)
        ?? SignatureFailureOf(certificate, bundle.Content.SignedBytesFor(artifact), bundle.Signature);

    private static string? CertificatesFailureOf(SigstoreBundle bundle)
    {
        if (bundle.Certificates.Count == 0)
        {
            return "the bundle is signed with a managed key, and --sigstore-key does not name it";
        }

        return bundle.Certificates.Any(IsRoot) ? "the bundle contains a root certificate, which the Sigstore bundle format forbids" : null;
    }

    private static string? ContentFailureOf(SigstoreBundle bundle, ReadOnlySpan<byte> artifact, SigstoreTrustedRoot trustedRoot) =>
        bundle.Content.MismatchWith(artifact) ?? TimestampFailureOf(bundle, trustedRoot);

    // Sigstore client specification 4.2.1: a verifier that uses timestamps aborts when one does not verify, whatever else dates
    // the signature. A trusted root without an authority, such as the built-in one, does not use them (ADR-1771).
    private static string? TimestampFailureOf(SigstoreBundle bundle, SigstoreTrustedRoot trustedRoot) =>
        trustedRoot.TimestampAuthorities.Count > 0 && bundle.TimestampResponses.Any(response => TimestampToken.AuthenticatedTimeOf(response, bundle.Signature, trustedRoot.TimestampAuthorities) is null)
            ? "the bundle's RFC 3161 timestamp is not one a trusted authority made over its signature"
            : null;

    // A certificate that cannot be read is no root; the signing one then fails on its chain, and the others are never used.
    private static bool IsRoot(byte[] der)
    {
        using var certificate = LoadCertificate(der);
        return certificate is not null && TrustedCertificateAuthority.IsRoot(certificate);
    }

    private static List<DateTimeOffset> AuthenticatedTimesOf(SigstoreBundle bundle, byte[] verifier, SigstoreTrustedRoot trustedRoot) =>
    [
        .. bundle.LogEntries.Select(entry => SignedEntryTimestamp.AuthenticatedTimeOf(entry, bundle, verifier, trustedRoot.TransparencyLogs))
            .Concat(bundle.TimestampResponses.Select(response => TimestampToken.AuthenticatedTimeOf(response, bundle.Signature, trustedRoot.TimestampAuthorities)))
            .OfType<DateTimeOffset>(),
    ];

    // One key signed the certificate, whichever chain a signing time gives, so the first is the one its log entry names.
    private static string? IssuanceFailureOf(X509Certificate2 certificate, SigstoreTrustedRoot trustedRoot, List<DateTimeOffset> signingTimes)
    {
        var issuerKeys = signingTimes.ConvertAll(time => trustedRoot.CertificateAuthorities.Select(authority => authority.IssuerKeyOf(certificate, time, CodeSigningOid)).FirstOrDefault(key => key is not null));
        return issuerKeys.Contains(null) ? DoesNotChain : CertificateLogging.FailureOf(certificate, issuerKeys[0]!, trustedRoot.CertificateLogs);
    }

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

    private static string? SignatureFailureOf(X509Certificate2 certificate, ReadOnlySpan<byte> signedBytes, byte[] signature)
    {
        using var key = certificate.GetECDsaPublicKey();
        return key is not null && EcdsaSignature.Verifies(key, signedBytes, signature)
            ? null
            : "the bundle's signature does not verify with its certificate's key";
    }
}
