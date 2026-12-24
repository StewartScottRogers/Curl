using Curl.Protocol.Abstractions;
using Curl.Testing;
using static Curl.Quic.QuicStreamTest;

namespace Curl.Quic;

/// <summary>
/// Once the handshake is complete, a send builds only the packets the pacer lets go now, so a packet is
/// numbered, timed and counted in flight when it leaves, and an acknowledgement never waits behind
/// paced data (RFC 9002 section 7.7, BL-6536). Before, every packet the window allowed was built at
/// once and paced out afterwards, so RTT samples took in the client's own queue and ACKs went seconds late.
/// </summary>
[TestClass]
public sealed class QuicPacedSendTests
{
    private const int UploadLength = 60_000;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void TakeDatagramsToSend_PacerHoldsData_NumbersAndTimesItsPacketsWhenThePacerLetsThemGo()
    {
        Diagnostics.Arrange("upload length", UploadLength);
        ManualTimerTimeProvider clock = new();
        using QuicTestServer server = new() { ConfigureTransportParameters = GenerousServerLimits };
        QuicClientConnectionState client;
        using (Diagnostics.Phase("handshake"))
        {
            client = Connect(server, clock: clock);
        }

        using (client)
        {
            client.Streams.OpenBidirectional()!.Write(Bytes(UploadLength), endStream: true);
            using (Diagnostics.Phase("first burst"))
            {
                // The server acknowledges the first burst, so the window grows, but the clock stands still and the pacer's bucket is spent.
                QuicClientConnectionStateTests.Exchange(client, server, client.TakeDatagramsToSend());
            }

            TimeSpan heldFor = client.TimeUntilPacedSend;
            int unbuiltPackets = StreamPacketsInFlight(client).Count;
            Diagnostics.Act("time until paced send (ms)", heldFor.TotalMilliseconds);
            Diagnostics.Act("stream packets in flight while the pacer holds the data", unbuiltPackets);
            Diagnostics.Assert("the pacer holds data for", "> 0 ms and finite", heldFor);
            Assert.IsGreaterThan(TimeSpan.Zero, heldFor);
            Assert.AreNotEqual(Timeout.InfiniteTimeSpan, heldFor);
            Diagnostics.Assert("stream packets in flight while the pacer holds the data", 0, unbuiltPackets);
            Assert.AreEqual(0, unbuiltPackets, "held data has no packet number and is not in flight");

            long releasedAt = (long)Math.Ceiling(heldFor.TotalMilliseconds);
            clock.Advance(releasedAt);
            client.TakeDatagramsToSend();

            List<QuicSentPacket> built = StreamPacketsInFlight(client);
            TimeSpan[] sentTimes = [.. built.Select(packet => packet.TimeSent).Distinct()];
            Diagnostics.Act("stream packets built once the pacer let them go", built.Count);
            Diagnostics.Act("their send times (ms)", string.Join(", ", sentTimes.Select(time => time.TotalMilliseconds)));
            Diagnostics.Assert("stream packets built", "> 0", built.Count);
            Assert.IsNotEmpty(built);
            Diagnostics.Assert("their send time (ms)", releasedAt, string.Join(", ", sentTimes.Select(time => time.TotalMilliseconds)));
            CollectionAssert.AreEqual(new[] { TimeSpan.FromMilliseconds(releasedAt) }, sentTimes);
        }
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ServerPacketArrives_WhileThePacerHoldsData_IsReadAndItsAckGoesOutInTheNextDatagram()
    {
        Diagnostics.Arrange("upload length", UploadLength);
        Diagnostics.Arrange("server packet", "PING, while the clock stands still");
        (QuicConnection connection, QuicTestLiveChannel channel) = await ConnectAsync(new ManualTimerTimeProvider());
        long streamBytesBefore;
        ulong largestBefore;
        long streamBytesAfter;
        ulong largestAfter;
        await using (connection)
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(TestContext.CancellationToken);
            await stream.WriteAsync(Bytes(UploadLength), endStream: true, TestContext.CancellationToken);
            await channel.WaitUntilSentAsync(() => StreamBytesSent(channel) > 0);
            await channel.WaitUntilReceiveWaitsAsync();
            streamBytesBefore = StreamBytesSent(channel);
            int acknowledgementsBefore = channel.Sent<QuicAckFrame>().Count;
            largestBefore = LargestAcknowledged(channel);
            Diagnostics.Act("stream bytes sent before the server packet", streamBytesBefore);
            Assert.IsLessThan(UploadLength, streamBytesBefore, "the pacer holds the rest of the upload");

            channel.FromServer(new QuicPingFrame());
            await channel.WaitUntilSentAsync(() => channel.Sent<QuicAckFrame>().Count > acknowledgementsBefore);
            streamBytesAfter = StreamBytesSent(channel);
            largestAfter = LargestAcknowledged(channel);
        }

        Diagnostics.Act("largest acknowledged before / after", FormattableString.Invariant($"{largestBefore} / {largestAfter}"));
        Diagnostics.Act("stream bytes sent after the ACK", streamBytesAfter);
        Diagnostics.Assert("the ACK names the server's newest packet", "> " + largestBefore, largestAfter);
        Assert.IsGreaterThan(largestBefore, largestAfter);
        Diagnostics.Assert("stream bytes sent after the ACK (the pacer still holds them)", streamBytesBefore, streamBytesAfter);
        Assert.AreEqual(streamBytesBefore, streamBytesAfter);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task PacerTimer_DataHeld_WakesTheLoopToSendTheRest()
    {
        Diagnostics.Arrange("upload length", UploadLength);
        ManualTimerTimeProvider clock = new();
        (QuicConnection connection, QuicTestLiveChannel channel) = await ConnectAsync(clock);
        await using (connection)
        {
            IMultiplexedStream stream = await connection.OpenBidirectionalStreamAsync(TestContext.CancellationToken);
            await stream.WriteAsync(Bytes(UploadLength), endStream: true, TestContext.CancellationToken);
            await channel.WaitUntilSentAsync(() => StreamBytesSent(channel) > 0);
            int timersRun = 0;
            while (!channel.Sent<QuicStreamFrame>().Any(frame => frame.IsFin))
            {
                await channel.WaitUntilReceiveWaitsAsync();
                clock.AdvanceToNextTimer();
                timersRun++;
            }

            long sent = StreamBytesSent(channel);
            Diagnostics.Act("pacer wakes / stream bytes sent", FormattableString.Invariant($"{timersRun} / {sent}"));
            Diagnostics.Assert("stream bytes sent", ">= " + UploadLength, sent);
            Assert.IsGreaterThanOrEqualTo(UploadLength, sent);
            Assert.IsGreaterThan(0, timersRun, "the first burst could not carry the whole upload");
        }
    }

    private async Task<(QuicConnection Connection, QuicTestLiveChannel Channel)> ConnectAsync(ManualTimerTimeProvider clock)
    {
        QuicTestLiveChannel channel = new(new QuicTestServer
        {
            ConfigureTransportParameters = parameters => GenerousServerLimits(parameters) with { InitialMaxStreamDataBidiRemote = 1 << 20 },
        });
        QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(QuicClientConnectionStateTest.CurlSettingsWithoutMlKem with { TransportParameters = GenerousServerLimits(QuicTransportParameters.CurlClientDefaults) }, clock: clock);
        Assert.IsNull(await new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken));
        return (new QuicConnection(handshake, channel, clock), channel);
    }

    private static List<QuicSentPacket> StreamPacketsInFlight(QuicClientConnectionState client) =>
        [.. client.Recovery.GetUnacknowledgedPackets(QuicPacketNumberSpaceId.ApplicationData).Where(packet => packet.Frames.OfType<QuicStreamFrame>().Any())];

    private static long StreamBytesSent(QuicTestLiveChannel channel) => channel.Sent<QuicStreamFrame>().Sum(frame => (long)frame.Data.Length);

    private static ulong LargestAcknowledged(QuicTestLiveChannel channel) =>
        channel.Sent<QuicAckFrame>().Select(frame => frame.LargestAcknowledged).DefaultIfEmpty().Max();
}
