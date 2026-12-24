using Curl.Testing;
using static Curl.Tls.Tls13PipeDriver;

namespace Curl.Tls;

/// <summary>
/// Drives a connected <see cref="Tls13ClientStream" /> against a server that asks for things while it reads nothing,
/// or sends more than it needs to: a read never waits for a write, and what the server repeats does not pile up.
/// </summary>
[TestClass]
public sealed class Tls13ClientStreamUnhelpfulServerTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task KeyUpdateRequest_WhileAWriteIsHeldUp_DoesNotHoldUpTheRead()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        HeldUpTransport transport = new(clientEnd);
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));
        await using Tls13ClientStream stream = await ConnectOverAsync(transport, server);
        transport.HoldWrites();
        Task upload = stream.WriteAsync(new byte[1000]).AsTask();

        await server.SendKeyUpdateAsync(requestUpdate: true);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        byte[] read = await ReadAsync(stream, 5).WaitAsync(Patience);
        transport.ReleaseWrites();
        await upload;

        Diagnostics.Bytes("read while the upload waited", read);
        CollectionAssert.AreEqual("after"u8.ToArray(), read);
    }

    [TestMethod]
    public async Task KeyUpdateRequest_OnceTheServerTakesNoMoreWrites_LeavesWhatItSentReadable()
    {
        (Stream clientEnd, Stream serverEnd) = InMemoryPipe.Create();
        WriteFailingTransport transport = new(clientEnd);
        Tls13RecordTestServer server = new(serverEnd, new Tls13TestServer(TestServerCredential.Ed25519()));
        await using Tls13ClientStream stream = await ConnectOverAsync(transport, server);
        transport.FailWrites = true;

        await server.SendKeyUpdateAsync(requestUpdate: true);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        byte[] read = await ReadAsync(stream, 5).WaitAsync(Patience);

        Diagnostics.Bytes("read after the server closed", read);
        CollectionAssert.AreEqual("after"u8.ToArray(), read);
    }

    [TestMethod]
    public async Task KeyUpdateRequests_BeforeAWrite_AreAnsweredOnce()
    {
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectAsync();
        await using Tls13ClientStream stream = client;

        await server.SendKeyUpdateAsync(requestUpdate: true);
        await server.SendKeyUpdateAsync(requestUpdate: true);
        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        _ = await ReadAsync(stream, 5).WaitAsync(Patience);
        await stream.WriteAsync("one"u8.ToArray());
        await stream.WriteAsync("two"u8.ToArray());
        Tls13RecordContent answer = (await server.ReceiveAsync())!;
        server.UpdateReadKeys();
        byte[] written = await server.ReceiveApplicationDataAsync(6);

        Diagnostics.Bytes("the one answer", answer.Content);
        CollectionAssert.AreEqual(new byte[] { 24, 0, 0, 1, 0 }, answer.Content);
        CollectionAssert.AreEqual("onetwo"u8.ToArray(), written);
    }

    [TestMethod]
    public async Task NewSessionTickets_WithoutEnd_AreNotAllKept()
    {
        const int Sent = 1000;
        (Tls13ClientStream client, Tls13RecordTestServer server, _) = await ConnectAsync(
            testServer: new Tls13TestServer(TestServerCredential.Ed25519()) { Tickets = new Tls13TestTicketCache() });
        await using Tls13ClientStream stream = client;

        for (int count = 0; count < Sent; count++)
        {
            await server.SendNewSessionTicketAsync();
        }

        await server.SendAsync(TlsContentType.ApplicationData, "after"u8.ToArray());
        _ = await ReadAsync(stream, 5).WaitAsync(Patience);

        Diagnostics.Act("tickets kept", stream.Handshake.ReceivedTickets.Count);
        Assert.HasCount(Tls13ClientHandshake.MaximumTicketsKept, stream.Handshake.ReceivedTickets);
        Assert.HasCount(Tls13ClientHandshake.MaximumTicketsKept, stream.Handshake.ReceivedSessions);
        CollectionAssert.AreEqual(stream.Handshake.ReceivedTickets[^1].Ticket, stream.Handshake.ReceivedSessions[^1].Ticket);
        Assert.AreEqual(Sent, stream.Handshake.ReceivedTicketCount);
    }

    private static async Task<Tls13ClientStream> ConnectOverAsync(Stream transport, Tls13RecordTestServer server)
    {
        Task serverHandshake = server.HandshakeAsync();
        Tls13ConnectResult result = await Tls13ClientConnection.ConnectAsync(
            transport, DefaultSettings, SystemTlsRandomSource.Instance, new RecordingCertificateVerifier(), CancellationToken.None);
        await serverHandshake;
        Assert.IsNull(result.Failure);
        return result.Stream!;
    }

    /// <summary>A transport whose writes can be made to wait, as a socket's do once the server reads nothing.</summary>
    private sealed class HeldUpTransport(Stream inner) : Stream
    {
        private TaskCompletionSource released = CompletedSource();

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public void HoldWrites() => released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void ReleaseWrites() => released.SetResult();

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.ReadAsync(buffer, cancellationToken);

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await released.Task.WaitAsync(cancellationToken);
            await inner.WriteAsync(buffer, cancellationToken);
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            inner.Dispose();
            base.Dispose(disposing);
        }

        private static TaskCompletionSource CompletedSource()
        {
            TaskCompletionSource source = new();
            source.SetResult();
            return source;
        }
    }
}
