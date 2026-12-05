using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-6419: on Windows, <c>--ssl-auto-client-cert</c> without <c>--cacert</c> against a server that
/// requests a client certificate and whose certificate no store trusts is exit 60 with
/// <c>SEC_E_UNTRUSTED_ROOT</c>, as curl 8.23.0 reports it (measured against
/// <c>openssl s_server -tls1_2 -Verify 1</c> and a TLS 1.3 server that requires a client certificate),
/// not exit 35 <c>SEC_E_ILLEGAL_MESSAGE</c>.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task AuthenticateAsClientAsync_SchannelAutoClientCertificateWithoutCacertAgainstAnUntrustedServer_IsExit60UntrustedRoot()
    {
        var handshake = await HandshakeWithClientCertificateRequestAsync(
            new TlsClientOptions(AutoClientCertificate: true), SchannelBuild, StoreHoldingTheClientCertificate());

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, handshake.Result.ExitCode, handshake.Result.ErrorMessage);
        Assert.AreEqual(UntrustedRootLine, handshake.Result.ErrorMessage);
    }
}
