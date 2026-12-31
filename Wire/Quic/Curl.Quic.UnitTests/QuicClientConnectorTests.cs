using System.Net;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Quic;

[TestClass]
public sealed class QuicClientConnectorTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_InMemoryServer_Completes()
    {
        Diagnostics.Arrange("server", "in-memory QUIC server, no connect timeout");
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        QuicHandshakeFailure? failure;
        using (Diagnostics.Phase("handshake"))
        {
            failure = await new QuicClientConnector(new ManualTimerTimeProvider()).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        }

        Diagnostics.Act("failure", failure?.Message ?? "null");
        Diagnostics.Act("application protocol", handshake.Tls.ApplicationProtocol);
        Diagnostics.Assert("failure", "null", failure?.Message ?? "null");
        Assert.IsNull(failure);
        Diagnostics.Assert("handshake complete", true, handshake.IsComplete);
        Assert.IsTrue(handshake.IsComplete);
        Diagnostics.Assert("application protocol", "h3", handshake.Tls.ApplicationProtocol);
        Assert.AreEqual("h3", handshake.Tls.ApplicationProtocol);
        Diagnostics.Assert("server received the client Finished", true, server.ClientFinishedReceived);
        Assert.IsTrue(server.ClientFinishedReceived);
        Diagnostics.Assert("Initial keys discarded", true, handshake.InitialKeysDiscarded);
        Assert.IsTrue(handshake.InitialKeysDiscarded);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(true, DisplayName = "the server answers")]
    [DataRow(false, DisplayName = "the server is silent")]
    public async Task RunHandshakeAsync_Progress_ReportsTheClientHelloSentAndWhetherTheServerAnswered(bool serverAnswers)
    {
        // An --http3 race starts TCP early on exactly this difference (BL-7280, ADR-1852).
        ManualTimerTimeProvider clock = new();
        using QuicTestServer server = new();
        QuicTestChannel channel = new(serverAnswers ? server : null);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();
        QuicConnectProgress progress = new();

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock) { Progress = progress }.RunHandshakeAsync(handshake, channel, TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        await progress.ClientHelloSent.WaitAsync(TestContext.CancellationToken);
        clock.Advance(serverAnswers ? 0 : 1000);
        await run;

        Diagnostics.Assert("server answered", serverAnswers, progress.HasServerAnswered);
        Assert.AreEqual(serverAnswers, progress.HasServerAnswered);
        Assert.AreEqual(!serverAnswers, progress.IsAwaitingFirstAnswer);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_SilentPeerAndNoConnectTimeout_ClosesWithInternalErrorAndExit55After10Seconds()
    {
        Diagnostics.Arrange("peer", "silent, no connect timeout; clock advances 9999 ms then 1 ms");
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(clock: clock);

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        clock.Advance(9999);
        Diagnostics.Assert("run completed after 9999 ms", false, run.IsCompleted);
        Assert.IsFalse(run.IsCompleted);
        clock.Advance(1);
        QuicHandshakeFailure? failure = await run;

        Diagnostics.Act("failure", FormattableString.Invariant($"{failure?.ExitCode}: {failure?.Message}"));
        Diagnostics.Assert("exit code", CurlExitCode.SendError, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.SendError, failure!.ExitCode);
        Diagnostics.Assert("message", "ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT", failure.Message);
        Assert.AreEqual("ngtcp2_conn_handle_expiry returned error: ERR_HANDSHAKE_TIMEOUT", failure.Message);
        Diagnostics.Bytes("last datagram sent (CONNECTION_CLOSE in an Initial)", channel.Sent[^1]);
        Diagnostics.Assert("last datagram length", 1200, channel.Sent[^1].Length);
        Assert.AreEqual(1200, channel.Sent[^1].Length);
        ulong closeCode = ClientClose(channel.Sent[^1]).ErrorCode;
        Diagnostics.Act("CONNECTION_CLOSE error code", closeCode);
        Diagnostics.Assert("CONNECTION_CLOSE error code", QuicTransportErrorCode.InternalError, (QuicTransportErrorCode)closeCode);
        Assert.AreEqual((ulong)QuicTransportErrorCode.InternalError, closeCode);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_SilentPeer_ProbesTheInitialWithExponentialBackoff()
    {
        Diagnostics.Arrange("peer", "silent, no connect timeout; probe timeouts at 999, 1998 and 3996 ms after each wait");
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(clock: clock);
        List<int> sentBeforeEachProbe = [];

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);

        // PTO = 333 + 4 x 166.5 = 999 ms before any RTT sample, doubling each time it fires (RFC 9002 section 6.2.1): at 999, 2997 and 6993 ms.
        using (Diagnostics.Phase("probes"))
        {
            foreach (long wait in new long[] { 999, 1998, 3996 })
            {
                bool waiting = await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard);
                Diagnostics.Assert("connector is waiting to receive before the next probe", true, waiting);
                Assert.IsTrue(waiting);
                clock.Advance(wait - 1);
                sentBeforeEachProbe.Add(channel.Sent.Count);
                clock.Advance(1);
            }
        }

        bool waitingForLast = await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard);
        Diagnostics.Assert("connector is waiting to receive before the final advance", true, waitingForLast);
        Assert.IsTrue(waitingForLast);
        clock.Advance(3007);
        await run;

        Diagnostics.Act("datagrams sent before each probe", string.Join(", ", sentBeforeEachProbe));
        Diagnostics.Assert("datagrams sent before each probe", "1, 2, 3", string.Join(", ", sentBeforeEachProbe));
        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, sentBeforeEachProbe);
        Diagnostics.Assert("datagrams sent in all", 5, channel.Sent.Count);
        Assert.HasCount(5, channel.Sent);
        Diagnostics.Assert("probe timeout count", 3, handshake.Recovery.ProbeTimeoutCount);
        Assert.AreEqual(3, handshake.Recovery.ProbeTimeoutCount);
        foreach (byte[] probe in channel.Sent.Skip(1).Take(3))
        {
            Diagnostics.Assert("probe datagram length", 1200, probe.Length);
            Assert.AreEqual(1200, probe.Length);
        }
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_SilentPeerAndConnectTimeout_ClosesWithNoErrorAndExit28()
    {
        Diagnostics.Arrange("peer", "silent; connect timeout 1 s; clock advances 1008 ms");
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, TimeSpan.FromSeconds(1), TestContext.CancellationToken);
        clock.Advance(1008);
        QuicHandshakeFailure? failure = await run;

        Diagnostics.Act("failure", FormattableString.Invariant($"{failure?.ExitCode}: {failure?.Message}"));
        Diagnostics.Assert("exit code", CurlExitCode.OperationTimedOut, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, failure!.ExitCode);
        Diagnostics.Assert("message", "Connection timed out after 1008 milliseconds", failure.Message);
        Assert.AreEqual("Connection timed out after 1008 milliseconds", failure.Message);
        Diagnostics.Bytes("second datagram sent (CONNECTION_CLOSE in an Initial)", channel.Sent[1]);
        ulong closeCode = ClientClose(channel.Sent[1]).ErrorCode;
        Diagnostics.Act("CONNECTION_CLOSE error code", closeCode);
        Diagnostics.Assert("CONNECTION_CLOSE error code", QuicTransportErrorCode.NoError, (QuicTransportErrorCode)closeCode);
        Assert.AreEqual((ulong)QuicTransportErrorCode.NoError, closeCode);
    }

    /// <summary>A handshake given up at the connect limit stays exit 28 when its CONNECTION_CLOSE cannot be sent any more (BL-7612).</summary>
    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_ConnectTimeoutAndTheCloseCannotBeSent_StaysExit28()
    {
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null) { LaterSendFailure = new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset) };
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, TimeSpan.FromMilliseconds(500), TestContext.CancellationToken);
        clock.Advance(500);
        QuicHandshakeFailure? failure = await run;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, failure!.ExitCode);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_VersionNegotiationWithoutVersion1_FailsWithExit56()
    {
        Diagnostics.Arrange("server", "answers with Version Negotiation listing only 0xff00001d");
        using QuicTestServer server = new() { VersionNegotiation = [0xff00001d] };
        QuicTestChannel channel = new(server);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        QuicHandshakeFailure? failure;
        using (Diagnostics.Phase("handshake"))
        {
            failure = await new QuicClientConnector(new ManualTimerTimeProvider()).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        }

        Diagnostics.Act("failure", FormattableString.Invariant($"{failure?.ExitCode}: {failure?.Message}"));
        Diagnostics.Assert("exit code", CurlExitCode.RecvError, failure!.ExitCode);
        Assert.AreEqual(CurlExitCode.RecvError, failure!.ExitCode);
        Diagnostics.Assert("datagrams sent", 1, channel.Sent.Count);
        Assert.HasCount(1, channel.Sent);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_DatagramFromAnotherEndpoint_IsIgnored()
    {
        Diagnostics.Arrange("stray datagram", "1200 zero bytes from 127.0.0.1:9, queued before the handshake");
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);
        channel.Enqueue(new byte[1200], new IPEndPoint(IPAddress.Loopback, 9));
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        QuicHandshakeFailure? failure;
        using (Diagnostics.Phase("handshake"))
        {
            failure = await new QuicClientConnector(new ManualTimerTimeProvider()).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        }

        Diagnostics.Act("failure", failure?.Message ?? "null");
        Diagnostics.Assert("failure", "null", failure?.Message ?? "null");
        Assert.IsNull(failure);
    }

    /// <summary>The loss detection timer and then the connect timeout each abort the receive: the first sends a probe, the second is exit 28 (BL-7689).</summary>
    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "a UDP socket's SocketException")]
    [DataRow(true, DisplayName = "a tunnel stream's IOException")]
    public async Task RunHandshakeAsync_TimersAbortTheReceive_ProbesThenTimesOut(bool overStream)
    {
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null) { CancelledReceiveFailure = QuicTestLiveChannel.AbortedReceive(overStream) };
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(clock: clock);

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, TimeSpan.FromSeconds(2), TestContext.CancellationToken);
        Assert.IsTrue(await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard));
        clock.Advance(999);
        Assert.IsTrue(await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard));
        int probeTimeouts = handshake.Recovery.ProbeTimeoutCount;
        clock.Advance(1001);
        QuicHandshakeFailure? failure = await run;

        Assert.AreEqual(1, probeTimeouts);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, failure!.ExitCode);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DisplayName = "a UDP socket's SocketException")]
    [DataRow(true, DisplayName = "a tunnel stream's IOException")]
    public async Task RunHandshakeAsync_CallersCancelAbortsTheReceive_ThrowsOperationCanceledException(bool overStream)
    {
        using CancellationTokenSource cancellation = new();
        QuicTestChannel channel = new(null) { CancelledReceiveFailure = QuicTestLiveChannel.AbortedReceive(overStream) };
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(new ManualTimerTimeProvider()).RunHandshakeAsync(handshake, channel, null, cancellation.Token);
        Assert.IsTrue(await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard));
        await cancellation.CancelAsync();

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => run);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_ReceiveAbortedWithoutACancel_ThrowsTheChannelsFailure()
    {
        Exception aborted = QuicTestLiveChannel.AbortedReceive(overStream: true);
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();
        QuicClientConnector connector = new(new ManualTimerTimeProvider());

        IOException thrown = await Assert.ThrowsExactlyAsync<IOException>(() =>
            connector.RunHandshakeAsync(handshake, new QuicTestChannel(null) { ReceiveFailure = aborted }, null, TestContext.CancellationToken));

        Assert.AreSame(aborted, thrown);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_ReceiveFailsForRealAsATimerCancelsIt_ThrowsTheChannelsFailure()
    {
        IOException broken = new("gone");
        ManualTimerTimeProvider clock = new();
        QuicTestChannel channel = new(null) { CancelledReceiveFailure = broken };
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client(clock: clock);

        Task<QuicHandshakeFailure?> run = new QuicClientConnector(clock).RunHandshakeAsync(handshake, channel, null, TestContext.CancellationToken);
        Assert.IsTrue(await channel.WaitingToReceive.WaitAsync(QuicTestLiveChannel.HangGuard));
        clock.Advance(999);

        Assert.AreSame(broken, await Assert.ThrowsExactlyAsync<IOException>(() => run));
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunHandshakeAsync_CallerCancels_Throws()
    {
        Diagnostics.Arrange("cancellation token", "already cancelled");
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        using QuicClientConnectionState handshake = QuicClientConnectionStateTest.Client();
        QuicClientConnector connector = new(new ManualTimerTimeProvider());

        TaskCanceledException cancelled = await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => connector.RunHandshakeAsync(handshake, new QuicTestChannel(null), null, cancellation.Token));
        Diagnostics.Act("cancelled run exception", cancelled.GetType().Name);
        Diagnostics.Assert("cancelled run exception", nameof(TaskCanceledException), cancelled.GetType().Name);
        ArgumentNullException noHandshake = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => connector.RunHandshakeAsync(null!, new QuicTestChannel(null), null, TestContext.CancellationToken));
        Diagnostics.Act("null handshake exception", FormattableString.Invariant($"{noHandshake.GetType().Name}: {noHandshake.ParamName}"));
        Diagnostics.Assert("null handshake exception", nameof(ArgumentNullException), noHandshake.GetType().Name);
        ArgumentNullException noChannel = await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => connector.RunHandshakeAsync(handshake, null!, null, TestContext.CancellationToken));
        Diagnostics.Act("null channel exception", FormattableString.Invariant($"{noChannel.GetType().Name}: {noChannel.ParamName}"));
        Diagnostics.Assert("null channel exception", nameof(ArgumentNullException), noChannel.GetType().Name);
    }

    private static QuicConnectionCloseFrame ClientClose(byte[] datagram)
    {
        QuicLongHeaderPacket header = (QuicLongHeaderPacket)QuicPacketCodec.Decode(datagram, QuicClientSettings.CurlConnectionIdLength).Packet;
        using QuicPacketProtection keys = QuicPacketProtection.CreateClientInitial(header.DestinationConnectionId.Span);
        QuicLongHeaderPacket packet = (QuicLongHeaderPacket)keys.Unprotect(datagram, 0, null).Packet!;
        return QuicFrameCodec.Decode(packet.Payload, QuicPacketType.Initial).OfType<QuicConnectionCloseFrame>().Single();
    }
}
