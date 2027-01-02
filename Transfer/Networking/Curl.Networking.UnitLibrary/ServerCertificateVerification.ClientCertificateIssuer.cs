using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Sends a lone <c>--cert</c> certificate with its issuer when the trust store the server is verified against lists it (ADR-1735).
/// </summary>
internal sealed partial class ServerCertificateVerification
{
    /// <summary>
    /// The hashed directory curl's OpenSSL build looks in unless <c>--capath</c> names another; <c>--cacert</c> does not
    /// replace it (measured with curl 8.24.0, BL-7118, ADR-1866). <see langword="null" /> for a build that has none, as curl's
    /// Windows build over QUIC. A test seam.
    /// </summary>
    internal string? DefaultCaCertificateDirectory { get; init; } = SslStreamTlsProvider.OpenSslDefaultCaCertificateDirectory;

    /// <summary>
    /// Adds the issuer of a client certificate that stands alone, from the anchors <see cref="ReadTrustAnchors" /> read, then
    /// curl's built-in CA bundle and hashed directory, which .NET's chain engine otherwise reads by itself.
    /// </summary>
    /// <param name="presented">The client certificate, or <see langword="null" /> for none.</param>
    /// <param name="chainPolicy">The chain policy <see cref="ReadTrustAnchors" /> returned.</param>
    /// <param name="anchorsBesideSystemStore">The roots it returned beside the system store.</param>
    /// <param name="securityLevel">The OpenSSL security level the issuer's key must reach.</param>
    /// <returns>The certificate, with its issuer when one is listed; as given in the Windows builds and under <c>-k</c>.</returns>
    internal TlsClientCertificate? WithIssuer(TlsClientCertificate? presented, X509ChainPolicy? chainPolicy, X509Certificate2Collection anchorsBesideSystemStore, int securityLevel) =>
        matchesSchannelBuild || options.Insecure
            ? presented
            : ClientCertificateIssuer.Complete(
                presented,
                issuerName => [.. chainPolicy!.CustomTrustStore, .. anchorsBesideSystemStore, .. BuiltInBundleCertificates(), .. DefaultDirectoryCertificatesNamed(issuerName)],
                securityLevel,
                timeProvider.GetUtcNow());

    /// <summary>
    /// <see cref="WithIssuer" /> over the anchors <see cref="ReadTrustAnchors" /> reads, for a handler's own QUIC handshake
    /// (ADR-1735).
    /// </summary>
    /// <param name="presented">The client certificate.</param>
    /// <param name="securityLevel">The OpenSSL security level the issuer's key must reach.</param>
    /// <returns>The certificate, with its issuer when one is listed; as given when the anchors cannot be read, which the server's check then reports.</returns>
    internal TlsClientCertificate WithIssuerFromItsAnchors(TlsClientCertificate presented, int securityLevel)
    {
        try
        {
            var (chainPolicy, anchorsBesideSystemStore, _) = ReadTrustAnchors();
            return WithIssuer(presented, chainPolicy, anchorsBesideSystemStore, securityLevel)!;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return presented;
        }
    }

    // --cacert, CURL_CA_BUNDLE and SSL_CERT_FILE replace the built-in bundle, and --capath does not.
    private IEnumerable<X509Certificate2> BuiltInBundleCertificates() =>
        HasCaCertificates || ReadsNoCaBundle || FirstExistingBuiltInBundle() is not { } bundle
            ? []
            : OpenSslCaFile.ReadUpToAnUndecodableBlock(ReadTextOrNothing(bundle)).Select(block => block.Certificate);

    private IEnumerable<X509Certificate2> DefaultDirectoryCertificatesNamed(X500DistinguishedName subject) =>
        options.CaCertificateDirectory is null && DefaultCaCertificateDirectory is { } directory
            ? ReadHashedCertificates(directory, OpenSslSubjectNameHash.Of(subject)).Select(block => block.Certificate)
            : [];
}
