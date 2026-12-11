using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-401 (b) and (c): curl 8.18.0's OpenSSL build prints only the ALPN offer and the alert when the server ends the
/// handshake (it required a client certificate and got none), and writes the offer before the traced ClientHello.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithAServerThatAlertsAfterTheClientFinishedInTheOpenSslBuild_ReportsOnlyTheAlpnOfferAndNoCertificateBlock()
    {
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls11, Ciphers: "DEFAULT@SECLEVEL=0");
        Diagnostics.Arrange("build", "OpenSSL");
        Diagnostics.Arrange("server", "TLS 1.1, sends a handshake_failure alert where its Finished belongs");
        var (client, server) = InMemoryDuplexStream.CreatePair();
        using var key = RSA.Create(2048);
        var testServer = new LegacyTlsTestServer(server, TlsProtocolVersion.Tls11, key, SelfSignedCertificate(key)) { AlertsInsteadOfFinishing = true };
        var serverTask = Task.Run(testServer.HandshakeAsync);

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        await serverTask;

        Diagnostics.Act("info", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(SslProtocols.None, handshake.ProtocolVersion);
        Assert.IsTrue(handshake.AlpnOfferReported);
        CollectionAssert.AreEqual(new[] { "ALPN: curl offers http/1.1" }, events.Info.Where(line => line.StartsWith("ALPN", StringComparison.Ordinal)).ToArray());
        CollectionAssert.AreEqual(new[] { "header", "message", "trust" }, events.TlsOrder.Take(3).ToArray());
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_WithAnUntrustedChainInTheOpenSslBuild_ReportsTheAlpnOfferOnceAndBeforeTheClientHello()
    {
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", "OpenSSL");

        (_, _) = await HandshakeAsync(Provider(Tls12Only(new TlsClientOptions()), OpenSslBuild), CertificateHost, events, Http11);

        Diagnostics.Act("info", string.Join(" | ", events.Info));
        Assert.AreEqual(1, events.Info.Count(line => line.StartsWith("ALPN: curl offers", StringComparison.Ordinal)));
        Assert.IsTrue(Assert.ContainsSingle(events.Handshakes).AlpnOfferReported);
        CollectionAssert.AreEqual(new[] { "header", "message", "trust" }, events.TlsOrder.Take(3).ToArray());
    }

    [TestMethod]
    public void PeerEnded_ByTheKindOfFailure_IsTrueForTheServersAlertAClosedConnectionOrAThrowAndFalseForTheClientsOwnAlert()
    {
        var clientAlert = HandBuiltHandshake.Failed(new TlsHandshakeFailure(TlsAlertDescription.BadCertificate, null));
        var serverAlert = HandBuiltHandshake.Failed(new TlsHandshakeFailure(TlsAlertDescription.HandshakeFailure, null) { Origin = TlsHandshakeFailureOrigin.AlertReceived });
        var closed = HandBuiltHandshake.Failed(new TlsHandshakeFailure(TlsAlertDescription.CloseNotify, null) { Origin = TlsHandshakeFailureOrigin.TransportClosed });

        Assert.IsFalse(HandBuiltTlsProvider.PeerEnded(clientAlert, null));
        Assert.IsTrue(HandBuiltTlsProvider.PeerEnded(serverAlert, null));
        Assert.IsTrue(HandBuiltTlsProvider.PeerEnded(closed, null));
        Assert.IsTrue(HandBuiltTlsProvider.PeerEnded(null, new IOException("reset")));
        Assert.IsFalse(HandBuiltTlsProvider.PeerEnded(null, null));
    }

    private static byte[] SelfSignedCertificate(RSA key) =>
        new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30)).RawData;
}
