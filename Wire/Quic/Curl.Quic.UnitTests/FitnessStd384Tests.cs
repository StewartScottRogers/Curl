using Curl.Protocol.Abstractions;
using Curl.Testing;
using static Curl.Quic.QuicStreamTest;

namespace Curl.Quic;

/// <summary>
/// Fitness finding STD-384 (BL-6571): a server that sends a response's bytes and a RESET_STREAM in the
/// same flush. ngtcp2 hands curl 8.23.0 the bytes that arrived in order before it processes the reset,
/// so curl writes the headers and body it got and then fails with exit 18; Curl dropped them with the
/// reset and failed with exit 95 and nothing written. Bytes still waiting on a gap are dropped, as
/// ngtcp2 drops them.
/// </summary>
[TestClass]
public sealed class FitnessStd384Tests
{
    private const ulong RequestCancelled = 0x10c;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ReadAsync_ResetInTheSamePacketAsTheBytes_GivesTheBytesThenThrowsWithTheCode()
    {
        Diagnostics.Arrange("server packet", "'hello'@0, 'zz'@8 (after a gap), RESET_STREAM 0x10c final size 10");
        (QuicConnection connection, QuicTestLiveChannel channel) = await ConnectAsync();
        await using (connection)
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(TestContext.CancellationToken);
            await stream.WriteAsync("x"u8.ToArray(), endStream: true, TestContext.CancellationToken);
            channel.FromServer(
                new QuicStreamFrame(0, 0, "hello"u8.ToArray(), false),
                new QuicStreamFrame(0, 8, "zz"u8.ToArray(), false),
                new QuicResetStreamFrame(0, RequestCancelled, 10));

            byte[] buffer = new byte[100];
            int read = await stream.ReadAsync(buffer, TestContext.CancellationToken);
            string text = System.Text.Encoding.ASCII.GetString(buffer, 0, read);
            MultiplexedStreamResetException error = await Assert.ThrowsExactlyAsync<MultiplexedStreamResetException>(() => stream.ReadAsync(buffer, TestContext.CancellationToken).AsTask());

            Diagnostics.Act("bytes read before the reset", text);
            Diagnostics.Act("then", error.GetType().Name + ": " + error.Message);
            Diagnostics.Assert("bytes read before the reset", "hello", text);
            Assert.AreEqual("hello", text);
            Diagnostics.Assert("application error code", (long)RequestCancelled, error.ApplicationErrorCode);
            Assert.AreEqual((long)RequestCancelled, error.ApplicationErrorCode);
        }
    }

    [TestMethod]
    public void Receive_ResetAfterBytesAndAGap_KeepsTheInOrderBytesAndCreditsTheRestOnceRead()
    {
        Diagnostics.Arrange("server stream 3", "3 bytes @0, 2 bytes @6, RESET_STREAM final size 10");
        QuicStreamSet set = Set();
        set.Receive(new QuicStreamFrame(3, 0, Bytes(3), false));
        set.Receive(new QuicStreamFrame(3, 6, Bytes(2), false));
        set.Receive(new QuicResetStreamFrame(3, RequestCancelled, 10));
        QuicStream stream = set.AcceptUnidirectional()!;

        Diagnostics.Act("readable length", stream.ReadableLength);
        Diagnostics.Assert("readable length", 3, stream.ReadableLength);
        Assert.AreEqual(3, stream.ReadableLength);
        Assert.IsFalse(stream.IsReadComplete);
        CollectionAssert.AreEqual(Bytes(3), ReadAll(stream));
        Diagnostics.Assert("read complete once read", true, stream.IsReadComplete);
        Assert.IsTrue(stream.IsReadComplete);
        Diagnostics.Assert("released towards MAX_STREAMS", true, stream.IsReleased);
        Assert.IsTrue(stream.IsReleased);
    }

    [TestMethod]
    public void Abort_ResetStreamWithUnreadBytes_DropsThemWithoutStopSending()
    {
        Diagnostics.Arrange("server stream 3", "3 bytes @0, RESET_STREAM final size 3, then aborted with 5");
        QuicStreamSet set = Set();
        set.Receive(new QuicStreamFrame(3, 0, Bytes(3), false));
        set.Receive(new QuicResetStreamFrame(3, RequestCancelled, 3));
        QuicStream stream = set.AcceptUnidirectional()!;

        stream.Abort(5);
        List<QuicFrame> frames = [];
        set.TakeFrames(frames, 1100);

        Diagnostics.Act("frames taken", string.Join("; ", frames));
        Diagnostics.Assert("STOP_SENDING sent", false, frames.OfType<QuicStopSendingFrame>().Any());
        Assert.IsFalse(frames.OfType<QuicStopSendingFrame>().Any());
        Diagnostics.Assert("(readable length, read complete)", (0, true), (stream.ReadableLength, stream.IsReadComplete));
        Assert.AreEqual((0, true), (stream.ReadableLength, stream.IsReadComplete));
    }

    private static QuicStreamSet Set()
    {
        QuicStreamSet set = new(SmallClientLimits);
        set.SetPeerTransportParameters(GenerousServerLimits(new QuicTransportParameters()));
        return set;
    }

    private async Task<(QuicConnection Connection, QuicTestLiveChannel Channel)> ConnectAsync()
    {
        ManualTimerTimeProvider clock = new();
        QuicTestServer server = new() { ConfigureTransportParameters = GenerousServerLimits };
        QuicTestLiveChannel channel = new(server);
        QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettingsWithoutMlKem with { TransportParameters = SmallClientLimits }, clock: clock);
        object? handshakeFailure = await new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        Assert.IsNull(handshakeFailure);
        return (new QuicConnection(handshake, channel, clock), channel);
    }
}
