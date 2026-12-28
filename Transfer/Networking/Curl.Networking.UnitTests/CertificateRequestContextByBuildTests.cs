using System.Net;
using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A TLS 1.3 CertificateRequest that carries a context during the handshake: curl 8.24.0's OpenSSL build answers it and echoes the
/// context, and its Schannel build ends the handshake with exit 35 (BL-7415, ADR-1990).
/// </summary>
[TestClass]
public sealed class CertificateRequestContextByBuildTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuild_EchoesTheContext()
    {
        using var pki = new OcspTestPki();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, RequestingServer(pki)).HandshakeAsync());

        var result = await ConnectAsync(client, matchesSchannelBuild: false);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelBuild_RefusesTheRequest()
    {
        using var pki = new OcspTestPki();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, RequestingServer(pki)).HandshakeAsync());

        var result = await ConnectAsync(client, matchesSchannelBuild: true);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        await client.DisposeAsync();
        await Task.WhenAny(serverTask);
    }

    private static Tls13TestServer RequestingServer(OcspTestPki pki) =>
        new(pki.LeafCredential) { RequestClientCertificate = true, CertificateRequestContext = [1, 2] };

    private static async Task<ConnectResult> ConnectAsync(Stream client, bool matchesSchannelBuild) =>
        await new HandBuiltTlsProvider(
                new TlsClientOptions(Insecure: true),
                matchesSchannelBuild,
                TimeProvider.System,
                new FakeClientCertificateStore(),
                SystemTlsRandomSource.Instance)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), "localhost", CancellationToken.None);
}
