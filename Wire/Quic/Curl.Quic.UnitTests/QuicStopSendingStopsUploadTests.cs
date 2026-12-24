using Curl.Protocol.Abstractions;
using Curl.Testing;
using static Curl.Quic.QuicStreamTest;

namespace Curl.Quic;

/// <summary>
/// A write that leaves more than <see cref="QuicMultiplexedStream.MaximumUnsentLength" /> bytes waiting for
/// flow control holds its caller back until they go out or the server's STOP_SENDING arrives, so an upload
/// stops where the server has answered and stopped reading it (BL-6402, STD-296).
/// </summary>
[TestClass]
public sealed class QuicStopSendingStopsUploadTests
{
    private const int TinyServerStreamWindow = 1024;

    private const int LargeWriteLength = 200 * 1024;

    private const int JustOverTheUnsentLimit = 66 * 1024;

    private const int RaisedStreamLimit = 5 * 1024;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task WriteAsync_ServerStopsSendingWhileBytesWaitForFlowControl_ThrowsWithItsCode()
    {
        Diagnostics.Arrange("bytes written", LargeWriteLength);
        Diagnostics.Arrange("server stream window", TinyServerStreamWindow);
        Diagnostics.Arrange("STOP_SENDING error code", 0x100);
        (QuicConnection connection, QuicTestLiveChannel channel) = await ConnectAsync();
        await using (connection)
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(TestContext.CancellationToken);
            Task write = stream.WriteAsync(new byte[LargeWriteLength], endStream: false, TestContext.CancellationToken).AsTask();
            await channel.WaitUntilSentAsync(() => channel.Sent<QuicStreamFrame>().Count > 0);
            Diagnostics.Act("write finished before STOP_SENDING", write.IsCompleted);
            Diagnostics.Assert("write finished before STOP_SENDING", false, write.IsCompleted);
            Assert.IsFalse(write.IsCompleted);

            channel.FromServer(new QuicStopSendingFrame(0, 0x100));

            MultiplexedStreamResetException error = await Assert.ThrowsExactlyAsync<MultiplexedStreamResetException>(() => write);
            Diagnostics.Act("exception", error.GetType().Name + ": " + error.Message);
            Diagnostics.Assert("application error code", 0x100L, error.ApplicationErrorCode);
            Assert.AreEqual(0x100L, error.ApplicationErrorCode);
        }
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task WriteAsync_ServerRaisesTheStreamLimit_CompletesOnceTheBytesWentOut()
    {
        Diagnostics.Arrange("bytes written", JustOverTheUnsentLimit);
        (QuicConnection connection, QuicTestLiveChannel channel) = await ConnectAsync();
        await using (connection)
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(TestContext.CancellationToken);
            Task write = stream.WriteAsync(new byte[JustOverTheUnsentLimit], endStream: false, TestContext.CancellationToken).AsTask();
            await channel.WaitUntilSentAsync(() => channel.Sent<QuicStreamFrame>().Count > 0);
            Assert.IsFalse(write.IsCompleted);

            channel.FromServer(new QuicMaxStreamDataFrame(0, RaisedStreamLimit));
            await write.WaitAsync(QuicTestLiveChannel.HangGuard);

            Diagnostics.Assert("write finished", true, write.IsCompletedSuccessfully);
            Assert.IsTrue(write.IsCompletedSuccessfully);
        }
    }

    private async Task<(QuicConnection Connection, QuicTestLiveChannel Channel)> ConnectAsync()
    {
        ManualTimerTimeProvider clock = new();
        QuicTestServer server = new()
        {
            ConfigureTransportParameters = parameters => GenerousServerLimits(parameters) with
            {
                InitialMaxData = 1 << 24,
                InitialMaxStreamDataBidiRemote = TinyServerStreamWindow,
            },
        };
        QuicTestLiveChannel channel = new(server);
        QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettingsWithoutMlKem with { TransportParameters = SmallClientLimits }, clock: clock);
        object? handshakeFailure = await new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        Assert.IsNull(handshakeFailure);
        return (new QuicConnection(handshake, channel, clock), channel);
    }
}
