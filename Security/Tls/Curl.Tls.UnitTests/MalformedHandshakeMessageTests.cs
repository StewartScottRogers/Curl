namespace Curl.Tls;

/// <summary>
/// Gives the client one handshake message that is wrong inside, though its type and length are accepted, and checks the alert
/// it answers with and the fault it names: what curl 8.24.0 on OpenSSL 4.1.1 sent and printed for the same bytes (ADR-1967).
/// </summary>
[TestClass]
public sealed class MalformedHandshakeMessageTests
{
    private const string ServerHelloFields = "0303" + "0000000000000000000000000000000000000000000000000000000000000000" + "00" + "C02B" + "00";

    [TestMethod]
    [DataRow(HandshakeType.ServerHello, 200, TlsAlertDescription.DecodeError, TlsReadFault.BadLength)]
    [DataRow(HandshakeType.ServerHello, 20, TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateStatus, 100, TlsAlertDescription.DecodeError, TlsReadFault.UnsupportedStatusType)]
    [DataRow(HandshakeType.CertificateStatus, 0, TlsAlertDescription.DecodeError, TlsReadFault.UnsupportedStatusType)]
    [DataRow(HandshakeType.ServerKeyExchange, 100, TlsAlertDescription.IllegalParameter, TlsReadFault.WrongCurve)]
    [DataRow(HandshakeType.CertificateRequest, 100, TlsAlertDescription.InternalError, TlsReadFault.SignatureAlgorithmsError)]
    public void Tls12Handshake_MessageOfZeros_NamesTheFault(HandshakeType type, int length, TlsAlertDescription alert, TlsReadFault fault) =>
        AssertRefused(alert, fault, RunTls12(type, new byte[length]));

