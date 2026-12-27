namespace Curl.Tls;

/// <summary>
/// Pins what OpenSSL makes of the alerts and empty records a server sends during a handshake, as curl 8.24.0 on OpenSSL 3.5.10
/// showed it against a scripted server (STD-497, BL-7040, ADR-1997), and that the hand-built client applies it only when its
/// settings ask for it.
/// </summary>
[TestClass]
public sealed class OpenSslHandshakeRecordRulesTests
{
    private static readonly byte[] UnrecognizedNameWarning = [1, 112];

    private static readonly Tls13ClientSettings Tls13Settings = Tls13PipeDriver.DefaultSettings with { AppliesOpenSslRecordRules = true };

    private static readonly Tls12ClientSettings Tls12Settings = Tls12PipeDriver.DefaultSettings with { AppliesOpenSslRecordRules = true };

    [TestMethod]
    [DataRow(new byte[] { 2 }, DisplayName = "one byte")]
    [DataRow(new byte[] { 2, 40, 2 }, DisplayName = "three bytes")]
    [DataRow(new byte[0], DisplayName = "empty")]
    public void CheckHoldsOneAlert_AnyOtherLengthThanTwo_IsRefusedAsAnInvalidAlert(byte[] content)
    {
        var refusal = Assert.ThrowsExactly<TlsAlertException>(() => OpenSslHandshakeRecordRules.CheckHoldsOneAlert(content));

        AssertRefusal(refusal, TlsAlertDescription.UnexpectedMessage, TlsReadFault.InvalidAlert);
    }

    [TestMethod]
    [DataRow((byte)3, (byte)40, TlsAlertDescription.IllegalParameter, TlsReadFault.UnknownAlertType, DisplayName = "a level that does not exist")]
    [DataRow((byte)1, (byte)100, TlsAlertDescription.HandshakeFailure, TlsReadFault.NoRenegotiation, DisplayName = "a no_renegotiation warning")]
    public void ThrowUnlessPassedOver_AlertTheClientRefuses_NamesTheAlertToSendAndTheFault(byte level, byte description, TlsAlertDescription sent, TlsReadFault fault)
    {
        var refusal = Assert.ThrowsExactly<TlsAlertException>(() => new OpenSslHandshakeRecordRules().ThrowUnlessPassedOver([level, description], isTls13Negotiated: false));

        AssertRefusal(refusal, sent, fault);
    }

    [TestMethod]
    [DataRow(false, (byte)2, (byte)40, DisplayName = "a fatal alert")]
    [DataRow(false, (byte)1, (byte)0, DisplayName = "a close_notify warning")]
    [DataRow(true, (byte)1, (byte)112, DisplayName = "a warning once TLS 1.3 is negotiated")]
    public void ThrowUnlessPassedOver_AlertThatEndsTheHandshake_IsTheServers(bool isTls13Negotiated, byte level, byte description)
    {
        var ended = Assert.ThrowsExactly<TlsAlertException>(() => new OpenSslHandshakeRecordRules().ThrowUnlessPassedOver([level, description], isTls13Negotiated));

        Assert.IsTrue(ended.IsFromServer);
        Assert.AreEqual((TlsAlertDescription)description, ended.Alert);
    }

    [TestMethod]
    [DataRow(false, (byte)112)]
    [DataRow(true, (byte)90)]
    public void ThrowUnlessPassedOver_FifthWarningInARow_IsRefused(bool isTls13Negotiated, byte description)
    {
        OpenSslHandshakeRecordRules rules = new();
        byte[] warning = [1, description];
        for (int count = 1; count <= 4; count++)
        {
            rules.ThrowUnlessPassedOver(warning, isTls13Negotiated);
        }

        var refusal = Assert.ThrowsExactly<TlsAlertException>(() => rules.ThrowUnlessPassedOver(warning, isTls13Negotiated));

        AssertRefusal(refusal, TlsAlertDescription.UnexpectedMessage, TlsReadFault.TooManyWarningAlerts);
    }

    [TestMethod]
    [DataRow(TlsContentType.Handshake, false, true, DisplayName = "a handshake record starts the count again")]
    [DataRow(TlsContentType.Handshake, true, false, DisplayName = "an empty record does not")]
    [DataRow(TlsContentType.Alert, false, false, DisplayName = "an alert record does not")]
    public void PassesOver_RecordBetweenWarnings_StartsTheirCountAgainOnlyWithContent(TlsContentType between, bool isEmpty, bool fifthPasses)
    {
        OpenSslHandshakeRecordRules rules = new();
        for (int count = 1; count <= 4; count++)
        {
            rules.ThrowUnlessPassedOver(UnrecognizedNameWarning, isTls13Negotiated: false);
        }

        rules.PassesOver(between, isEmpty);

        TlsAlertException? refusal = null;
        try
        {
            rules.ThrowUnlessPassedOver(UnrecognizedNameWarning, isTls13Negotiated: false);
        }
        catch (TlsAlertException thrown)
        {
            refusal = thrown;
        }

        Assert.AreEqual(fifthPasses, refusal is null);
    }

