using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// STD-434 and STD-499 (BL-6911): with <c>-v</c> the OpenSSL build's handshake runs on the hand-built client, whose error
/// text and trace must be what curl 8.24.0 on OpenSSL 3.5.10 prints without tracing and with it. Each case below was
/// measured by answering the ClientHello of curl 8.24.0 (<c>curlimages/curl:8.24.0</c>) with the same bytes.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private static readonly TlsClientOptions DefaultRangeInsecure = new(Insecure: true);

    private const string WrongVersionNumber = "TLS connect error: error:0A00010B:SSL routines::wrong version number";

    private const string UnexpectedEof = "TLS connect error: error:0A000126:SSL routines::unexpected eof while reading";

    private const string UnexpectedMessage = "TLS connect error: error:0A0000F4:SSL routines::unexpected message";

    private const string LengthMismatch = "TLS connect error: error:0A00009F:SSL routines::length mismatch";

    // What a server that is no TLS server, an HTTP one on a TLS port, answers: no TLS record, no alert in the trace.
    [TestMethod]
    [DataRow("HTTP/1.1 400 Bad Request\r\nContent-Length: 0\r\n\r\n", DisplayName = "an HTTP reply")]
    [DataRow("\x16\x04\x03\x00\x02\x00\x00", DisplayName = "a handshake record of major version 4")]
    [DataRow("\x16\x02\x00\x00\x02\x00\x00", DisplayName = "a handshake record of major version 2")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerAnswersWithNoTlsRecord_IsAWrongVersionNumberTracingNoAlert(string answer)
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, System.Text.Encoding.Latin1.GetBytes(answer), DefaultRangeInsecure, events);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(WrongVersionNumber, result.ErrorMessage);
        Assert.IsFalse(events.TlsMessages.Any(message => message.ContentType == Protocol.Abstractions.TlsContentType.Alert));
        Assert.HasCount(1, events.TlsRecordHeaders.Where(header => header.Sent), "Only the ClientHello's record header is traced as sent.");
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
    }

    // curl 8.24.0 traces `TLSv1.3 (OUT), TLS alert, decode error (562)` for a server that closes inside a handshake message,
    // inside a record or inside a record header, and none for one that closes between records.
    [TestMethod]
    [DataRow(new byte[] { 0x16, 3, 3, 0, 4, 2, 0, 0, 0x40 }, DisplayName = "a complete record holding the start of a ServerHello")]
    [DataRow(new byte[] { 0x16, 3, 3, 0, 2, 2, 0 }, DisplayName = "a record holding two bytes of a message header")]
    [DataRow(new byte[] { 0x16, 3, 3, 0, 4, 2, 0 }, DisplayName = "a record cut short")]
    [DataRow(new byte[] { 0x16, 3, 3 }, DisplayName = "a record header cut short")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerClosesInsideAMessage_TracesTheDecodeErrorAlertItSends(byte[] answer)
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, answer, DefaultRangeInsecure, events);

        Assert.AreEqual(UnexpectedEof, result.ErrorMessage);
        var alert = events.TlsMessages.Single(message => message.ContentType == Protocol.Abstractions.TlsContentType.Alert);
        Assert.IsTrue(alert.Sent);
        Assert.AreEqual(0x0304, alert.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 2, 50 }, alert.Bytes.ToArray());
        Assert.AreEqual(UnexpectedEof, events.Info[^1]);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerClosesBetweenRecords_TracesNoAlert()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, null, DefaultRangeInsecure, events);

        Assert.AreEqual(UnexpectedEof, result.ErrorMessage);
        Assert.IsFalse(events.TlsMessages.Any(message => message.Sent && message.ContentType == Protocol.Abstractions.TlsContentType.Alert));
    }

    // A record the client cannot accept in a handshake is answered with unexpected_message, traced as TLS 1.2: an unknown
    // content type, or application data before the handshake is over.
    [TestMethod]
    [DataRow(new byte[] { 99, 3, 3, 0, 2, 0, 0 }, DisplayName = "an unknown content type")]
    [DataRow(new byte[] { 0x17, 3, 3, 0, 2, 0, 0 }, DisplayName = "application data")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsARecordItCannotAccept_TracesTheUnexpectedMessageAlertAsTls12(byte[] answer)
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, answer, DefaultRangeInsecure, events);

        Assert.AreEqual(UnexpectedMessage, result.ErrorMessage);
        var alert = events.TlsMessages.Single(message => message.ContentType == Protocol.Abstractions.TlsContentType.Alert);
        Assert.IsTrue(alert.Sent);
        Assert.AreEqual(0x0303, alert.ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 2, 10 }, alert.Bytes.ToArray());
        Assert.HasCount(1, events.TlsRecordHeaders.Where(header => header.Sent), "The alert's own record header is not traced.");
    }

    // A ServerHello with no body is a decode error OpenSSL words as a length mismatch, after tracing the hello it read.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsAnEmptyServerHello_IsALengthMismatchAfterTheDecodeErrorAlert()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, [0x16, 3, 3, 0, 4, 2, 0, 0, 0], DefaultRangeInsecure, events);

        Assert.AreEqual(LengthMismatch, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Handshake False", "Alert True" },
            events.TlsMessages.Where(message => !(message.Sent && message.ContentType == Protocol.Abstractions.TlsContentType.Handshake))
                .Select(message => $"{message.ContentType} {message.Sent}").ToArray());
        CollectionAssert.AreEqual(new byte[] { 2, 50 }, events.TlsMessages[^1].Bytes.ToArray());
    }

    // The same bytes in the Schannel build are no OpenSSL error and trace nothing.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelBuildServerAnswersWithAnHttpReply_TracesNothingAndIsNoWrongVersionNumber()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(SchannelBuild, "HTTP/1.1 400 Bad Request\r\n\r\n"u8.ToArray(), DefaultRangeInsecure, events);

        StringAssert.StartsWith(result.ErrorMessage, "schannel: ");
        Assert.IsEmpty(events.TlsMessages);
    }

    // The server's own alert 44 is OpenSSL 3.5.10's "ssl/tls alert certificate revoked", with and without -v.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerSendsACertificateRevokedAlert_IsTheSslTlsAlertText()
    {
        var events = new RecordingTransferEvents();

        var (result, _) = await HandshakeWithServerAnsweringAsync(OpenSslBuild, [0x15, 3, 3, 0, 2, 2, 44], DefaultRangeInsecure, events);

        Assert.AreEqual("TLS connect error: error:0A000414:SSL routines::ssl/tls alert certificate revoked", result.ErrorMessage);
        Assert.IsFalse(events.TlsMessages.Any(message => message.Sent && message.ContentType == Protocol.Abstractions.TlsContentType.Alert));
    }

    // curl 8.24.0 sets the cipher lists up before it offers ALPN and sends the hello, and reads the trust anchors after it
    // (STD-499), so the trust event reaches the output without the lines the cipher selection was reported as.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithCipherLists_ReportsTheCipherSelectionBeforeTheAlpnOfferAndNotInTheTrust()
    {
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, Ciphers: "AES128-SHA", Tls13Ciphers: "TLS_AES_128_GCM_SHA256");

        await HandshakeWithServerAnsweringAsync(OpenSslBuild, null, options, events);

        CollectionAssert.AreEqual(
            new[] { "Cipher selection: AES128-SHA", "TLS 1.3 cipher selection: TLS_AES_128_GCM_SHA256", "ALPN: curl offers http/1.1" },
            events.Info.Take(3).ToArray());
        var trust = events.TlsEvents.OfType<TlsTrustEvent>().Single();
        Assert.IsNull(trust.CipherSelection);
        Assert.IsNull(trust.Tls13CipherSelection);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithoutCipherLists_ReportsNoCipherSelection()
    {
        var events = new RecordingTransferEvents();

        await HandshakeWithServerAnsweringAsync(OpenSslBuild, null, DefaultRangeInsecure, events);

        Assert.AreEqual("ALPN: curl offers http/1.1", events.Info[0]);
    }

    // --tls-max 1.1 sends a protocol_version alert in place of the hello, which curl 8.24.0 traces behind its record header
    // and echoes as the failure text after the trust anchors.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildTlsMaxBelowTls12_TracesTheAlertRecordHeaderAndEchoesTheFailure()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var events = new RecordingTransferEvents();

        var result = await Provider(new TlsClientOptions(MaximumVersion: TlsVersion.Tls11), OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, false, Http11, CancellationToken.None);
        await ReadUntilClosedAsync(server);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "header", "message", "trust" }, events.TlsOrder);
        CollectionAssert.AreEqual(HandBuiltTlsProvider.ProtocolVersionAlertRecord.ToArray()[..5], events.TlsRecordHeaders.Single().Bytes.ToArray());
        Assert.AreEqual(result.ErrorMessage, events.Info[^1]);
        Assert.IsTrue(result.IsErrorMessageEchoed);
    }
}
