using System.Security.Cryptography.X509Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The Windows stores as curl's LibreSSL build reads them for a QUIC connect (ADR-2022). It copies their certificates into a store
/// of its own and leaves out each whose key usage does not include signing certificates; Windows trusts such a root too, so a chain
/// that ends at one is refused here.
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    private static readonly (CurlExitCode ExitCode, string Message) RootCurlDoesNotImportRefusal = (CurlExitCode.PeerFailedVerification, UnableToGetLocalIssuerRefusal);

    // OpenSSL refuses the root before it reads a revocation list, as it has no such certificate to verify from.
    private (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) StoreRootOrRevocationListVerdict(
        PeerVerification observed,
        X509Chain? chain,
        X509Certificate2Collection anchorsBesideSystemStore,
        CertificateRevocationListFile? revocationLists) =>
        EndsAtARootCurlDoesNotImport(chain, anchorsBesideSystemStore)
            ? (observed with { VerifyResult = OpenSslVerifyResult.Unspecified }, RootCurlDoesNotImportRefusal)
            : RevocationListVerdict(observed, chain, anchorsBesideSystemStore, revocationLists);

    private bool EndsAtARootCurlDoesNotImport(X509Chain? chain, X509Certificate2Collection anchorsBesideSystemStore) =>
        IsOverQuic
        && (matchesSchannelBuild || TrustsOwnRootsBesideTheWindowsStores)
        && !IsImportedFromTheWindowsStores(chain!.ChainElements[^1].Certificate)
        && !ChainLeadsToAnyOf(chain, anchorsBesideSystemStore);

    private static bool IsImportedFromTheWindowsStores(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509KeyUsageExtension>().All(usage => usage.KeyUsages.HasFlag(X509KeyUsageFlags.KeyCertSign));
}