    [TestMethod]
    [DataRow(TlsContentType.Handshake)]
    [DataRow(TlsContentType.ChangeCipherSpec)]
    public void PassesOver_EmptyRecords_PassesThirtyTwoInARowAndRefusesTheNext(TlsContentType type)
    {
        OpenSslHandshakeRecordRules rules = new();
        Assert.IsTrue(rules.PassesOver(type, isEmpty: true));
        Assert.IsFalse(rules.PassesOver(TlsContentType.Handshake, isEmpty: false));
        for (int count = 1; count <= 32; count++)
        {
            Assert.IsTrue(rules.PassesOver(type, isEmpty: true));
        }

        var refusal = Assert.ThrowsExactly<TlsAlertException>(() => rules.PassesOver(type, isEmpty: true));

        AssertRefusal(refusal, TlsAlertDescription.UnexpectedMessage, TlsReadFault.RecordTooSmall);
    }

    [TestMethod]
    [DataRow(TlsContentType.ApplicationData)]
    [DataRow(TlsContentType.Alert)]
    public void PassesOver_EmptyRecordOfAnotherType_IsNotPassedOver(TlsContentType type) =>
        Assert.IsFalse(new OpenSslHandshakeRecordRules().PassesOver(type, isEmpty: true));

    // An unrecognized_name warning, an empty handshake record, an empty change_cipher_spec one, then the ServerHello.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConnectAsync_WarningAndEmptyRecordsBeforeTheServerHello_CompletesTheHandshake(bool serverChoosesTls13)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        await serverEnd.WriteAsync(Convert.FromHexString("15030300020170" + "1603030000" + "1403030000"));
        Task server = serverChoosesTls13
            ? new Tls13RecordTestServer(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519())).HandshakeAsync()
            : new Tls12RecordTestServer(serverEnd, new Tls12TestServer(TestServerCredential.Ed25519())).HandshakeAsync();

        TlsConnectResult result = await ConnectAsync(clientEnd);
        await server;

        Assert.IsTrue(result.Succeeded);
        Assert.AreEqual(serverChoosesTls13, result.Tls13Stream is not null);
    }

    [TestMethod]
    public async Task ConnectAsync_UserCanceledAfterATls13ServerHello_CompletesTheHandshake()
    {
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Tls13PipeDriver.Start(settings: Tls13Settings);
        TestServerFlight flight = await server.SendServerHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [1, 90]);
        await server.SendAsync(TlsContentType.Handshake, flight.Handshake);
        await server.ReceiveClientFinishedAsync();

        Assert.IsNull((await pending).Failure);
    }

    // What the version peek before the ServerHello cannot pass over is judged, and answered, by the TLS 1.3 client.
    [TestMethod]
    [DataRow("1503030001" + "02", TlsAlertDescription.UnexpectedMessage, TlsReadFault.InvalidAlert)]
    [DataRow("1503030002" + "0328", TlsAlertDescription.IllegalParameter, TlsReadFault.UnknownAlertType)]
    [DataRow("1403030001" + "02", TlsAlertDescription.UnexpectedMessage, null)]
    public async Task ConnectAsync_RecordTheClientRefusesBeforeTheServerHello_FailsWithItsAlert(string records, TlsAlertDescription alert, TlsReadFault? fault)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        await serverEnd.WriteAsync(Convert.FromHexString(records));

        TlsConnectResult result = await ConnectAsync(clientEnd);

        Assert.AreEqual(alert, result.Failure!.Alert);
        Assert.AreEqual(fault, result.Failure.ReadFault);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, result.Failure.Origin);
    }

    // A record of no TLS version is refused by its header, before its content has come.
    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ConnectAsync_AlertRecordOfAnotherMajorVersion_IsRefusedByItsHeader()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        await serverEnd.WriteAsync(Convert.FromHexString("1504030002"));

        TlsConnectResult result = await ConnectAsync(clientEnd);

        Assert.IsTrue(result.Failure!.ReceivedMalformedRecord);
    }

    [TestMethod]
    public async Task Tls12ConnectAsync_NoRenegotiationWarning_FailsWithHandshakeFailure()
    {
        (Task<Tls12ConnectResult> pending, Tls12RecordTestServer server, _) = Tls12PipeDriver.Start(settings: Tls12Settings);
        await server.AnswerClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [1, 100]);

        TlsHandshakeFailure failure = (await pending).Failure!;

        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, failure.Alert);
        Assert.AreEqual(TlsReadFault.NoRenegotiation, failure.ReadFault);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertSent, failure.Origin);
    }

    // Without the setting, as in the Schannel build and over QUIC, the first alert still ends the handshake.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConnectAsync_WarningWithoutTheSetting_EndsTheHandshake(bool offersTls13)
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        await serverEnd.WriteAsync(Convert.FromHexString("15030300020170"));

        TlsHandshakeFailure? failure = offersTls13
            ? (await TlsClientConnection.ConnectAsync(clientEnd, new TlsClientSettings(Tls13PipeDriver.DefaultSettings, Tls12PipeDriver.DefaultSettings), SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None)).Failure
            : (await Tls12ClientConnection.ConnectAsync(clientEnd, Tls12PipeDriver.DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None)).Failure;

        Assert.AreEqual(TlsAlertDescription.UnrecognizedName, failure!.Alert);
        Assert.AreEqual(TlsHandshakeFailureOrigin.AlertReceived, failure.Origin);
    }

    private static Task<TlsConnectResult> ConnectAsync(Stream clientEnd) =>
        TlsClientConnection.ConnectAsync(clientEnd, new TlsClientSettings(Tls13Settings, Tls12Settings), SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);

    private static void AssertRefusal(TlsAlertException refusal, TlsAlertDescription alert, TlsReadFault fault)
    {
        Assert.IsFalse(refusal.IsFromServer);
        Assert.AreEqual(alert, refusal.Alert);
        Assert.AreEqual(fault, refusal.ReadFault);
    }
}