    [TestMethod]
    [DataRow(HandshakeType.ServerHello, ServerHelloFields + "000900", TlsAlertDescription.DecodeError, TlsReadFault.BadLength)]
    [DataRow(HandshakeType.ServerHello, ServerHelloFields + "0003000000", TlsAlertDescription.DecodeError, TlsReadFault.BadExtension)]
    [DataRow(HandshakeType.ServerHello, ServerHelloFields, TlsAlertDescription.HandshakeFailure, TlsReadFault.UnsafeLegacyRenegotiation)]
    [DataRow(HandshakeType.ServerKeyExchange, "03", TlsAlertDescription.DecodeError, TlsReadFault.LengthTooShort)]
    [DataRow(HandshakeType.CertificateStatus, "010000010000", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.ServerKeyExchange, "0300990100", TlsAlertDescription.IllegalParameter, TlsReadFault.WrongCurve)]
    [DataRow(HandshakeType.ServerKeyExchange, "03001D20", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateRequest, "014000000000", TlsAlertDescription.InternalError, TlsReadFault.SignatureAlgorithmsError)]
    [DataRow(HandshakeType.CertificateRequest, "014000030403040000", TlsAlertDescription.InternalError, TlsReadFault.SignatureAlgorithmsError)]
    [DataRow(HandshakeType.CertificateRequest, "0140000904", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateRequest, "014000020403000000", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    public void Tls12Handshake_MalformedMessage_NamesTheFault(HandshakeType type, string body, TlsAlertDescription alert, TlsReadFault fault) =>
        AssertRefused(alert, fault, RunTls12(type, Convert.FromHexString(body)));

    [TestMethod]
    public void Tls12Handshake_GroupTheClientDidNotOffer_IsAWrongCurve()
    {
        Tls12ClientHandshake client = Tls12HandshakeDriver.Client(Tls12HandshakeDriver.DefaultSettings with { SupportedGroups = [TlsNamedGroup.X25519] });
        Tls12TestServer server = new(TestServerCredential.Ed25519()) { EcdheGroup = TlsNamedGroup.Secp256r1 };

        AssertRefused(TlsAlertDescription.IllegalParameter, TlsReadFault.WrongCurve, Tls12HandshakeDriver.Run(client, server).Failure);
    }

    [TestMethod]
    [DataRow(0, TlsAlertDescription.DecodeError, TlsReadFault.BadDigestLength)]
    [DataRow(11, TlsAlertDescription.DecodeError, TlsReadFault.BadDigestLength)]
    [DataRow(12, TlsAlertDescription.DecryptError, TlsReadFault.DigestCheckFailed)]
    public void Tls12Handshake_WrongFinished_NamesTheFault(int length, TlsAlertDescription alert, TlsReadFault fault)
    {
        Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(
            Tls12HandshakeDriver.Client(),
            new Tls12TestServer(TestServerCredential.Ed25519()),
            replaceFinalFlight: flight => Tls12HandshakeDriver.Replace(flight, HandshakeType.Finished, Message(HandshakeType.Finished, new byte[length])));

        AssertRefused(alert, fault, output.Failure);
    }

    [TestMethod]
    [DataRow(HandshakeType.CertificateRequest, 100, TlsAlertDescription.MissingExtension, TlsReadFault.MissingSignatureAlgorithms)]
    [DataRow(HandshakeType.CertificateRequest, 0, TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateVerify, 100, TlsAlertDescription.IllegalParameter, TlsReadFault.WrongSignatureType)]
    [DataRow(HandshakeType.CertificateVerify, 1, TlsAlertDescription.DecodeError, TlsReadFault.BadPacket)]
    [DataRow(HandshakeType.Finished, 31, TlsAlertDescription.DecodeError, TlsReadFault.BadDigestLength)]
    [DataRow(HandshakeType.Finished, 32, TlsAlertDescription.DecryptError, TlsReadFault.DigestCheckFailed)]
    public void Tls13Handshake_MessageOfZeros_NamesTheFault(HandshakeType type, int length, TlsAlertDescription alert, TlsReadFault fault) =>
        AssertRefused(alert, fault, RunTls13(type, new byte[length]));

    [TestMethod]
    [DataRow(HandshakeType.CertificateRequest, "000009", TlsAlertDescription.DecodeError, TlsReadFault.BadLength)]
    [DataRow(HandshakeType.CertificateRequest, "000008000D00040002080700", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateRequest, "01010000", TlsAlertDescription.MissingExtension, TlsReadFault.MissingSignatureAlgorithms)]
    [DataRow(HandshakeType.CertificateRequest, "000003000D00", TlsAlertDescription.DecodeError, TlsReadFault.BadExtension)]
    [DataRow(HandshakeType.CertificateVerify, "080700010000", TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateVerify, "0403000100", TlsAlertDescription.IllegalParameter, TlsReadFault.WrongSignatureType, DisplayName = "an offered scheme for another kind of key")]
    [DataRow(HandshakeType.CertificateVerify, "0807000100", TlsAlertDescription.DecryptError, null, DisplayName = "a wrong signature")]
    public void Tls13Handshake_MalformedMessage_NamesTheFault(HandshakeType type, string body, TlsAlertDescription alert, TlsReadFault? fault) =>
        AssertRefused(alert, fault, RunTls13(type, Convert.FromHexString(body)));

    [TestMethod]
    [DataRow(HandshakeType.NewSessionTicket, 100, TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.NewSessionTicket, 3, TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    [DataRow(HandshakeType.CertificateRequest, 100, TlsAlertDescription.MissingExtension, TlsReadFault.MissingSignatureAlgorithms)]
    [DataRow(HandshakeType.CertificateRequest, 0, TlsAlertDescription.DecodeError, TlsReadFault.LengthMismatch)]
    public async Task Tls13Stream_MessageOfZeros_FailsThisReadAndTheNextNamingTheFault(HandshakeType type, int length, TlsAlertDescription alert, TlsReadFault fault)
    {
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await Tls13PipeDriver.ConnectAsync(settings: Tls13PipeDriver.DefaultSettings with
        {
            ExtensionOrder = [.. Tls13ClientSettings.DefaultExtensionOrder, TlsExtensionType.PostHandshakeAuth],
        });
        await using Tls13ClientStream stream = client;

        await server.SendAsync(TlsContentType.Handshake, Message(type, new byte[length]));

        await AssertReadsRefusedAsync(stream, alert, fault);
        Assert.AreEqual(alert, await Tls13PipeDriver.ReceiveFatalAlertAsync(server));
    }

    [TestMethod]
    public async Task Tls12Stream_ServerHelloOfZerosInARenegotiation_FailsThisReadAndTheNextNamingTheFault()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await Tls12PipeDriver.ConnectAsync();
        await using Tls12ClientStream stream = client;

        await server.SendAsync(TlsContentType.Handshake, [0, 0, 0, 0]);
        await server.SendAsync(TlsContentType.Handshake, Message(HandshakeType.ServerHello, new byte[200]));

        await AssertReadsRefusedAsync(stream, TlsAlertDescription.DecodeError, TlsReadFault.BadLength);
    }

    private static byte[] Message(HandshakeType type, byte[] body) => new HandshakeMessage(type, body).Encode();

    private static TlsHandshakeFailure? RunTls12(HandshakeType type, byte[] body)
    {
        Tls12ClientHandshake client = Tls12HandshakeDriver.Client(Tls12HandshakeDriver.DefaultSettings with { RequestOcspStatus = type == HandshakeType.CertificateStatus });
        Tls12TestServer server = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true, OcspResponse = [1] };
        return Tls12HandshakeDriver.Run(client, server, flight => Tls12HandshakeDriver.Replace(flight, type, Message(type, body))).Failure;
    }

    private static TlsHandshakeFailure? RunTls13(HandshakeType type, byte[] body)
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client();
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true };
        return HandshakeDriver.Run(client, server, replaceFlight: flight => HandshakeDriver.Replace(flight, type, Message(type, body))).Failure;
    }

    private static void AssertRefused(TlsAlertDescription alert, TlsReadFault? fault, TlsHandshakeFailure? failure)
    {
        Assert.IsNotNull(failure);
        Assert.AreEqual(alert, failure.Alert);
        Assert.AreEqual(fault, failure.ReadFault);
    }

    private static async Task AssertReadsRefusedAsync(Stream stream, TlsAlertDescription alert, TlsReadFault fault)
    {
        for (int read = 0; read < 2; read++)
        {
            TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await stream.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.AreEqual(alert, failure.Alert);
            Assert.AreEqual(fault, failure.ReadFault);
        }
    }
}
