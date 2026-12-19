using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using TlsContentType = Curl.Protocol.Abstractions.TlsContentType;

namespace Curl.Networking;

/// <summary>
/// STD-471 (BL-6880), measured with curl 8.24.0's OpenSSL build (OpenSSL 3.5.10 and 4.1.1) against
/// <c>openssl s_server -verify 1 -cert_chain int.pem</c> with <c>--cacert other-ca.pem --cert cli.pem --key cli.key</c>:
/// curl verifies the server's chain when its Certificate message arrives and refuses it there with a fatal
/// <c>unknown_ca</c> alert, so the server never receives the client certificate; <c>-v</c> traces
/// <c>(IN) Certificate (11)</c> then <c>(OUT), TLS alert, unknown CA (560)</c> and nothing the handshake negotiated,
/// and the run ends <c>curl: (60) SSL certificate problem: unable to get local issuer certificate</c>, verify result 20.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string UnableToGetLocalIssuer = "SSL certificate problem: unable to get local issuer certificate";

    [TestMethod]
    public async Task AuthenticateAsClientAsync_UnverifiedServerAskingForTheCertCertificateInTheOpenSslBuild_RefusesItWithUnknownCaBeforeSendingTheCertificate()
    {
        using var pki = new OcspTestPki();
        using var otherRoot = CreateUnrelatedRoot();
        var options = new TlsClientOptions(
            CaCertificateFile: WriteFile("other-ca.pem", otherRoot.ExportCertificatePem()),
            ClientCertificate: WriteFile("cli.p12", s_clientCertificate.Export(X509ContentType.Pkcs12)),
            CertificateType: "P12");
        var testServer = new Tls13TestServer(pki.LeafCredential) { RequestClientCertificate = true };
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        Diagnostics.Arrange("build", "OpenSSL");
        Diagnostics.Arrange("server", "TLS 1.3, asks for a client certificate, chain under a root --cacert does not name");
        ArrangeCertificate("client certificate", s_clientCertificate);
        var serverTask = Task.Run(() => new Tls13RecordTestServer(server, testServer).HandshakeAsync());

        ConnectResult result;
        using (Diagnostics.Phase("TLS handshake"))
        {
            result = await Provider(options, OpenSslBuild)
                .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        }

        var serverFailure = await ServerFailureAsync(serverTask);
        await server.DisposeAsync();
        ActConnectResult(result);
        Diagnostics.Act("server failure", serverFailure?.Message ?? "(none)");
        Diagnostics.Act("trace", string.Join(" | ", HandBuiltHandshakeMessageTraceSentAlertTests.InReportedOrder(events).Select(message => $"{(message.Sent ? "OUT" : "IN")} {message.ContentType} {message.Bytes.Length}")));
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(UnableToGetLocalIssuer, result.ErrorMessage);
        Assert.IsTrue(result.IsErrorMessageEchoed);
        Assert.IsEmpty(testServer.ClientCertificates, "the server never receives the client certificate");
        Assert.IsNotNull(serverFailure, "the server receives the client's alert");
        Assert.AreEqual(TlsAlertDescription.UnknownCa, serverFailure.Alert);
        Assert.IsFalse(serverFailure.IsFromServer);
        AssertAlertFollowsTheServerCertificate(HandBuiltHandshakeMessageTraceSentAlertTests.InReportedOrder(events), alert: 48);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.AreEqual(SslProtocols.None, handshake.ProtocolVersion, "nothing negotiated, so no connection or certificate line");
        CollectionAssert.AreEqual(new[] { (20L, false) }, events.VerifyResults);
        CollectionAssert.AreEqual(new[] { UnableToGetLocalIssuer }, events.Info.Where(line => line.StartsWith("SSL", StringComparison.Ordinal)).ToArray());
    }

    // The alert is the last line, traced at TLS 1.3, and between it and the server's Certificate the client sent nothing,
    // not even the header of the alert's record.
    private void AssertAlertFollowsTheServerCertificate(List<TlsMessageEvent> messages, byte alert)
    {
        var sentAlert = messages[^1];
        Assert.AreEqual(TlsContentType.Alert, sentAlert.ContentType);
        Assert.IsTrue(sentAlert.Sent);
        Assert.AreEqual(0x0304, sentAlert.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 2, alert }, sentAlert.Bytes.ToArray());
        var certificateAt = messages.FindLastIndex(message => message is { Sent: false, ContentType: TlsContentType.Handshake } && message.Bytes.Span[0] == 11);
        Diagnostics.Act("server Certificate at", certificateAt);
        Assert.IsGreaterThanOrEqualTo(0, certificateAt);
        Assert.IsFalse(messages.Skip(certificateAt + 1).SkipLast(1).Any(message => message.Sent), "nothing is sent between the Certificate and the alert, not even the alert's record header");
        Assert.IsFalse(messages.Any(message => message is { Sent: true, ContentType: TlsContentType.Handshake } && message.Bytes.Span[0] is 11 or 15 or 20), "no Certificate, CertificateVerify or Finished goes out");
    }

    private static async Task<TlsAlertException?> ServerFailureAsync(Task serverTask)
    {
        try
        {
            await serverTask;
            return null;
        }
        catch (TlsAlertException alert)
        {
            return alert;
        }
    }
}
