using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-6710 (STD-401, STD-449, STD-451), measured with curl 8.23.0's OpenSSL build against <c>openssl s_server</c>:
/// the OpenSSL build finishes the handshake before it judges the pin or the stapled status (and, before curl 8.24.0,
/// the chain, which it now refuses inside the handshake: STD-471, BL-6880), so
/// <c>-v</c> traces every handshake message and the negotiated group, lists only the certificates the server sent
/// when the chain did not verify, and writes the refusal's text; a <c>--cacert</c> or <c>--crlfile</c> that does not
/// load fails only after the ClientHello is out, writing the trust heading and the failure twice.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string CertificateRevoked = "SSL certificate problem: certificate revoked";

    // curl 8.24.0 refuses a revoked leaf inside the handshake with a certificate_revoked alert, so nothing the
    // handshake negotiated is reported and no Finished goes out (STD-471, BL-6880); curl 8.23.0 finished it first.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_ARevokedLeafInTheOpenSslBuild_RefusesItInsideTheHandshakeWithACertificateRevokedAlert()
    {
        using var pki = new OcspTestPki();
        var crl = TestRevocationList.Write(pki.Ca, nextUpdate: DateTimeOffset.UtcNow.AddDays(1), revokedSerialNumbers: [pki.Leaf.SerialNumberBytes.ToArray()]);
        var crlFile = WriteFile("rev.crl.pem", TestRevocationList.Pem(crl));
        var options = new TlsClientOptions(CaCertificateFile: WriteFile("ca.pem", pki.Ca.ExportCertificatePem()), CertificateRevocationListFile: crlFile, SkipRevocationCheck: true);
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("server", "TLS 1.3, sends only the revoked leaf");

        var (result, plaintextDisposed) = await HandshakeWithTestServerAsync(Provider(options, OpenSslBuild), new Tls13TestServer(pki.LeafCredential), events);

        ActConnectResult(result);
        Diagnostics.Act("info", string.Join(" | ", events.Info));
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(CertificateRevoked, result.ErrorMessage);
        Assert.IsTrue(result.IsErrorMessageEchoed);
        Assert.IsTrue(plaintextDisposed);
        CollectionAssert.AreEqual(new[] { CertificateRevoked }, events.Info.Where(line => line.StartsWith("SSL certificate", StringComparison.Ordinal)).ToArray());
        Assert.IsFalse(events.TlsMessages.Any(message => message is { Sent: true, ContentType: TlsContentType.Handshake } && message.Bytes.Span[0] == 20), "no Finished goes out");
        var alert = events.TlsMessages[^1];
        Assert.AreEqual(TlsContentType.Alert, alert.ContentType);
        Assert.IsTrue(alert.Sent);
        CollectionAssert.AreEqual(new byte[] { 2, 44 }, alert.Bytes.ToArray(), "a fatal certificate_revoked alert");
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(SslProtocols.None, handshake.ProtocolVersion);
        CollectionAssert.AreEqual(new[] { (23L, false) }, events.VerifyResults);
        var trust = events.TlsEvents.OfType<TlsTrustEvent>().Single();
        Assert.AreEqual(crlFile, trust.CertificateRevocationListFile);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_CertStatusWithNoStapleInTheOpenSslBuild_FinishesTheHandshakeThenFailsWithExit91AndWritesTheText()
    {
        using var pki = new OcspTestPki();
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithStaplingServerAsync(pki, null, OpenSslBuild, events);

        ActConnectResult(result);
        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "No OCSP response received" }, events.Info.ToArray());
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(SslProtocols.Tls13, handshake.ProtocolVersion);
        Assert.IsNotNull(handshake.NegotiatedGroupName);
        Assert.AreEqual(2, handshake.PeerCertificateChain.Count);
    }

    [TestMethod]
    [DataRow(false, CurlExitCode.SslCacertBadfile, DisplayName = "--cacert that is not PEM")]
    [DataRow(true, CurlExitCode.SslCrlBadfile, DisplayName = "--crlfile that is not PEM")]
    public async Task AuthenticateAsClientAsync_TrustAnchorsThatDoNotLoadInTheOpenSslBuild_SendTheHelloThenWriteTheTrustAndFailureTwice(bool badListFile, CurlExitCode expectedExitCode)
    {
        var caFile = WriteFile("ca.pem", badListFile ? s_serverCertificate.ExportCertificatePem() : "not a certificate\n");
        var options = new TlsClientOptions(CaCertificateFile: caFile, CertificateRevocationListFile: badListFile ? WriteFile("bad.crl", "not a crl\n") : null);
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        var sentToServer = await ReadUntilClosedAsync(server);

        ActConnectResult(result);
        Diagnostics.Act("order", string.Join(" ", events.TlsOrder));
        Assert.AreEqual(expectedExitCode, result.ExitCode);
        Assert.IsTrue(result.IsErrorMessageEchoed);
        Assert.IsTrue(client.IsDisposed);
        Assert.AreEqual((byte)0x16, sentToServer[0], "the ClientHello went out");
        CollectionAssert.AreEqual(new[] { "ALPN: curl offers http/1.1", result.ErrorMessage, result.ErrorMessage }, events.Info.ToArray());
        CollectionAssert.AreEqual(new[] { "header", "message", "trust", "trust" }, events.TlsOrder.ToArray());
        var trusts = events.TlsEvents.OfType<TlsTrustEvent>().ToArray();
        Assert.IsTrue(trusts.All(trust => trust.TrustAnchorsFailedToLoad == !badListFile && trust.CertificateRevocationListFile is null));
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
        Assert.IsEmpty(events.Handshakes);
    }
}
