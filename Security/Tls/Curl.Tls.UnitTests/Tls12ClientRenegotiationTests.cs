using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using Curl.Testing;
using static Curl.Tls.Tls12PipeDriver;

namespace Curl.Tls;

/// <summary>
/// Drives a connected <see cref="Tls12ClientStream" /> through renegotiations the in-memory server asks for with a
/// HelloRequest, as a server does that wants the client certificate for one path only (BL-7070, ADR-1760).
/// </summary>
[TestClass]
public sealed class Tls12ClientRenegotiationTests
{
    private static readonly byte[] HelloRequest = new HandshakeMessage(HandshakeType.HelloRequest, []).Encode();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc02b)]
    [DataRow(TlsProtocolVersion.Tls11, (ushort)0xc009)]
    public async Task HelloRequest_ServerThenAsksForTheCertificate_SendsItAndReturnsTheDataThatFollows(TlsProtocolVersion version, int cipherSuite)
    {
        TestServerCredential certificate = Ecdsa();
        Tls12TestServer testServer = new(Ecdsa()) { Version = version, CipherSuite = (ushort)cipherSuite, ClientCertificateSchemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256] };
        Tls12ClientSettings settings = DefaultSettings with
        {
            ApplicationProtocols = ["http/1.1"],
            CipherSuites = [.. DefaultSettings.CipherSuites, Tls12CipherSuite.EmptyRenegotiationInfoScsv],
            ClientCertificate = new TlsClientCertificate([certificate.Certificate], certificate.SigningKey),
        };
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync(testServer, settings);
        await using Tls12ClientStream stream = client;
        Tls12ClientHandshake first = stream.Handshake;
        ClientHello firstHello = testServer.Hello;
        int certificatesBefore = testServer.ClientCertificates.Count;
        testServer.RequestClientCertificate = true;
        testServer.RefuseResumption = true;
        Diagnostics.Arrange("server", $"{version}, asks for the certificate in the renegotiation only");

        Task<byte[]> read = ReadAsync(stream, 5);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.HandshakeAsync();
        await server.SendAsync(TlsContentType.ApplicationData, "hello"u8.ToArray());
        byte[] data = await read;
        await stream.WriteAsync("next"u8.ToArray());
        byte[] written = await server.ReceiveApplicationDataAsync(4);
        Diagnostics.Act("client certificates before and after", $"{certificatesBefore}, {testServer.ClientCertificates.Count}");

        CollectionAssert.AreEqual("hello"u8.ToArray(), data);
        CollectionAssert.AreEqual("next"u8.ToArray(), written);
        Assert.AreEqual(0, certificatesBefore);
        CollectionAssert.AreEqual(certificate.Certificate, Assert.ContainsSingle(testServer.ClientCertificates));
        Assert.AreNotSame(first, stream.Handshake);
        Assert.IsTrue(stream.Handshake.ClientCertificateSent);
        CollectionAssert.AreEqual(first.Session!.SessionId, testServer.Hello.LegacySessionId);
        CollectionAssert.AreEqual(
            firstHello.CipherSuites.Where(code => code != Tls12CipherSuite.EmptyRenegotiationInfoScsv).ToArray(), testServer.Hello.CipherSuites.ToArray());
        CollectionAssert.AreEqual(
            firstHello.Extensions.Select(extension => extension.Type).Where(type => type != TlsExtensionType.ApplicationLayerProtocolNegotiation).ToArray(),
            testServer.Hello.Extensions.Select(extension => extension.Type).ToArray());
    }

    [TestMethod]
    public async Task HelloRequest_ServerResumesTheSession_FinishesTheAbbreviatedHandshake()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;

        for (int round = 0; round < 2; round++)
        {
            Task<byte[]> read = ReadAsync(stream, 1);
            await server.SendAsync(TlsContentType.Handshake, HelloRequest);
            await server.HandshakeAsync();
            await server.SendAsync(TlsContentType.ApplicationData, [(byte)round]);
            CollectionAssert.AreEqual(new[] { (byte)round }, await read);
        }

        Diagnostics.Act("resumed", stream.Handshake.IsResumed);
        Assert.IsTrue(stream.Handshake.IsResumed);
    }

    [TestMethod]
    public async Task HelloRequest_WithApplicationDataBeforeTheServerHello_KeepsAllOfItInOrder()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;

        Task<byte[]> read = ReadAsync(stream, 6);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.ApplicationData, "ab"u8.ToArray());
        await server.SendAsync(TlsContentType.ApplicationData, "cd"u8.ToArray());
        await server.HandshakeAsync();
        await server.SendAsync(TlsContentType.ApplicationData, "ef"u8.ToArray());

        byte[] data = await read;
        Diagnostics.Diff("data", "abcdef"u8, data);
        CollectionAssert.AreEqual("abcdef"u8.ToArray(), data);
    }

    [TestMethod]
    [DataRow(2, DisplayName = "half of one")]
    [DataRow(6, DisplayName = "one and a half")]
    public async Task HelloRequest_WithTheRestInAnotherRecord_RenegotiatesOnce(int bytesInTheFirstRecord)
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;

        Task<byte[]> read = ReadAsync(stream, 1);
        await server.SendAsync(TlsContentType.Handshake, new byte[bytesInTheFirstRecord]);
        await server.SendAsync(TlsContentType.Handshake, [0, 0]);
        await server.HandshakeAsync();
        await server.SendAsync(TlsContentType.ApplicationData, "x"u8.ToArray());

        CollectionAssert.AreEqual("x"u8.ToArray(), await read);
    }

    [TestMethod]
    public async Task HelloRequest_AfterCloseNotifyIsSent_IsIgnored()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;
        Tls12ClientHandshake first = stream.Handshake;
        await stream.ShutdownAsync();

        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.ApplicationData, "x"u8.ToArray());

        CollectionAssert.AreEqual("x"u8.ToArray(), await ReadAsync(stream, 1));
        Assert.AreSame(first, stream.Handshake);
    }

    [TestMethod]
    public async Task WriteAsync_WhileARenegotiationRuns_WaitsAndGoesOutUnderTheNewKeys()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;
        Task<byte[]> read = ReadAsync(stream, 1);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        List<Tls12OutgoingMessage> answer = await server.AnswerClientHelloAsync();

        Task write = stream.WriteAsync("late"u8.ToArray()).AsTask();
        bool wroteDuringTheHandshake = write.IsCompleted;
        await server.FinishHandshakeAsync(answer);
        await write;
        byte[] written = await server.ReceiveApplicationDataAsync(4);
        await server.SendAsync(TlsContentType.ApplicationData, "x"u8.ToArray());
        await read;

        Assert.IsFalse(wroteDuringTheHandshake);
        CollectionAssert.AreEqual("late"u8.ToArray(), written);
    }

    [TestMethod]
    public async Task HelloRequest_TransportThenEnds_EndsTheStreamWithoutCloseNotify()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, Stream serverEnd) = await ConnectAsync();
        await using Tls12ClientStream stream = client;
        Tls12ClientHandshake first = stream.Handshake;
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await serverEnd.DisposeAsync();

        Assert.AreEqual(0, await stream.ReadAsync(new byte[1]));
        Assert.IsFalse(stream.CloseNotifyReceived);
        Assert.AreSame(first, stream.Handshake);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "renegotiation_info of another connection")]
    [DataRow(true, DisplayName = "extended_master_secret dropped")]
    public async Task HelloRequest_ServerHelloDoesNotFitTheConnection_FailsWithOneHandshakeFailureAlert(bool dropsExtendedMasterSecret)
    {
        Tls12TestServer testServer = new(Ecdsa());
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync(testServer);
        Tls12ClientStream stream = client;
        testServer.RefuseResumption = true;
        testServer.EchoExtendedMasterSecret = !dropsExtendedMasterSecret;
        testServer.RenegotiationInfo = dropsExtendedMasterSecret ? null : new byte[24];

        Task<byte[]> read = ReadAsync(stream, 1);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendFlightAsync(await server.AnswerClientHelloAsync());
        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(() => read);
        TlsAlertDescription sent = await ReceiveFatalAlertAsync(server);
        TlsAlertException write = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await stream.WriteAsync(new byte[1]));
        await stream.DisposeAsync();

        Diagnostics.Act("failure", $"{failure.Alert}, sent {sent}");
        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, failure.Alert);
        Assert.IsFalse(failure.IsFromServer);
        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, sent);
        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, write.Alert);
        Assert.IsNull(await server.ReceiveAsync());
    }

    [TestMethod]
    public async Task HelloRequest_ServerRefusesTheRenegotiationWithAnAlert_FailsTheReadWithItAndLeavesTheAlertToTheReader()
    {
        List<TlsContentType> observed = [];
        Tls12ClientSettings settings = DefaultSettings with { HandshakeMessageObserver = (_, contentType, _, _) => observed.Add(contentType) };
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync(settings: settings);
        await using Tls12ClientStream stream = client;
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.Alert, [2, 48]);

        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(() => ReadAsync(stream, 1));

        Assert.AreEqual(TlsAlertDescription.UnknownCa, failure.Alert);
        Assert.IsTrue(failure.IsFromServer);

        // Whoever reads the stream traces the alert the read fails with, so the observer must not be told it too.
        Assert.DoesNotContain(TlsContentType.Alert, observed);
    }

    [TestMethod]
    public async Task HelloRequest_ServerThenSendsCloseNotify_EndsTheStreamAsClosed()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync();
        await using Tls12ClientStream stream = client;
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.Alert, [1, 0]);

        Assert.AreEqual(0, await stream.ReadAsync(new byte[1]));
        Assert.IsTrue(stream.CloseNotifyReceived);
    }

    [TestMethod]
    public async Task HelloRequest_ApplicationDataAfterTheServerHello_IsUnexpected()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync(new Tls12TestServer(Ecdsa()) { RefuseResumption = true });
        await using Tls12ClientStream stream = client;
        Task<byte[]> read = ReadAsync(stream, 1);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendFlightAsync((await server.AnswerClientHelloAsync()).Take(1));
        await server.SendAsync(TlsContentType.ApplicationData, "x"u8.ToArray());

        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(() => read);

        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, failure.Alert);
        Assert.AreEqual(TlsAlertDescription.UnexpectedMessage, await ReceiveFatalAlertAsync(server));
    }

    [TestMethod]
    public async Task HelloRequest_WithAnObserver_TellsItEveryMessageOfTheRenegotiation()
    {
        List<string> observed = [];
        Tls12ClientSettings settings = DefaultSettings with
        {
            HandshakeMessageObserver = (direction, contentType, version, message) => observed.Add($"{direction} {contentType} {version:x4} {message[0]}"),
        };
        (Tls12ClientStream client, Tls12RecordTestServer server, _) = await ConnectAsync(settings: settings);
        await using Tls12ClientStream stream = client;
        observed.Clear();

        Task<byte[]> read = ReadAsync(stream, 1);
        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.HandshakeAsync();
        await server.SendAsync(TlsContentType.ApplicationData, "x"u8.ToArray());
        await read;

        Diagnostics.Act("observed", string.Join(" | ", observed));
        string[] expected =
        [
            "Read Handshake 0303 0", "Write Handshake 0301 1", "Read Handshake 0303 2", "Read ChangeCipherSpec 0303 1",
            "Read Handshake 0303 20", "Write ChangeCipherSpec 0303 1", "Write Handshake 0303 20",
        ];
        CollectionAssert.AreEqual(expected, observed);
    }

    [TestMethod]
    [DataRow(TlsProtocolVersion.Tls12, (ushort)0xc02b)]
    [DataRow(TlsProtocolVersion.Tls10, (ushort)0xc009)]
    public void CreateRenegotiation_ServerChoosesAnotherVersion_FailsWithProtocolVersion(TlsProtocolVersion chosen, int cipherSuite)
    {
        Tls12TestServer first = new(Ecdsa()) { Version = TlsProtocolVersion.Tls11, CipherSuite = 0xc009 };
        Tls12ClientHandshake completed = new(DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier());
        Tls12HandshakeOutput flight = Receive(completed, first.Answer(completed.Start().MessagesToSend[0].Bytes));
        Receive(completed, first.ReceiveClientFlight(flight.MessagesToSend));
        Assert.IsTrue(completed.IsComplete);
        Tls12ClientHandshake renegotiation = completed.CreateRenegotiation();
        byte[] serverHello = new ServerHello((ushort)chosen, new byte[32], [], (ushort)cipherSuite, 0, []).Encode();

        renegotiation.Start();
        Tls12HandshakeOutput output = renegotiation.ReceiveHandshake(serverHello);

        Assert.AreEqual(TlsAlertDescription.ProtocolVersion, output.Failure!.Alert);
    }

    // RFC 5746 section 3.5: both sides' verify data, whole and unchanged. Each fault leaves all other bytes right.
    [TestMethod]
    [DataRow(24, -1, false, DisplayName = "the right 24 bytes")]
    [DataRow(24, 0, true, DisplayName = "the first byte of the client's verify data wrong")]
    [DataRow(24, 11, true, DisplayName = "the last byte of the client's verify data wrong")]
    [DataRow(24, 12, true, DisplayName = "the first byte of the server's verify data wrong")]
    [DataRow(24, 23, true, DisplayName = "the last byte of the server's verify data wrong")]
    [DataRow(12, -1, true, DisplayName = "the client's verify data alone")]
    [DataRow(23, -1, true, DisplayName = "one byte missing")]
    [DataRow(25, -1, true, DisplayName = "one byte too many")]
    [DataRow(0, -1, true, DisplayName = "empty")]
    public void CreateRenegotiation_ServerSendsThisVerifyData_IsRefusedUnlessItIsTheConnections(int length, int wrongByte, bool isRefused)
    {
        Tls12TestServer server = new(Ecdsa()) { RefuseResumption = true };
        Tls12ClientHandshake completed = new(DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier());
        Tls12HandshakeOutput flight = Receive(completed, server.Answer(completed.Start().MessagesToSend[0].Bytes));
        Receive(completed, server.ReceiveClientFlight(flight.MessagesToSend));
        byte[] verifyData = [.. completed.ClientVerifyData, .. completed.ServerVerifyData];
        Array.Resize(ref verifyData, length);
        if (wrongByte >= 0)
        {
            verifyData[wrongByte] ^= 1;
        }

        server.RenegotiationInfo = verifyData;
        Tls12ClientHandshake renegotiation = completed.CreateRenegotiation();
        byte[] serverHello = server.Answer(renegotiation.Start().MessagesToSend[0].Bytes)[0].Bytes;

        Tls12HandshakeOutput output = renegotiation.ReceiveHandshake(serverHello);

        Diagnostics.Act("alert", output.Failure?.Alert);
        Assert.AreEqual(isRefused ? TlsAlertDescription.HandshakeFailure : null, output.Failure?.Alert);
    }

    // How long a comparison takes shows in no result, so the compiled method is read for the call it makes.
    [TestMethod]
    public void CheckRenegotiationInfo_ComparesTheVerifyDataInFixedTime()
    {
        MethodInfo check = typeof(Tls12ClientHandshake).GetMethod("CheckRenegotiationInfo", BindingFlags.Instance | BindingFlags.NonPublic)!;

        string[] called = [.. MethodsCalledBy(check).Select(method => $"{method.DeclaringType!.Name}.{method.Name}")];

        Diagnostics.Act("called methods", string.Join(", ", called));
        Assert.Contains("CryptographicOperations.FixedTimeEquals", called);
        Assert.DoesNotContain("MemoryExtensions.SequenceEqual", called);
    }

    // SSL_OP_LEGACY_SERVER_CONNECT covers a connection's first handshake alone.
    [TestMethod]
    public void CreateRenegotiation_ServerWithoutRenegotiationInfo_IsRefusedWhereLegacyServersAreAccepted()
    {
        Tls12TestServer server = new(Ecdsa()) { SendRenegotiationInfo = false };
        Tls12ClientHandshake completed = new(DefaultSettings with { AcceptsServerWithoutRenegotiationInfo = true }, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier());
        Tls12HandshakeOutput flight = Receive(completed, server.Answer(completed.Start().MessagesToSend[0].Bytes));
        Receive(completed, server.ReceiveClientFlight(flight.MessagesToSend));
        Assert.IsTrue(completed.IsComplete);
        Tls12ClientHandshake renegotiation = completed.CreateRenegotiation();
        Tls12TestServer again = new(Ecdsa()) { SendRenegotiationInfo = false };

        Tls12HandshakeOutput output = Receive(renegotiation, again.Answer(renegotiation.Start().MessagesToSend[0].Bytes));

        Assert.AreEqual(TlsAlertDescription.HandshakeFailure, renegotiation.Failure!.Alert);
    }

    private static Tls12HandshakeOutput Receive(Tls12ClientHandshake client, List<Tls12OutgoingMessage> flight)
    {
        Tls12HandshakeOutput output = null!;
        foreach (Tls12OutgoingMessage message in flight)
        {
            output = message.ContentType == TlsContentType.ChangeCipherSpec ? client.ReceiveChangeCipherSpec(message.Bytes) : client.ReceiveHandshake(message.Bytes);
        }

        return output;
    }

    // A call instruction is the byte 0x28 and the called method's token. A 0x28 inside another operand gives a token of no method.
    private static IEnumerable<MethodBase> MethodsCalledBy(MethodInfo method)
    {
        byte[] instructions = method.GetMethodBody()!.GetILAsByteArray()!;
        for (int i = 0; i + 4 < instructions.Length; i++)
        {
            if (instructions[i] == 0x28 && MethodOf(method.Module, BinaryPrimitives.ReadInt32LittleEndian(instructions.AsSpan(i + 1))) is { } called)
            {
                yield return called;
            }
        }
    }

    private static MethodBase? MethodOf(Module module, int token)
    {
        try
        {
            return module.ResolveMethod(token);
        }
        catch (Exception exception) when (exception is ArgumentException or BadImageFormatException)
        {
            return null;
        }
    }

    private static TestServerCredential Ecdsa() => TestServerCredential.Ecdsa(ECCurve.NamedCurves.nistP256, TlsSignatureScheme.EcdsaSecp256r1Sha256);

    private static async Task<byte[]> ReadAsync(Tls12ClientStream stream, int length)
    {
        byte[] data = new byte[length];
        await stream.ReadExactlyAsync(data);
        return data;
    }
}
