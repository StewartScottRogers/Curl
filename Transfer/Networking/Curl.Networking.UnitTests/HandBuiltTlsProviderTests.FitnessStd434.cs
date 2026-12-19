using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-434 (BL-6691): <c>-v</c> sends the OpenSSL build's handshake to the hand-built client, which must
/// refuse locally what OpenSSL refuses and leave <c>%{ssl_verify_result}</c> where curl leaves it, so tracing
/// never changes what a transfer does. Measured with curl 8.18.0 and OpenSSL 3.5.5: a
/// <c>--tls13-ciphers TLS_AES_128_CCM_8_SHA256</c> sends no ClientHello, only an <c>internal_error</c> alert
/// traced as <c>TLSv1.3 (OUT), TLS alert, internal error (592)</c> after the ALPN offer and before the trust
/// anchors, exit 35 <c>no ciphers available</c>, verify result 1; a server's <c>handshake_failure</c> alert to
/// the ClientHello also leaves verify result 1.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string NoCiphersAvailable = "TLS connect error: error:0A0000B5:SSL routines::no ciphers available";

    [TestMethod]
    [DataRow(TlsVersion.Tls13, DisplayName = "--tlsv1.3")]
    [DataRow(TlsVersion.SystemDefault, DisplayName = "TLS 1.2 to 1.3")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithOnlyCcm8Tls13Suite_SendsOnlyTheInternalErrorAlertWithVerifyResultOne(TlsVersion minimumVersion)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_CCM_8_SHA256", MinimumVersion: minimumVersion);

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        var sentToServer = await ReadUntilClosedAsync(server);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(NoCiphersAvailable, result.ErrorMessage);
        CollectionAssert.AreEqual(InternalErrorAlert, sentToServer);
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
        var message = events.TlsMessages.Single();
        Assert.AreEqual(Protocol.Abstractions.TlsContentType.Alert, message.ContentType);
        Assert.IsTrue(message.Sent);
        Assert.AreEqual(0x0304, message.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 0x02, 0x50 }, message.Bytes.ToArray());
        CollectionAssert.AreEqual(new[] { "TLS 1.3 cipher selection: TLS_AES_128_CCM_8_SHA256", "ALPN: curl offers http/1.1", NoCiphersAvailable }, events.Info);
        CollectionAssert.AreEqual(new[] { "header", "message", "trust" }, events.TlsOrder);
        CollectionAssert.AreEqual(InternalErrorAlert[..5], events.TlsRecordHeaders.Single().Bytes.ToArray());
        Assert.IsTrue(events.TlsRecordHeaders.Single().Sent);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithCcm8AndGcmTls13Suites_OffersOnlyGcm()
    {
        var options = new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_CCM_8_SHA256:TLS_AES_128_GCM_SHA256", MinimumVersion: TlsVersion.Tls13);

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        CollectionAssert.AreEqual(new ushort[] { 0x1301 }, hello.CipherSuites.ToArray());
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerRefusesTheHello_ReportsVerifyResultOne()
    {
        var events = new RecordingTransferEvents();
        var options = Tls12Only(new TlsClientOptions(Ciphers: "ECDHE-ECDSA-AES128-GCM-SHA256"));

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, HandshakeFailureAlert, options, events);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelBuildServerRefusesTheHello_ReportsNoVerifyResult()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(SchannelBuild, HandshakeFailureAlert, events: events);

        Assert.IsNull(result.Connection);
        Assert.AreEqual(0, events.VerifyResults.Count);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildTlsMaxBelowTls12_TracesTheProtocolVersionAlertAsTls13()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(MaximumVersion: TlsVersion.Tls11);

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        await ReadUntilClosedAsync(server);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
        var message = events.TlsMessages.Single();
        Assert.AreEqual(0x0304, message.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 0x02, 0x46 }, message.Bytes.ToArray());
    }
}
