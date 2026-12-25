using Curl.Testing;
using static Curl.Tls.Tls12PipeDriver;

namespace Curl.Tls;

/// <summary>
/// Drives a connected <see cref="Tls12ClientStream" /> whose write is held up because the server reads nothing: what the server
/// sends meanwhile still reaches the reader, as OpenSSL's <c>SSL_read</c> gives it (measured with curl 8.24.0, BL-7325).
/// </summary>
[TestClass]
public sealed class Tls12ClientStreamHeldUpWriteTests
{
    private static readonly byte[] HelloRequest = [0, 0, 0, 0];
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task BadRecord_WhileAWriteIsHeldUp_FailsTheReadWithoutSendingTheAlert()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, HeldUpTransport transport, Stream serverEnd) = await ConnectHeldUpAsync();
        await using Tls12ClientStream stream = client;
        Task upload = stream.WriteAsync(new byte[1000]).AsTask();

        await serverEnd.WriteAsync((byte[])[23, 3, 3, 0, 32, .. new byte[32]]);
        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(() => ReadAsync(stream, 1).WaitAsync(Patience));
        transport.ReleaseWrites();
        await upload;
        byte[] uploaded = await server.ReceiveApplicationDataAsync(1000);

        Diagnostics.Act("alert", failure.Alert);
        Assert.AreEqual(TlsAlertDescription.BadRecordMac, failure.Alert);
        Assert.HasCount(1000, uploaded);
    }

    [TestMethod]
    public async Task HelloRequest_WhileAWriteIsHeldUp_LeavesTheResponseReadableAndRenegotiatesOnceItEnds()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, HeldUpTransport transport, _) = await ConnectHeldUpAsync();
        await using Tls12ClientStream stream = client;
        Tls12ClientHandshake first = stream.Handshake;
        Task upload = stream.WriteAsync("upload"u8.ToArray()).AsTask();

        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.ApplicationData, "413"u8.ToArray());
        byte[] response = await ReadAsync(stream, 3).WaitAsync(Patience);
        Task<byte[]> next = ReadAsync(stream, 5);
        transport.ReleaseWrites();
        await upload;
        byte[] uploaded = await server.ReceiveApplicationDataAsync(6);
        await server.HandshakeAsync().WaitAsync(Patience);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        byte[] after = await next.WaitAsync(Patience);
        await stream.WriteAsync("next"u8.ToArray());
        byte[] written = await server.ReceiveApplicationDataAsync(4);

        Diagnostics.Bytes("read while the upload waited", response);
        CollectionAssert.AreEqual("413"u8.ToArray(), response);
        CollectionAssert.AreEqual("upload"u8.ToArray(), uploaded);
        CollectionAssert.AreEqual("after"u8.ToArray(), after);
        CollectionAssert.AreEqual("next"u8.ToArray(), written);
        Assert.AreNotSame(first, stream.Handshake);
    }

    [TestMethod]
    public async Task HelloRequestThenAlert_WhileAWriteIsHeldUp_FailsTheReadWithTheAlert()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _, _) = await ConnectHeldUpAsync();
        await using Tls12ClientStream stream = client;
        _ = stream.WriteAsync(new byte[1000]).AsTask();

        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        await server.SendAsync(TlsContentType.Alert, [2, 80]);
        TlsAlertException failure = await Assert.ThrowsExactlyAsync<TlsAlertException>(() => ReadAsync(stream, 1).WaitAsync(Patience));

        Assert.AreEqual(TlsAlertDescription.InternalError, failure.Alert);
        Assert.IsTrue(failure.IsFromServer);
    }

    [TestMethod]
    public async Task HelloRequest_ReadCancelledWhileAWriteIsHeldUp_EndsTheReadAndTheNextGoesOn()
    {
        (Tls12ClientStream client, Tls12RecordTestServer server, _, _) = await ConnectHeldUpAsync();
        await using Tls12ClientStream stream = client;
        _ = stream.WriteAsync(new byte[1000]).AsTask();
        using CancellationTokenSource cancellation = new();

        await server.SendAsync(TlsContentType.Handshake, HelloRequest);
        Task<int> read = stream.ReadAsync(new byte[1], cancellation.Token).AsTask();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => read.WaitAsync(Patience));
        await server.SendAsync(TlsContentType.ApplicationData, "413"u8.ToArray());
        byte[] response = await ReadAsync(stream, 3).WaitAsync(Patience);

        CollectionAssert.AreEqual("413"u8.ToArray(), response);
    }

    private static async Task<(Tls12ClientStream Client, Tls12RecordTestServer Server, HeldUpTransport Transport, Stream ServerEnd)> ConnectHeldUpAsync()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        HeldUpTransport transport = new(clientEnd);
        Tls12RecordTestServer server = new(serverEnd, new Tls12TestServer(TestServerCredential.Ed25519()));
        Task<Tls12ConnectResult> connecting = Tls12ClientConnection.ConnectAsync(
            transport, DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await server.HandshakeAsync();
        Tls12ConnectResult result = await connecting;
        Assert.IsNull(result.Failure);
        transport.HoldWrites();
        return (result.Stream!, server, transport, serverEnd);
    }

    private static async Task<byte[]> ReadAsync(Tls12ClientStream stream, int length)
    {
        byte[] read = new byte[length];
        await stream.ReadExactlyAsync(read);
        return read;
    }
}
