using Curl.Cryptography;

namespace Curl.Extension.MlDsaCertificates;

/// <summary>
/// Walks the certification path from the server's certificate, choosing each issuer by its name among the certificates
/// sent, in any order and beside ones that are on no path (RFC 8446 section 4.4.2), and among the trusted roots, and
/// verifies every ML-DSA signature on the way. One path that holds is enough. Each instance walks one chain once.
/// </summary>
/// <param name="chain">The certificates the server sent, its own first.</param>
/// <param name="trustedCertificatesNamed">Gives the DER certificates the transfer trusts with a DER subject name.</param>
/// <param name="now">The time an issuer must be valid at.</param>
internal sealed class MlDsaPathCheck(CertificateFields[] chain, Func<ReadOnlyMemory<byte>, IReadOnlyList<ReadOnlyMemory<byte>>> trustedCertificatesNamed, DateTimeOffset now)
{
    // A certificate walked once is not walked again: that ends a loop of certificates, and bounds the work.
    private readonly HashSet<int> walked = [];

    /// <summary>Checks the path from the server's certificate.</summary>
    /// <returns><see langword="null" /> when a path holds, otherwise why the first one tried does not.</returns>
    internal string? Refusal() => RefusalFrom(0);

    private string? RefusalFrom(int index)
    {
        walked.Add(index);
        CertificateFields certificate = chain[index];
        if (MlDsaAlgorithmIdentifiers.ParameterSetOf(certificate.SignatureAlgorithm.Oid) is not { } parameterSet)
        {
            // curl verified this link; the ML-DSA signatures above it are still checked.
            return UnlessOneHolds(SentIssuersOf(index).Select(RefusalFrom), null);
        }

        if (certificate.SignatureAlgorithm.HasParameters || certificate.SignatureAlgorithm != certificate.ToBeSignedSignatureAlgorithm)
        {
            return $"--mldsa-verify: certificate {index}'s ML-DSA signature algorithm has parameters or differs from its tbsCertificate's (RFC 9881 section 2, RFC 5280 section 4.1.1.2)";
        }

        IEnumerable<string?> throughSent = SentIssuersOf(index).Select(issuer => RefusalOfSignature(index, chain[issuer], parameterSet) ?? RefusalFrom(issuer));
        IEnumerable<string?> underAnchors = new[] { certificate }.SelectMany(AnchorsOf).Select(anchor => RefusalOfSignature(index, anchor, parameterSet));
        return UnlessOneHolds(
            throughSent.Concat(underAnchors),
            $"--mldsa-verify: the issuer of certificate {index} is neither in the server's chain nor a root the transfer trusts, so its ML-DSA signature cannot be verified");
    }

    private static string? UnlessOneHolds(IEnumerable<string?> refusals, string? whenThereIsNone)
    {
        string? first = null;
        foreach (string? refusal in refusals)
        {
            if (refusal is null)
            {
                return null;
            }

            first ??= refusal;
        }

        return first ?? whenThereIsNone;
    }

    private IEnumerable<int> SentIssuersOf(int index) =>
        Enumerable.Range(0, chain.Length).Where(other => !walked.Contains(other) && chain[other].Subject.Span.SequenceEqual(chain[index].Issuer.Span));

    // A self-issued certificate ends the path as its own issuer; otherwise a trusted root the server left out may (ADR-1782).
    private IEnumerable<CertificateFields> AnchorsOf(CertificateFields certificate) =>
        certificate.IsSelfIssued
            ? [certificate]
            : trustedCertificatesNamed(certificate.Issuer).Select(CertificateFields.Read).OfType<CertificateFields>()
                .Where(trusted => trusted.IsSelfIssued && trusted.Subject.Span.SequenceEqual(certificate.Issuer.Span));

    private static bool Verifies(CertificateFields certificate, CertificateFields issuer, MlDsaParameterSet parameterSet) =>
        certificate.Signature.Length == MlDsa.GetSignatureSize(parameterSet)
        && MlDsa.VerifyData(parameterSet, issuer.PublicKey.Span, certificate.ToBeSigned.Span, [], certificate.Signature.Span);

    private string? RefusalOfSignature(int index, CertificateFields issuer, MlDsaParameterSet parameterSet)
    {
        CertificateFields certificate = chain[index];
        string name = MlDsaAlgorithmIdentifiers.NameOf(parameterSet);
        if (MlDsaAlgorithmIdentifiers.ParameterSetOf(issuer.KeyAlgorithm) != parameterSet || issuer.PublicKey.Length != MlDsa.GetPublicKeySize(parameterSet))
        {
            return $"--mldsa-verify: the issuer of certificate {index} has no {name} public key (RFC 9881 section 4)";
        }

        if (!Verifies(certificate, issuer, parameterSet))
        {
            return $"--mldsa-verify: the {name} signature of certificate {index} does not verify (FIPS 204 algorithm 3)";
        }

        return ReferenceEquals(issuer, certificate) || issuer.IsValidAt(now)
            ? null
            : $"--mldsa-verify: the issuer of certificate {index} is outside its validity period (RFC 5280 section 6.1.3)";
    }
}
