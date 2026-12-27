using System.Buffers.Binary;
using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Runs <see cref="Tls13ClientConnection" /> and <see cref="Tls12ClientConnection" /> over a
/// pipe to the in-memory servers with a <see cref="TlsHandshakeMessageObserver" /> set, and
/// pins every handshake message and <c>change_cipher_spec</c> it is told of, in wire order.
/// </summary>
[TestClass]
public sealed class TlsHandshakeMessageObserverTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task Tls13ConnectAsync_ObserverSet_ReportsEveryMessageFromClientHelloToClientFinished()
    {
        List<ObservedMessage> observed = [];
        Tls13ClientSettings settings = Tls13PipeDriver.DefaultSettings with { SendLegacySessionId = true, HandshakeMessageObserver = Record(observed) };
        Diagnostics.Arrange("settings", "SendLegacySessionId = true, an observer");
        Diagnostics.Arrange("server", "sends a ChangeCipherSpec");

        (Tls13ClientStream client, _, _) = await Tls13PipeDriver.ConnectAsync(settings: settings, serverSendsChangeCipherSpec: true);
        await using Tls13ClientStream stream = client;

        string[] expected =
        [
            "Write Handshake 1 0x0301",
            "Read Handshake 2 0x0303",
            "Read ChangeCipherSpec 1 0x0303",
            "Read Handshake 8 0x0303",
            "Read Handshake 11 0x0303",
            "Read Handshake 15 0x0303",
            "Read Handshake 20 0x0303",
            "Write ChangeCipherSpec 1 0x0303",
            "Write Handshake 20 0x0303",
        ];
        AssertObserved(expected, observed);
    }

    [TestMethod]
    public async Task Tls12ConnectAsync_ObserverSet_ReportsEveryMessageAndBothChangeCipherSpecs()
    {
        List<ObservedMessage> observed = [];
        Tls12ClientSettings settings = Tls12PipeDriver.DefaultSettings with { HandshakeMessageObserver = Record(observed) };
        Diagnostics.Arrange("settings", "an observer");
        Diagnostics.Arrange("server", "handshake records of 100 bytes, so messages span records");

        (Tls12ClientStream client, _, _) = await Tls12PipeDriver.ConnectAsync(settings: settings, handshakeRecordLength: 100);
        await using Tls12ClientStream stream = client;

        string[] expected =
        [
            "Write Handshake 1 0x0301",
            "Read Handshake 2 0x0303",
            "Read Handshake 11 0x0303",
            "Read Handshake 12 0x0303",
            "Read Handshake 14 0x0303",
            "Write Handshake 16 0x0303",
            "Write ChangeCipherSpec 1 0x0303",
            "Write Handshake 20 0x0303",
            "Read ChangeCipherSpec 1 0x0303",
            "Read Handshake 20 0x0303",
        ];
        AssertObserved(expected, observed);
    }

    // STD-549 (BL-7041, ADR-1998): OpenSSL refuses the chain without tracing the ServerKeyExchange after it.
    [TestMethod]
    public async Task Tls12ConnectAsync_ChainRefused_ReportsNoMessageAfterTheCertificate()
    {
        List<ObservedMessage> observed = [];
        Tls12ClientSettings settings = Tls12PipeDriver.DefaultSettings with { HandshakeMessageObserver = Record(observed) };
        Diagnostics.Arrange("verifier", "refuses the chain");
        (Task<Tls12ConnectResult> pending, Tls12RecordTestServer server, _) = Tls12PipeDriver.Start(settings: settings, verifier: new RecordingCertificateVerifier(ServerCertificateVerdict.Rejected("refused")));
        await server.SendFlightAsync(await server.AnswerClientHelloAsync());

        Tls12ConnectResult result = await pending;

        Assert.AreEqual("refused", result.Failure!.CertificateRejection);
        AssertObserved(["Write Handshake 1 0x0301", "Read Handshake 2 0x0303", "Read Handshake 11 0x0303"], observed);
    }

    // STD-401 (d): the client's Certificate, CertificateVerify and Finished leave as one flight, and OpenSSL's callback names each.
    [TestMethod]
    public async Task Tls13ConnectAsync_ClientCertificateSent_ReportsCertificateCertificateVerifyAndFinishedApart()
    {
        List<ObservedMessage> observed = [];
        TestServerCredential clientCredential = TestServerCredential.Ecdsa(System.Security.Cryptography.ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        Tls13ClientSettings settings = Tls13PipeDriver.DefaultSettings with
        {
            ClientCertificate = new TlsClientCertificate([clientCredential.Certificate], clientCredential.SigningKey),
            HandshakeMessageObserver = Record(observed),
        };
        Diagnostics.Arrange("server", "requests a client certificate");

        (Tls13ClientStream client, _, _) = await Tls13PipeDriver.ConnectAsync(new Tls13TestServer(TestServerCredential.Ed25519()) { RequestClientCertificate = true }, settings);
        await using Tls13ClientStream stream = client;

        string[] actual = [.. observed.Select(message => message.Describe())];
        Diagnostics.Act("observed", string.Join("; ", actual));
        CollectionAssert.AreEqual(new[] { "Write Handshake 11 0x0303", "Write Handshake 15 0x0303", "Write Handshake 20 0x0303" }, actual[^3..]);
        AssertWhole(observed);
    }

    // STD-372: OpenSSL's message callback also traces an alert the server sends, as its two bytes.
    [TestMethod]
    public async Task Tls12ConnectAsync_ServerSendsFatalAlert_ReportsTheAlertAfterTheClientHello()
    {
        List<ObservedMessage> observed = [];
        Diagnostics.Arrange("server", "fatal handshake_failure alert (2, 40) after the ClientHello");
        (Task<Tls12ConnectResult> pending, Tls12RecordTestServer server, _) = Tls12PipeDriver.Start(settings: Tls12PipeDriver.DefaultSettings with { HandshakeMessageObserver = Record(observed) });
        await server.AnswerClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 40]);

        Tls12ConnectResult result = await pending;

        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, result.Failure!.Alert);
        AssertAlertObservedLast(observed, "Write Handshake 1");
    }

    [TestMethod]
    public async Task Tls13ConnectAsync_ServerSendsFatalAlert_ReportsTheAlertAfterTheClientHello()
    {
        List<ObservedMessage> observed = [];
        Diagnostics.Arrange("server", "plaintext fatal handshake_failure alert (2, 40) after the ClientHello");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Tls13PipeDriver.Start(settings: Tls13PipeDriver.DefaultSettings with { HandshakeMessageObserver = Record(observed) });
        await server.ReceiveClientHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 40]);

        Tls13ConnectResult result = await pending;

        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, result.Failure!.Alert);
        AssertAlertObservedLast(observed, "Write Handshake 1");
    }

    [TestMethod]
    public async Task Tls13ConnectAsync_ServerSendsProtectedAlert_ReportsTheAlertAfterTheServerHello()
    {
        List<ObservedMessage> observed = [];
        Diagnostics.Arrange("server", "ServerHello, then protected fatal internal_error alert (2, 80)");
        (Task<Tls13ConnectResult> pending, Tls13RecordTestServer server, _) = Tls13PipeDriver.Start(settings: Tls13PipeDriver.DefaultSettings with { HandshakeMessageObserver = Record(observed) });
        await server.SendServerHelloAsync();
        await server.SendAsync(TlsContentType.Alert, [2, 80]);

        Tls13ConnectResult result = await pending;

        Assert.AreEqual(TlsAlertDescription.InternalError, result.Failure!.Alert);
        AssertAlertObservedLast(observed, "Write Handshake 1", "Read Handshake 2");
        CollectionAssert.AreEqual(new byte[] { 2, 80 }, observed[^1].Bytes);
    }

    private void AssertAlertObservedLast(List<ObservedMessage> observed, params string[] expectedBefore)
    {
        string[] actual = [.. observed.Select(message => message.Describe().Split(" 0x")[0])];
        Diagnostics.Act("observed", string.Join("; ", actual));
        CollectionAssert.AreEqual((string[])[.. expectedBefore, "Read Alert 2"], actual);
    }

    private static TlsHandshakeMessageObserver Record(List<ObservedMessage> observed) =>
        (direction, contentType, recordVersion, message) => observed.Add(new ObservedMessage(direction, contentType, recordVersion, message.ToArray()));

    // Each handshake message is whole (its header's length is the rest of its bytes) and
    // each change_cipher_spec is the one byte 1; then the order, types and versions are pinned.
    private void AssertObserved(string[] expected, List<ObservedMessage> observed)
    {
        string[] actual = [.. observed.Select(message => message.Describe())];
        Diagnostics.Act("observed", string.Join("; ", actual));
        Diagnostics.Assert("observed", string.Join("; ", expected), string.Join("; ", actual));
        CollectionAssert.AreEqual(expected, actual);
        AssertWhole(observed);
    }

    private static void AssertWhole(List<ObservedMessage> observed)
    {
        foreach (ObservedMessage message in observed)
        {
            int expectedLength = message.ContentType == TlsContentType.Handshake ? 4 + (int)(BinaryPrimitives.ReadUInt32BigEndian(message.Bytes) & 0xFFFFFF) : 1;
            Assert.HasCount(expectedLength, message.Bytes, message.Describe());
        }
    }

    private sealed record ObservedMessage(TlsTrafficDirection Direction, TlsContentType ContentType, ushort RecordVersion, byte[] Bytes)
    {
        public string Describe() => $"{Direction} {ContentType} {Bytes[0]} 0x{RecordVersion:x4}";
    }
}
