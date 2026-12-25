using Curl.Testing;

namespace Curl.Tls;

/// <summary>
/// Cancels a read while it answers the server - a CertificateRequest after a TLS 1.3 handshake, a TLS 1.2 renegotiation, the
/// alert of a refused record - and checks that the answer still goes out whole and the next read goes on (BL-7353).
/// </summary>
[TestClass]
public sealed class CancelledRecordAnswerTests
{
    private static readonly byte[] HelloRequest = [0, 0, 0, 0];

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task Tls13_ReadCancelledWhileItAnswersACertificateRequest_SendsTheWholeAnswerAndReadsOn()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        HeldUpTransport transport = new(clientEnd);
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));
        await using Tls13ClientStream stream = await ConnectTls13Async(transport, server);
        transport.HoldWrites();

        byte[] first = await server.SendCertificateRequestAsync([1]);
        byte[] second = await server.SendCertificateRequestAsync([2]);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        await AssertCancelledAsync(stream);
        await AssertCancelledAsync(stream);
        transport.ReleaseWrites();
        byte[] after = new byte[5];
        await stream.ReadExactlyAsync(after);
        await server.ReceiveCertificateRequestAnswerAsync(first, [1]);
        await server.ReceiveCertificateRequestAnswerAsync(second, [2]);

        Diagnostics.Bytes("after", after);
        CollectionAssert.AreEqual("after"u8.ToArray(), after);
    }

    [TestMethod]
    public async Task Tls13_ReadCancelledWhileItSendsTheAlertOfARefusedRecord_LeavesTheRefusalToTheNextRead()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        HeldUpTransport transport = new(clientEnd);
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));
        await using Tls13ClientStream stream = await ConnectTls13Async(transport, server);
        transport.HoldWrites();

        await serverEnd.WriteAsync((byte[])[23, 3, 3, 0, 32, .. new byte[32]]);
        await AssertCancelledAsync(stream);
        transport.ReleaseWrites();
        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(async () => await stream.ReadExactlyAsync(new byte[1]));
        TlsAlertDescription received = await Tls13PipeDriver.ReceiveFatalAlertAsync(server);

        Assert.AreEqual(TlsAlertDescription.BadRecordMac, failure.Alert);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, received);
    }

    [TestMethod]
    public async Task Tls12_ReadCancelledDuringARenegotiation_IsFollowedByAReadThatFinishesIt()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        Tls12RecordTestServer server = new(serverEnd, new Tls12TestServer(TestServerCredential.Ed25519()));
        Task<Tls12ConnectResult> connecting = Tls12ClientConnection.ConnectAsync(
            clientEnd, Tls12PipeDriver.DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await server.HandshakeAsync();
        await using Tls12ClientStream stream = (await connecting).Stream!;
        Tls12ClientHandshake first = stream.Handshake;

        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await AssertCancelledAsync(stream);
        await server.HandshakeAsync();
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        byte[] after = new byte[5];
        await stream.ReadExactlyAsync(after);
        await stream.WriteAsync("next"u8.ToArray());
        byte[] written = await server.ReceiveApplicationDataAsync(4);

        Diagnostics.Bytes("after", after);
        CollectionAssert.AreEqual("after"u8.ToArray(), after);
        CollectionAssert.AreEqual("next"u8.ToArray(), written);
        Assert.AreNotSame(first, stream.Handshake);
    }

    private static async Task<Tls13ClientStream> ConnectTls13Async(Stream transport, Tls13RecordTestServer server)
    {
        Tls13ClientSettings settings = Tls13PipeDriver.DefaultSettings with
        {
            ExtensionOrder = [.. Tls13ClientSettings.DefaultExtensionOrder, TlsExtensionType.PostHandshakeAuth],
        };
        Task serverHandshake = server.HandshakeAsync();
        Tls13ConnectResult result = await Tls13ClientConnection.ConnectAsync(
            transport, settings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await serverHandshake;
        return result.Stream!;
    }

    private static async Task AssertCancelledAsync(Stream stream)
    {
        using CancellationTokenSource cancelling = new();
        Task<int> read = stream.ReadAsync(new byte[100], cancelling.Token).AsTask();
        Assert.IsFalse(read.IsCompleted);
        await cancelling.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => read);
    }
}
