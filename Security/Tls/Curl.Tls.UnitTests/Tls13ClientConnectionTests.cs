using Curl.Testing;
using static Curl.Tls.Tls13PipeDriver;

namespace Curl.Tls;

/// <summary>
/// Runs <see cref="Tls13ClientConnection" />'s handshake over a pipe to the in-memory
/// server: middlebox compatibility mode, the first ClientHello's record version, and every
/// way a handshake over records fails - an alert sent, an alert received, a transport that
/// closes, and each record the client refuses.
/// </summary>
[TestClass]
public sealed class Tls13ClientConnectionTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task CompatibilityModeSendsOneChangeCipherSpecAndIgnoresTheServers()
    {
        Diagnostics.Arrange("settings", "SendLegacySessionId = true");
        Diagnostics.Arrange("server", "sends a ChangeCipherSpec");
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectTimedAsync(
            settings: DefaultSettings with { SendLegacySessionId = true }, serverSendsChangeCipherSpec: true);
        await using Tls13ClientStream stream = client;

        WriteServer(server);
        Diagnostics.Assert("ChangeCipherSpecs received", 1, server.ChangeCipherSpecsReceived);
        Diagnostics.Assert("ClientHello record versions", "0x0301", Versions(server));
        Assert.AreEqual(1, server.ChangeCipherSpecsReceived);
        CollectionAssert.AreEqual(new ushort[] { 0x0301 }, server.ClientHelloRecordVersions);
    }

    [TestMethod]
    public async Task WithoutCompatibilityModeNoChangeCipherSpecIsSent()
    {
        Diagnostics.Arrange("settings", "SendLegacySessionId = false");
        Diagnostics.Arrange("server", "sends a ChangeCipherSpec");
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectTimedAsync(serverSendsChangeCipherSpec: true);
        await using Tls13ClientStream stream = client;

        WriteServer(server);
        Diagnostics.Assert("ChangeCipherSpecs received", 0, server.ChangeCipherSpecsReceived);
        Assert.AreEqual(0, server.ChangeCipherSpecsReceived);
    }

    [TestMethod]
    public async Task HelloRetryRequestInCompatibilityModeSendsTheChangeCipherSpecBeforeTheSecondHello()
    {
        Tls13TestServer testServer = new(TestServerCredential.Ed25519()) { Group = TlsNamedGroup.Secp256r1 };
        Tls13ClientSettings settings = DefaultSettings with
        {
            SendLegacySessionId = true,
            SupportedGroups = [TlsNamedGroup.X25519, TlsNamedGroup.Secp256r1],
        };
        Diagnostics.Arrange("client groups", "x25519, secp256r1; SendLegacySessionId = true");
        Diagnostics.Arrange("server group", "secp256r1 (forces a HelloRetryRequest)");

        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectTimedAsync(testServer, settings);
        await using Tls13ClientStream stream = client;

        WriteServer(server);
        Diagnostics.Act("negotiated group", stream.Handshake.NegotiatedGroup);
        Diagnostics.Assert("ChangeCipherSpecs received", 1, server.ChangeCipherSpecsReceived);
        Diagnostics.Assert("ClientHello record versions", "0x0301, 0x0303", Versions(server));
        Diagnostics.Assert("negotiated group", TlsNamedGroup.Secp256r1, stream.Handshake.NegotiatedGroup);
        Assert.AreEqual(1, server.ChangeCipherSpecsReceived);
        CollectionAssert.AreEqual(new ushort[] { 0x0301, 0x0303 }, server.ClientHelloRecordVersions);
        Assert.AreEqual<ushort?>(TlsNamedGroup.Secp256r1, stream.Handshake.NegotiatedGroup);
    }

    [TestMethod]
    public async Task FirstClientHelloRecordCarriesTheConfiguredVersion()
    {
        Diagnostics.Arrange("ClientHelloRecordVersion", "0x0303");
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectTimedAsync(settings: DefaultSettings with { ClientHelloRecordVersion = 0x0303 });
        await using Tls13ClientStream stream = client;

        WriteServer(server);
        Diagnostics.Assert("ClientHello record versions", "0x0303", Versions(server));
        CollectionAssert.AreEqual(new ushort[] { 0x0303 }, server.ClientHelloRecordVersions);
    }

    [TestMethod]
    public async Task RejectedCertificateSendsTheAlertUnderTheHandshakeKeys()
    {
        object reason = new();
        Diagnostics.Arrange("verifier verdict", "rejected");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start(verifier: new RecordingCertificateVerifier(ServerCertificateVerdict.Rejected(reason)));
        TestServerFlight flight = await server.SendServerHelloAsync();
        await server.SendAsync(TlsContentType.Handshake, flight.Handshake);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("succeeded", false, result.Succeeded);
        Diagnostics.Assert("rejection is the verifier's reason", true, ReferenceEquals(reason, result.Failure?.CertificateRejection));
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.AlertSent, result.Failure?.Origin);
        Assert.IsFalse(result.Succeeded);
        Assert.IsNull(result.Stream);
        Assert.AreSame(reason, result.Failure!.CertificateRejection);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, result.Failure.Origin);
        Assert.AreEqual(TlsAlertDescription.BadCertificate, await ReceiveAlertAsync(server));
    }

    [TestMethod]
    public async Task CorruptedServerFlightSendsBadRecordMac()
    {
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        TestServerFlight flight = await server.SendServerHelloAsync();
        byte[] record = server.Protect(TlsContentType.Handshake, flight.Handshake);
        record[10] ^= 0x01;
        Diagnostics.Arrange("corruption", "byte 10 of the protected server flight flipped");
        Diagnostics.Bytes("corrupted record", record);
        await server.SendRawAsync(record);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.BadRecordMac, result.Failure?.Alert);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.AlertSent, result.Failure?.Origin);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, result.Failure!.Alert);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, result.Failure.Origin);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, await ReceiveAlertAsync(server));
    }

    [TestMethod]
    public async Task PlaintextAlertInsteadOfAServerHelloIsReceived()
    {
        Diagnostics.Arrange("server reply", "plaintext alert 2, 40 (fatal handshake_failure)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 40]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.HandshakeFailure, result.Failure?.Alert);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.AlertReceived, result.Failure?.Origin);
        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, result.Failure!.Alert);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertReceived, result.Failure.Origin);
    }

    [TestMethod]
    public async Task WarningAlertDuringTheHandshakeIsReceivedAsAWarning()
    {
        Diagnostics.Arrange("server reply", "plaintext alert 1, 0 (warning close_notify)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [1, 0]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.AlertReceived, result.Failure?.Origin);
        Diagnostics.Assert("warning", true, result.Failure?.ServerAlertWasWarning);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertReceived, result.Failure!.Origin);
        Assert.IsTrue(result.Failure.ServerAlertWasWarning);
    }

    [TestMethod]
    public async Task FatalAlertDuringTheHandshakeIsNotAWarning()
    {
        Diagnostics.Arrange("server reply", "plaintext alert 2, 0 (fatal close_notify)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 0]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("warning", false, result.Failure?.ServerAlertWasWarning);
        Assert.IsFalse(result.Failure!.ServerAlertWasWarning);
        Assert.IsFalse(result.Failure.ReceivedMalformedRecord);
    }

    [TestMethod]
    [DataRow("48-54-54-50-2F-31-2E-31-20-34-30-30", TlsAlertDescription.UnexpectedMessage)]
    [DataRow("00-00-00-00-00-00-00-00-00-00-00-00", TlsAlertDescription.UnexpectedMessage)]
    [DataRow("80-0B-01-00-02-00-00-00-00-00-00-00", TlsAlertDescription.UnexpectedMessage)]
    [DataRow("16-80-0B-00-02-00-00-00-00-00-00-00", TlsAlertDescription.ProtocolVersion)]
    public async Task ReplyThatIsNoTlsRecordIsReportedAsAMalformedRecord(string replyHex, TlsAlertDescription expectedAlert)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex.Replace("-", string.Empty, StringComparison.Ordinal)));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", expectedAlert, result.Failure?.Alert);
        Diagnostics.Assert("malformed", true, result.Failure?.ReceivedMalformedRecord);
        Assert.AreEqual(expectedAlert, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedMalformedRecord);
    }

    [TestMethod]
    public async Task ProtectedAlertDuringTheHandshakeIsReceived()
    {
        Diagnostics.Arrange("server reply", "ServerHello, then protected alert 2, 80 (fatal internal_error)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.SendServerHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 80]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.InternalError, result.Failure?.Alert);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.AlertReceived, result.Failure?.Origin);
        Assert.AreEqual(TlsAlertDescription.InternalError, result.Failure!.Alert);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertReceived, result.Failure.Origin);
    }

    [TestMethod]
    public async Task TransportClosingBeforeTheServerHelloFailsTheHandshake()
    {
        Diagnostics.Arrange("server reply", "transport closed after the ClientHello");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, Stream serverEnd) = Start();
        await server.ReceiveClientHelloAsync();
        await serverEnd.DisposeAsync();

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.TransportClosed, result.Failure?.Origin);
        Diagnostics.Assert("alert", TlsAlertDescription.CloseNotify, result.Failure?.Alert);
        Assert.AreEqual(TlsHandshakeFailureOrigin.TransportClosed, result.Failure!.Origin);
        Assert.AreEqual(TlsAlertDescription.CloseNotify, result.Failure.Alert);
        Assert.IsFalse(result.Failure.ClosedInsideRecordOrMessage);
    }

    // The OpenSSL build answers a transport that closes inside a record or a handshake message with a decode_error alert, one that
    // closes between records with none (STD-434, BL-6911).
    [TestMethod]
    [DataRow("16-03-03", DisplayName = "inside a record header")]
    [DataRow("16-03-03-00-04-02-00", DisplayName = "inside a record")]
    [DataRow("16-03-03-00-02-02-00", DisplayName = "inside a handshake message header")]
    [DataRow("16-03-03-00-04-02-00-00-40", DisplayName = "inside a handshake message body")]
    public async Task TransportClosingInsideARecordOrAMessageIsReportedAsClosedInsideIt(string replyHex)
    {
        Diagnostics.Arrange("server reply", replyHex + " then the transport closes");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, Stream serverEnd) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex.Replace("-", string.Empty, StringComparison.Ordinal)));
        await serverEnd.DisposeAsync();

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("origin", TlsHandshakeFailureOrigin.TransportClosed, result.Failure?.Origin);
        Diagnostics.Assert("closed inside", true, result.Failure?.ClosedInsideRecordOrMessage);
        Assert.AreEqual(TlsHandshakeFailureOrigin.TransportClosed, result.Failure!.Origin);
        Assert.IsTrue(result.Failure.ClosedInsideRecordOrMessage);
    }

    // A record of an unknown content type under major version 3 is no record of another major version (STD-434, BL-6911).
    [TestMethod]
    [DataRow("63-03-03-00-02-00-00", false, DisplayName = "an unknown content type of major version 3")]
    [DataRow("48-54-54-50-2F-31-2E-31-20-34-30-30", true, DisplayName = "an HTTP reply")]
    [DataRow("16-04-03-00-02-00-00", true, DisplayName = "a handshake record of major version 4")]
    public async Task ReplyThatIsNoTlsRecordSaysWhetherItNamedAnotherMajorVersion(string replyHex, bool namedAnotherMajorVersion)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex.Replace("-", string.Empty, StringComparison.Ordinal)));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("another major version", namedAnotherMajorVersion, result.Failure?.ReceivedRecordOfAnotherMajorVersion);
        Assert.AreEqual(namedAnotherMajorVersion, result.Failure!.ReceivedRecordOfAnotherMajorVersion);
        Assert.IsTrue(result.Failure.ReceivedMalformedRecord);
    }

    [TestMethod]
    [DataRow(new byte[] { 2 })]
    [DataRow(new byte[] { 1, 1 })]
    public async Task ChangeCipherSpecOtherThanTheSingleByteOneIsUnexpected(byte[] content)
    {
        Diagnostics.Bytes("ChangeCipherSpec content", content);
        Diagnostics.Arrange("server reply", "ChangeCipherSpec record instead of a ServerHello");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.ChangeCipherSpec, content);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.UnexpectedMessage, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, result.Failure!.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, await ReceiveAlertAsync(server));
    }

    [TestMethod]
    public async Task ApplicationDataBeforeTheServerHelloIsUnexpected()
    {
        Diagnostics.Arrange("server reply", "plaintext application_data record [1]");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.ApplicationData, [1]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.UnexpectedMessage, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedUnacceptableRecord);
    }

    [TestMethod]
    public async Task EmptyHandshakeRecordIsUnexpected()
    {
        Diagnostics.Arrange("server reply", "empty handshake record");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Handshake, []);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.UnexpectedMessage, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, result.Failure!.Alert);
    }

    [TestMethod]
    public async Task PlaintextRecordOverTheLimitIsARecordOverflow()
    {
        Diagnostics.Arrange("server reply", $"plaintext handshake record of {Tls13RecordProtection.MaximumPlaintextLength + 1} bytes");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Handshake, new byte[Tls13RecordProtection.MaximumPlaintextLength + 1]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.RecordOverflow, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.RecordOverflow, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedUnacceptableRecord);
    }

    [TestMethod]
    public async Task RecordHeaderAnnouncingMoreThanARecordMayHoldIsARecordOverflow()
    {
        Diagnostics.Arrange("server reply", "header 16 03 03 48 00 (record length 0x4800)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString("1603034800"));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("unacceptable", true, result.Failure?.ReceivedUnacceptableRecord);
        Assert.AreEqual(TlsAlertDescription.RecordOverflow, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedUnacceptableRecord);
        Assert.IsFalse(result.Failure.ReceivedMalformedRecord);
    }

    [TestMethod]
    [DataRow("15030300020928", 9)]
    [DataRow("15030300020028", 0)]
    public async Task AlertWhoseLevelIsNeitherWarningNorFatalIsAMalformedAlertRecordTheServerSent(string replyHex, int level)
    {
        Diagnostics.Arrange("server reply", $"{replyHex} (level {level})");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("malformed", true, result.Failure?.ReceivedMalformedRecord);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertReceived, result.Failure!.Origin);
        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, result.Failure.Alert);
        Assert.IsTrue(result.Failure.ReceivedMalformedRecord);
        Assert.AreEqual(TlsContentType.Alert, result.Failure.MalformedRecordContentType);
    }

    [TestMethod]
    public async Task AlertWithAKnownLevelIsNotAMalformedRecord()
    {
        Diagnostics.Arrange("server reply", "15030300020228");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString("15030300020228"));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Assert.IsFalse(result.Failure!.ReceivedMalformedRecord);
        Assert.IsNull(result.Failure.MalformedRecordContentType);
    }

    [TestMethod]
    public async Task HandshakeRecordWithNoFragmentIsAnUnacceptableRecord()
    {
        Diagnostics.Arrange("server reply", "1603030000");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, Stream serverEnd) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString("1603030000"));
        await serverEnd.DisposeAsync();

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("unacceptable", true, result.Failure?.ReceivedUnacceptableRecord);
        Assert.IsTrue(result.Failure!.ReceivedUnacceptableRecord);
        Assert.IsFalse(result.Failure.ReceivedMalformedRecord);
    }

    [TestMethod]
    [DataRow("16090900040200000000", TlsContentType.Handshake)]
    [DataRow("15090900020228", TlsContentType.Alert)]
    public async Task RecordVersionAboveTlsNamesItsContentType(string replyHex, TlsContentType expected)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Assert.AreEqual(expected, result.Failure!.MalformedRecordContentType);
    }

    [TestMethod]
    [DataRow("48-54-54-50-2F-31-2E-31-20-34-30-30")]
    public async Task ReplyWithNoTlsContentTypeNamesNoContentType(string replyHex)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex.Replace("-", string.Empty, StringComparison.Ordinal)));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Assert.IsNull(result.Failure!.MalformedRecordContentType);
    }
    [TestMethod]
    [DataRow("1503030003020a00")]
    [DataRow("150303000102")]
    public async Task AlertRecordOfTheWrongLengthIsAMalformedRecord(string replyHex)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("malformed", true, result.Failure?.ReceivedMalformedRecord);
        Assert.AreEqual(TlsAlertDescription.DecodeError, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedMalformedRecord);
        Assert.IsFalse(result.Failure.ReceivedRecordVersionAboveTls);
    }

    [TestMethod]
    [DataRow("16090900040200000000", true)]
    [DataRow("16800B00040200000000", true)]
    [DataRow("16020000040200000000", false)]
    public async Task RecordVersionAboveTlsIsToldApartFromOneThatIsNoTlsRecord(string replyHex, bool expectedAboveTls)
    {
        Diagnostics.Arrange("server reply", replyHex);
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.ReceiveClientHelloAsync();
        await server.SendRawAsync(Convert.FromHexString(replyHex));

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("above TLS", expectedAboveTls, result.Failure?.ReceivedRecordVersionAboveTls);
        Assert.IsTrue(result.Failure!.ReceivedMalformedRecord);
        Assert.AreEqual(expectedAboveTls, result.Failure.ReceivedRecordVersionAboveTls);
    }

    [TestMethod]
    public async Task PlaintextHandshakeRecordAfterTheServerHelloIsUnexpected()
    {
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        TestServerFlight flight = await server.SendServerHelloAsync();
        byte[] record = [0x16, 0x03, 0x03, 0x00, 0x04, .. flight.Handshake[..4]];
        Diagnostics.Arrange("server reply", "ServerHello, then a plaintext handshake record");
        Diagnostics.Bytes("plaintext record", record);
        await server.SendRawAsync(record);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.UnexpectedMessage, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, result.Failure!.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, await ReceiveAlertAsync(server));
    }

    [TestMethod]
    public async Task ProtectedApplicationDataDuringTheHandshakeIsUnexpected()
    {
        Diagnostics.Arrange("server reply", "ServerHello, then protected application_data [1]");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Start();
        await server.SendServerHelloAsync();
        await server.SendAsync(TlsContentType.ApplicationData, [1]);

        Tls13ConnectResult result = await AwaitTimedAsync(pending);

        WriteResult(result);
        Diagnostics.Assert("alert", TlsAlertDescription.UnexpectedMessage, result.Failure?.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, result.Failure!.Alert);
        Assert.IsTrue(result.Failure.ReceivedUnacceptableRecord);
    }

    [TestMethod]
    public async Task SuiteWhoseRecordsCannotBeProtectedIsRefusedBeforeAnythingIsSent()
    {
        ScriptedTransport transport = new([]);
        Diagnostics.Arrange("cipher suites", "0x1306 (records cannot be protected); then a null transport, then null settings");

        ArgumentException suite = await Assert.ThrowsExactlyAsync<ArgumentException>(() => Tls13ClientConnection.ConnectAsync(
            transport, DefaultSettings with { CipherSuites = [0x1306] }, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Tls13ClientConnection.ConnectAsync(
            null!, DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => Tls13ClientConnection.ConnectAsync(
            transport, null!, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None));

        Diagnostics.Act("thrown for 0x1306", $"{suite.GetType().Name}: {suite.Message}");
        Diagnostics.Act("bytes written", transport.Written.Length);
        Diagnostics.Assert("transport disposed", false, transport.IsDisposed);
        Assert.IsEmpty(transport.Written);
        Assert.IsFalse(transport.IsDisposed);
    }

    private static string Versions(Tls13RecordTestServer server) =>
        string.Join(", ", server.ClientHelloRecordVersions.Select(version => $"0x{version:x4}"));

    private async Task<(Tls13ClientStream Client, Tls13RecordTestServer Server, Stream ServerEnd)> ConnectTimedAsync(
        Tls13TestServer? testServer = null, Tls13ClientSettings? settings = null, bool serverSendsChangeCipherSpec = false)
    {
        using (Diagnostics.Phase("handshake"))
        {
            return await ConnectAsync(testServer, settings, serverSendsChangeCipherSpec);
        }
    }

    private async Task<Tls13ConnectResult> AwaitTimedAsync(Task<Tls13ConnectResult> pending)
    {
        using (Diagnostics.Phase("handshake"))
        {
            return await pending;
        }
    }

    private async Task<TlsAlertDescription> ReceiveAlertAsync(Tls13RecordTestServer server)
    {
        TlsAlertDescription alert = await ReceiveFatalAlertAsync(server);
        Diagnostics.Act("alert the server received", alert);
        return alert;
    }

    private void WriteServer(Tls13RecordTestServer server)
    {
        Diagnostics.Act("ChangeCipherSpecs received", server.ChangeCipherSpecsReceived);
        Diagnostics.Act("ClientHello record versions", Versions(server));
    }

    private void WriteResult(Tls13ConnectResult result)
    {
        Diagnostics.Act("succeeded", result.Succeeded);
        Diagnostics.Act("failure alert", result.Failure?.Alert.ToString() ?? "none");
        Diagnostics.Act("failure origin", result.Failure?.Origin.ToString() ?? "none");
    }
}
