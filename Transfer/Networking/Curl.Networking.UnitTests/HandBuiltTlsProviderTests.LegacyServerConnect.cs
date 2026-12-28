using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-7310: a TLS 1.2 server without <c>renegotiation_info</c> is refused unless the system's <c>openssl.cnf</c> accepts
/// legacy servers, as curl 8.24.0 does on OpenSSL 3.5.10.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_ALegacyServerWithoutTheOpenSslCnfOption_IsStillRefused()
    {
        var result = await ConnectToLegacyServerAsync(new TlsClientOptions(Insecure: true));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error: error:0A000152:SSL routines::unsafe legacy renegotiation disabled", result.ErrorMessage);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_ALegacyServerWithUnsafeLegacyServerConnectInOpenSslCnf_Connects()
    {
        var result = await ConnectToLegacyServerAsync(new TlsClientOptions(Insecure: true) { SystemPolicy = SystemPolicyOf("Options = UnsafeLegacyServerConnect") });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
    }

    private async Task<ConnectResult> ConnectToLegacyServerAsync(TlsClientOptions options)
    {
        using ResumptionFixture fixture = new();
        InMemoryTls12TestServer server = new(fixture.Pki.LeafCredential) { SendsRenegotiationInfo = false };
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => server.HandshakeAsync(serverStream));

        var result = await Provider(Tls12Only(options), OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);
        // A refused client hangs up, which the server meets as a short or missing record.
        await serverTask.ContinueWith(_ => { }, TaskScheduler.Default);
        return result;
    }
}
