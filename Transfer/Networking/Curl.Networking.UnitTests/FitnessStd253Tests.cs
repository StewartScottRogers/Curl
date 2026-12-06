using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-253 (BL-6440): a TLS 1.3 server that refuses the client certificate sends its alert and resets the
/// socket at once, as a Python <c>ssl</c> server does. curl 8.23.0 (Schannel) under <c>-k</c> is already
/// reading, so it reads the alert and prints its status (<c>SEC_E_ILLEGAL_MESSAGE</c> from an OpenSSL server);
/// verifying the server it reads later, the reset has discarded the alert, and it prints
/// <c>Recv failure: Connection was aborted</c>. Curl follows that real read outcome: under <c>-k</c> its
/// transport posts a read the moment the handshake's last flight is sent, so the alert is read before the
/// reset can discard it, as Windows discards received bytes no read has taken when a reset arrives.
/// </summary>
[TestClass]
public sealed class FitnessStd253Tests
{
    private static readonly byte[] Alert = [0x17, 0x03, 0x03, 0x00, 0x13, 1, 2, 3];

    [TestMethod]
    public async Task ReadAsync_ReadAheadStartedBeforeTheAlertAndReset_ReadsTheAlertThenTheReset()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        stream.StartReadAhead();

        connection.Deliver(Alert);
        connection.Reset();
        var buffer = new byte[64];
        var read = await stream.ReadAsync(buffer);

        CollectionAssert.AreEqual(Alert, buffer[..read]);
        var failure = await Assert.ThrowsAsync<IOException>(() => stream.ReadAsync(buffer).AsTask());
        Assert.AreEqual(SocketError.ConnectionAborted, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_NoReadAheadAndTheResetCameBeforeTheRead_LosesTheAlertToTheReset()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);

        connection.Deliver(Alert);
        connection.Reset();

        var failure = await Assert.ThrowsAsync<IOException>(() => stream.ReadAsync(new byte[64]).AsTask());
        Assert.AreEqual(SocketError.ConnectionAborted, ((SocketException)failure.InnerException!).SocketErrorCode);
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadReadMoreThanTheCallerAsks_ServesTheRestToLaterReadsInOrder()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();

        await server.WriteAsync(new byte[] { 1, 2, 3 });
        var first = new byte[2];
        var firstRead = await stream.ReadAsync(first);
        var second = new byte[2];
        var secondRead = await stream.ReadAsync(second);

        CollectionAssert.AreEqual(new byte[] { 1, 2 }, first[..firstRead]);
        CollectionAssert.AreEqual(new byte[] { 3 }, second[..secondRead]);
    }

    [TestMethod]
    public async Task ReadAsync_ReadAheadReachedTheEnd_ReturnsZeroAndMarksTheTransportEnded()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        stream.StartReadAhead();

        await server.DisposeAsync();
        var read = await stream.ReadAsync(new byte[8]);

        Assert.AreEqual(0, read);
        Assert.IsTrue(stream.TransportEnded);
    }

    [TestMethod]
    public async Task ReadAsync_MoreThanTheReadAheadLimitArrives_StopsReadingAheadAndServesEveryByteInOrder()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await using var stream = new ConnectionStream(new StreamConnection(client, null));
        var sent = new byte[ConnectionStream.ReadAheadLimit + 40_000];
        for (var index = 0; index < sent.Length; index++)
        {
            sent[index] = (byte)(index % 251);
        }

        await server.WriteAsync(sent);
        stream.StartReadAhead();
        var received = new byte[sent.Length];
        var total = 0;
        while (total < received.Length)
        {
            total += await stream.ReadAsync(received.AsMemory(total));
        }

        CollectionAssert.AreEqual(sent, received);
    }

    [TestMethod]
    public async Task ReadAheadForRefusalAlert_SchannelInsecureTls13CertificateRequestedOutsideATunnel_StartsTheReadAhead()
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true);

        var started = provider.ReadAheadForRefusalAlert(stream, clientCertificateRequested: true, insideTlsTunnel: false, SslProtocols.Tls13);

        Assert.IsTrue(started);
        Assert.IsTrue(connection.ReadPending);
    }

    [TestMethod]
    [DataRow(false, true, true, false, SslProtocols.Tls13)]
    [DataRow(true, false, true, false, SslProtocols.Tls13)]
    [DataRow(true, true, false, false, SslProtocols.Tls13)]
    [DataRow(true, true, true, true, SslProtocols.Tls13)]
    [DataRow(true, true, true, false, SslProtocols.Tls12)]
    public async Task ReadAheadForRefusalAlert_AnyConditionMissing_PostsNoRead(
        bool matchesSchannelBuild, bool insecure, bool clientCertificateRequested, bool insideTlsTunnel, SslProtocols protocol)
    {
        var connection = new DiscardingOnResetConnection();
        await using var stream = new ConnectionStream(connection);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: insecure), matchesSchannelBuild);

        var started = provider.ReadAheadForRefusalAlert(stream, clientCertificateRequested, insideTlsTunnel, protocol);

        Assert.IsFalse(started);
        Assert.IsFalse(connection.ReadPending);
    }

    /// <summary>
    /// A connection that models Windows' receive: bytes delivered while a read waits complete that read,
    /// bytes delivered with none waiting are held, and a reset discards the held bytes and fails every read.
    /// </summary>
    private sealed class DiscardingOnResetConnection : IConnection
    {
        private readonly Queue<byte[]> _held = new();
        private TaskCompletionSource<byte[]>? _waiting;
        private bool _reset;

        public bool ReadPending => _waiting is not null;

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public void Deliver(byte[] bytes)
        {
            if (_waiting is { } waiting)
            {
                _waiting = null;
                waiting.SetResult(bytes);
                return;
            }

            _held.Enqueue(bytes);
        }

        public void Reset()
        {
            _reset = true;
            _held.Clear();
            var waiting = _waiting;
            _waiting = null;
            waiting?.SetException(Aborted());
        }

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (_reset)
            {
                throw Aborted();
            }

            var bytes = _held.Count > 0 ? _held.Dequeue() : await (_waiting = new TaskCompletionSource<byte[]>()).Task;
            bytes.CopyTo(buffer);
            return bytes.Length;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static IOException Aborted() =>
            new("Unable to read data from the transport connection.", new SocketException((int)SocketError.ConnectionAborted));
    }
}
