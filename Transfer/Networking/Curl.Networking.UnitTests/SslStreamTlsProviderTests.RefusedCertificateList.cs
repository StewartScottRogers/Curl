using System.Security.Authentication;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins STD-529 (ADR-1713): a pin refused after the handshake fails with the server's certificates
/// in the OpenSSL build and none in the Schannel build.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    [DataRow(SchannelBuild, 0)]
    [DataRow(OpenSslBuild, 1)]
    public async Task AuthenticateAsClientAsync_WithARefusedPin_ListsTheCertificatesInTheOpenSslBuildAlone(bool matchesSchannelBuild, int listed)
    {
        var (result, _) = await HandshakeAsync(
            new TlsClientOptions(Insecure: true, PinnedPublicKey: WrongPin), CertificateHost, SslProtocols.Tls12, matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode);
        Assert.AreEqual(listed, result.PeerCertificates.Count);
    }
}
