using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// BL-7327: the client refuses a handshake message its header shows to be out of place or longer than OpenSSL accepts of its
/// type, before the body arrives, and a certificate followed by other bytes (measured with curl 8.24.0, ADR-1898).
/// </summary>
[TestClass]
public sealed class HandshakeMessageLimitTests
{
    private const int LongestCertificate = 102400;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(HandshakeType.HelloRequest, 0)]
    [DataRow(HandshakeType.ServerHello, 65607)]
    [DataRow(HandshakeType.NewSessionTicket, 131338)]
    [DataRow(HandshakeType.EncryptedExtensions, 20000)]
    [DataRow(HandshakeType.Certificate, LongestCertificate)]
    [DataRow(HandshakeType.ServerKeyExchange, 102400)]
    [DataRow(HandshakeType.CertificateRequest, 102400)]
    [DataRow(HandshakeType.ServerHelloDone, 0)]
    [DataRow(HandshakeType.CertificateVerify, 65539)]
    [DataRow(HandshakeType.Finished, 64)]
    [DataRow(HandshakeType.CertificateStatus, 16384)]
    [DataRow(HandshakeType.KeyUpdate, 1)]
    [DataRow(HandshakeType.CompressedCertificate, LongestCertificate)]
    public void RefusalOf_ALengthOverOpenSslsLimit_IsIllegalParameter(HandshakeType type, int longest)
    {
        Diagnostics.Arrange("longest body", $"{type} {longest}");

        Assert.IsNull(HandshakeMessageLimits.RefusalOf(type, longest));
        Assert.AreEqual(TlsAlertDescription.IllegalParameter, HandshakeMessageLimits.RefusalOf(type, longest + 1));
    }

    // LibreSSL's limit over QUIC in curl's Windows build (BL-7347): the client's own longest Certificate, nothing else.
    [TestMethod]
    [DataRow(HandshakeType.Certificate, 262144, 262144, false)]
    [DataRow(HandshakeType.Certificate, 262145, 262144, true)]
    [DataRow(HandshakeType.Finished, 65, 262144, true)]
    public void RefusalOf_WithAClientsOwnLongestCertificate_JudgesOnlyTheCertificateByIt(HandshakeType type, int length, int longestCertificate, bool refused)
    {
        Diagnostics.Arrange("header", $"{type} {length}, longest certificate {longestCertificate}");

        TlsAlertDescription? alert = HandshakeMessageLimits.RefusalOf(type, length, longestCertificate);

        Assert.AreEqual(refused ? TlsAlertDescription.IllegalParameter : null, alert);
    }

    [TestMethod]
    [DataRow(HandshakeType.NewSessionTicket, 65541)]
    [DataRow(HandshakeType.Certificate, LongestCertificate)]
    public void RefusalInTls12Of_ALengthOverOpenSslsLimit_IsIllegalParameter(HandshakeType type, int longest)
    {
        Assert.IsNull(HandshakeMessageLimits.RefusalInTls12Of(type, longest));
        Assert.AreEqual(TlsAlertDescription.IllegalParameter, HandshakeMessageLimits.RefusalInTls12Of(type, longest + 1));
    }

    [TestMethod]
    [DataRow(HandshakeType.ServerHello, 65608)]
    [DataRow(HandshakeType.Certificate, LongestCertificate + 1)]
    [DataRow(HandshakeType.ServerKeyExchange, 102401)]
    [DataRow(HandshakeType.CertificateRequest, 102401)]
    [DataRow(HandshakeType.ServerHelloDone, 1)]
    public void Tls12Handshake_HeaderOfAMessageTooLong_FailsBeforeTheBodyArrives(HandshakeType type, int length)
    {
        Tls12ClientHandshake client = Tls12HandshakeDriver.Client();
        Tls12TestServer server = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true };

        Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(client, server, flight => Tls12HandshakeDriver.Replace(flight, type, Header(type, length)));

        AssertRefusedByHeader(TlsAlertDescription.IllegalParameter, output.Failure);
    }

    [TestMethod]
    [DataRow(HandshakeType.NewSessionTicket, 65542)]
    [DataRow(HandshakeType.Finished, 65)]
    public void Tls12Handshake_HeaderOfAFinalMessageTooLong_FailsBeforeTheBodyArrives(HandshakeType type, int length)
    {
        Tls12ClientHandshake client = Tls12HandshakeDriver.Client(Tls12HandshakeDriver.DefaultSettings with { OfferSessionTicket = true });
        Tls12TestServer server = new(TestServerCredential.Ed25519()) { IssueTicket = true };

        Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(client, server, replaceFinalFlight: flight => Tls12HandshakeDriver.Replace(flight, type, Header(type, length)));

        AssertRefusedByHeader(TlsAlertDescription.IllegalParameter, output.Failure);
    }

    [TestMethod]
    [DataRow(HandshakeType.ServerHello, HandshakeType.Certificate)]
    [DataRow(HandshakeType.Certificate, HandshakeType.ServerKeyExchange)]
    [DataRow(HandshakeType.Certificate, HandshakeType.HelloRequest)]
    [DataRow(HandshakeType.ServerKeyExchange, HandshakeType.CertificateStatus)]
    public void Tls12Handshake_HeaderOfAMessageOutOfPlace_IsUnexpectedHoweverLong(HandshakeType place, HandshakeType type)
    {
        Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(
            Tls12HandshakeDriver.Client(), new Tls12TestServer(TestServerCredential.Ed25519()), flight => Tls12HandshakeDriver.Replace(flight, place, Header(type, 200000)));

        AssertRefusedByHeader(TlsAlertDescription.UnexpectedMessage, output.Failure);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(10)]
    public void Tls12Handshake_BytesAfterAnyCertificate_AreALengthMismatch(int trailing)
    {
        TestServerCredential credential = TestServerCredential.Ed25519();
        byte[] followed = [.. credential.Certificate, .. new byte[trailing]];

        foreach (byte[][] chain in new byte[][][] { [followed], [credential.Certificate, followed] })
        {
            Tls12HandshakeOutput output = Tls12HandshakeDriver.Run(
                Tls12HandshakeDriver.Client(), new Tls12TestServer(credential), flight => Tls12HandshakeDriver.Replace(flight, HandshakeType.Certificate, new Tls12CertificateMessage(chain).Encode()));

            AssertCertificateLengthMismatch(output.Failure);
        }
    }

    [TestMethod]
    public void Tls13Handshake_HeaderOfAServerHelloTooLong_FailsBeforeTheBodyArrives()
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client();

        Tls13HandshakeOutput output = HandshakeDriver.Run(client, new Tls13TestServer(TestServerCredential.Ed25519()), replaceServerHello: _ => Header(HandshakeType.ServerHello, 65608));

        AssertRefusedByHeader(TlsAlertDescription.IllegalParameter, output.Failure);
    }

    [TestMethod]
    [DataRow(HandshakeType.EncryptedExtensions, 20001)]
    [DataRow(HandshakeType.CertificateRequest, 102401)]
    [DataRow(HandshakeType.Certificate, LongestCertificate + 1)]
    [DataRow(HandshakeType.CertificateVerify, 65540)]
    [DataRow(HandshakeType.Finished, 65)]
    public void Tls13Handshake_HeaderOfAMessageTooLong_FailsBeforeTheBodyArrives(HandshakeType type, int length)
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client();
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { RequestClientCertificate = true };

        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server, replaceFlight: flight => HandshakeDriver.Replace(flight, type, Header(type, length)));

        AssertRefusedByHeader(TlsAlertDescription.IllegalParameter, output.Failure);
    }

    [TestMethod]
    [DataRow(HandshakeType.ServerKeyExchange)]
    [DataRow(HandshakeType.CompressedCertificate)]
    public void Tls13Handshake_HeaderOfAMessageOutOfPlace_IsUnexpectedHoweverLong(HandshakeType type)
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client();

        Tls13HandshakeOutput output = HandshakeDriver.Run(
            client, new Tls13TestServer(TestServerCredential.Ed25519()), replaceFlight: flight => HandshakeDriver.Replace(flight, HandshakeType.Certificate, Header(type, 200000)));

        AssertRefusedByHeader(TlsAlertDescription.UnexpectedMessage, output.Failure);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(10)]
    public void Tls13Handshake_BytesAfterAnyCertificate_AreALengthMismatch(int trailing)
    {
        TestServerCredential credential = TestServerCredential.Ed25519();
        CertificateEntry followed = new([.. credential.Certificate, .. new byte[trailing]], []);

        foreach (CertificateEntry[] chain in new CertificateEntry[][] { [followed], [new CertificateEntry(credential.Certificate, []), followed] })
        {
            using Tls13ClientHandshake client = HandshakeDriver.Client();
            Tls13HandshakeOutput output = HandshakeDriver.Run(
                client, new Tls13TestServer(credential), replaceFlight: flight => HandshakeDriver.Replace(flight, HandshakeType.Certificate, new CertificateMessage([], chain).Encode()));

            AssertCertificateLengthMismatch(output.Failure);
        }
    }

    // A small message can claim to hold a Certificate that OpenSSL would refuse uncompressed; nothing is decompressed then.
    [TestMethod]
    [DataRow(LongestCertificate, TlsAlertDescription.BadCertificate, false)]
    [DataRow(LongestCertificate + 1, TlsAlertDescription.IllegalParameter, true)]
    public void Tls13Handshake_CompressedCertificateThatDeclaresMoreThanTheLimit_IsRefusedForItsLength(int declared, TlsAlertDescription alert, bool isForItsLength)
    {
        using Tls13ClientHandshake client = HandshakeDriver.Client(HandshakeDriver.DefaultSettings with { CertificateCompressionAlgorithms = [CertificateCompressionAlgorithm.Zlib] });
        Tls13TestServer server = new(TestServerCredential.Ed25519()) { CompressCertificate = _ => new CompressedCertificate(CertificateCompressionAlgorithm.Zlib, declared, [1, 2, 3]) };

        Tls13HandshakeOutput output = HandshakeDriver.Run(client, server);

        Assert.AreEqual(alert, output.Failure!.Alert);
        Assert.AreEqual(isForItsLength, output.Failure.MessageRefusedByHeader);
    }

    [TestMethod]
    [DataRow(HandshakeType.HelloRequest, 1, TlsAlertDescription.IllegalParameter)]
    [DataRow(HandshakeType.Certificate, 15000000, TlsAlertDescription.UnexpectedMessage)]
    public async Task Tls12Stream_HeaderItRefuses_FailsThisReadAndTheNextBeforeTheBodyArrives(HandshakeType type, int length, TlsAlertDescription alert)
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await Tls12PipeDriver.ConnectAsync();
        await using Tls12ClientStream stream = client;

        await server.SendAsync(TlsContentType.Handshake, Header(type, length));

        await AssertReadsRefusedByHeaderAsync(stream, alert);
        Assert.AreEqual(alert, await Tls12PipeDriver.ReceiveFatalAlertAsync(server));
    }

    [TestMethod]
    public async Task Tls12Stream_MessageTooLongInARenegotiation_FailsTheReadBeforeTheBodyArrives()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await Tls12PipeDriver.ConnectAsync();
        await using Tls12ClientStream stream = client;

        await server.SendAsync(TlsContentType.Handshake, [0, 0, 0, 0]);
        await server.SendAsync(TlsContentType.Handshake, Header(HandshakeType.ServerHello, 65608));

        await AssertReadsRefusedByHeaderAsync(stream, TlsAlertDescription.IllegalParameter);
    }

    [TestMethod]
    [DataRow(HandshakeType.NewSessionTicket, 131339, TlsAlertDescription.IllegalParameter)]
    [DataRow(HandshakeType.KeyUpdate, 2, TlsAlertDescription.IllegalParameter)]
    [DataRow(HandshakeType.CertificateRequest, 1, TlsAlertDescription.UnexpectedMessage)]
    [DataRow(HandshakeType.Certificate, 15000000, TlsAlertDescription.UnexpectedMessage)]
    public async Task Tls13Stream_HeaderItRefuses_FailsThisReadAndTheNextBeforeTheBodyArrives(HandshakeType type, int length, TlsAlertDescription alert)
    {
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await Tls13PipeDriver.ConnectAsync();
        await using Tls13ClientStream stream = client;

        await server.SendAsync(TlsContentType.Handshake, Header(type, length));

        await AssertReadsRefusedByHeaderAsync(stream, alert);
        Assert.AreEqual(alert, await Tls13PipeDriver.ReceiveFatalAlertAsync(server));
    }

    [TestMethod]
    [DataRow("30030201", false)]
    [DataRow("0000", false)]
    [DataRow("0000ff", true)]
    [DataRow("", false)]
    public void HasBytesAfterIt_LooksOnlyAtWhereTheValueEnds(string certificate, bool expected) =>
        Assert.AreEqual(expected, CertificateDer.HasBytesAfterIt(Convert.FromHexString(certificate)));

    private static byte[] Header(HandshakeType type, int length) => [(byte)type, (byte)(length >> 16), (byte)(length >> 8), (byte)length];

    private static async Task AssertReadsRefusedByHeaderAsync(Stream stream, TlsAlertDescription alert)
    {
        for (int read = 0; read < 2; read++)
        {
            TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await stream.ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.AreEqual(alert, failure.Alert);
            Assert.IsTrue(failure.IsMessageRefusedByHeader);
            Assert.IsFalse(failure.IsFromServer);
        }
    }

    private static void AssertRefusedByHeader(TlsAlertDescription alert, TlsHandshakeFailure? failure)
    {
        Assert.IsNotNull(failure);
        Assert.AreEqual(alert, failure.Alert);
        Assert.IsTrue(failure.MessageRefusedByHeader);
    }

    private static void AssertCertificateLengthMismatch(TlsHandshakeFailure? failure)
    {
        Assert.IsNotNull(failure);
        Assert.AreEqual(TlsAlertDescription.DecodeError, failure.Alert);
        Assert.IsTrue(failure.CertificateLengthMismatched);
    }
}
