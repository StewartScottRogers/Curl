using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;

namespace Curl.Extension.MlDsaCertificates;

/// <summary>
/// The <c>--mldsa-verify</c> check (ADR-1126) on a chain curl accepted: the server's certificate must be signed with
/// ML-DSA, and every certificate on its path signed with ML-DSA must have an issuer, valid now, whose key is an ML-DSA
/// key of the same parameter set (RFC 9881 section 4) under which the signature verifies over the DER
/// <c>tbsCertificate</c> with an empty context (RFC 9881 section 3, FIPS 204 algorithm 3). The issuer is found by name
/// among the certificates sent, in any order (RFC 8446 section 4.4.2); a self-issued certificate is its own, and a root
/// the transfer trusts may be left out (ADR-1782). Links signed with any other algorithm are left to curl's own
/// verification, and certificates on no path are not judged.
/// </summary>
/// <param name="trustedCertificatesNamed">Gives the DER certificates the transfer trusts with a DER subject name.</param>
/// <param name="timeProvider">Gives the time an issuer must be valid at.</param>
internal sealed class MlDsaCertificateCheckHook(Func<ReadOnlyMemory<byte>, IReadOnlyList<ReadOnlyMemory<byte>>> trustedCertificatesNamed, TimeProvider timeProvider) : ICertificateCheckHook
{
    /// <inheritdoc />
    public ExtensionOption Option => MlDsaCertificatesExtension.Option;

    /// <inheritdoc />
    public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
        ValueTask.FromResult(RefusalOf(peerCertificates, trustedCertificatesNamed, timeProvider.GetUtcNow()));

    /// <summary>Checks a chain, the server's own certificate first.</summary>
    /// <param name="peerCertificates">The DER encoding of every certificate the server sent.</param>
    /// <param name="trustedCertificatesNamed">Gives the DER certificates the transfer trusts with a DER subject name.</param>
    /// <param name="now">The time an issuer must be valid at.</param>
    /// <returns><see langword="null" /> when the chain passes, otherwise why it does not.</returns>
    internal static string? RefusalOf(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, Func<ReadOnlyMemory<byte>, IReadOnlyList<ReadOnlyMemory<byte>>> trustedCertificatesNamed, DateTimeOffset now)
    {
        CertificateFields[] chain = new CertificateFields[peerCertificates.Count];
        for (int index = 0; index < chain.Length; index++)
        {
            if (CertificateFields.Read(peerCertificates[index]) is not { } certificate)
            {
                return $"--mldsa-verify: certificate {index} of the server's chain is not a DER X.509 certificate";
            }

            chain[index] = certificate;
        }

        if (chain.Length == 0 || MlDsaAlgorithmIdentifiers.ParameterSetOf(chain[0].SignatureAlgorithm.Oid) is null)
        {
            return "--mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)";
        }

        return new MlDsaPathCheck(chain, trustedCertificatesNamed, now).Refusal();
    }
}
