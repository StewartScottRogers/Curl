using System.Net.Sockets;
using System.Security.Cryptography;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.Messages;
using Curl.Extension.WireGuard.Noise;
using Curl.Extension.WireGuard.Tunnel;
using Curl.Extension.WireGuard.UnitTests.IpStack;

namespace Curl.Extension.WireGuard.UnitTests.Tunnel;

/// <summary>Checks the IP packet channel against whitepaper section 5.4.6's transport data messages, 6.2's rekeying and 6.5's keepalives.</summary>
[TestClass]
public sealed class WireGuardPacketTunnelTests
{
    private const byte InitiationType = 1;

    private const byte TransportDataType = 4;

    [TestMethod]
    public async Task SendAsync_Packet_SealsItPaddedToSixteenBytesForThePeer()
    {
        var (peer, tunnel, _) = await OpenTunnelAsync();
        using (tunnel)
        {
            await tunnel.SendAsync(new byte[] { 0x45, 1, 2 }, CancellationToken.None);

            CollectionAssert.AreEqual(new byte[] { 0x45, 1, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, peer.Responder.OpenTransport(await peer.NextSentAsync()));
        }
    }

    [TestMethod]
    public async Task ReceiveAsync_JunkAndKeepaliveBeforeAPacket_GivesOnlyThePacket()
    {
        var (peer, tunnel, _) = await OpenTunnelAsync();
        using (tunnel)
        {
            peer.Deliver([9, 9, 9]);
            peer.Deliver(peer.SealToInitiator([]));
            peer.Deliver(peer.SealToInitiator([0x45, 7]));

            ReadOnlyMemory<byte> packet = await tunnel.ReceiveAsync(CancellationToken.None);

            CollectionAssert.AreEqual(new byte[] { 0x45, 7, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, packet.ToArray());
        }
    }

    [TestMethod]
    public async Task Section62_SendAfterRekeyAfterTime_SealsUnderTheOldSessionAndSendsANewInitiation()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        using (tunnel)
        {
            clock.Advance(WireGuardTransportSession.RekeyAfterTime);

            await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);

            Assert.IsNotNull(peer.Responder.OpenTransport(await peer.NextSentAsync()));
            byte[] initiation = await peer.NextSentAsync();
            Assert.AreEqual(InitiationType, initiation[0]);
            Assert.IsTrue(peer.Responder.TryConsumeInitiation(initiation));
        }
    }

    [TestMethod]
    public async Task Section64_NoResponseWithinRekeyTimeout_InitiatesAgainWithoutASend()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        using (tunnel)
        {
            clock.Advance(WireGuardTransportSession.RekeyAfterTime);

            await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);
            await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None);
            clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
            await tunnel.SendAsync(new byte[] { 0x45, 3 }, CancellationToken.None);

            List<byte> types = [];
            for (int sent = 0; sent < 5; sent++)
            {
                types.Add((await peer.NextSentAsync())[0]);
            }

            CollectionAssert.AreEqual(new[] { TransportDataType, InitiationType, TransportDataType, InitiationType, TransportDataType }, types.ToArray());
        }
    }

    [TestMethod]
    public async Task Section62_RekeyResponse_MovesSendingToTheNewSessionAndTheOldSessionStillOpens()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        clock.Advance(WireGuardTransportSession.RekeyAfterTime);
        await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);
        Assert.IsNotNull(peer.Responder.OpenTransport(await peer.NextSentAsync()));
        byte[] sealedUnderOldLate = peer.SealToInitiator([0x45, 3]);
        peer.Deliver(peer.SealToInitiator([0x45, 2]));
        Assert.AreEqual(0x02, (await tunnel.ReceiveAsync(CancellationToken.None)).Span[1]);

        await peer.AcceptHandshakeAsync();
        peer.Deliver(sealedUnderOldLate);
        peer.Deliver(peer.SealToInitiator([0x45, 4]));

        Assert.AreEqual(0x03, (await tunnel.ReceiveAsync(CancellationToken.None)).Span[1]);
        Assert.AreEqual(0x04, (await tunnel.ReceiveAsync(CancellationToken.None)).Span[1]);
        await tunnel.SendAsync(new byte[] { 0x45, 5 }, CancellationToken.None);
        Assert.IsEmpty(peer.Responder.OpenTransport(await peer.NextSentAsync())!, "a keepalive confirms the new session at once");
        Assert.AreEqual(0x05, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);

        clock.Advance(WireGuardTransportSession.RekeyAfterTime);
        await tunnel.SendAsync(new byte[] { 0x45, 6 }, CancellationToken.None);
        await peer.AcceptHandshakeAsync();
        peer.Deliver(peer.SealToInitiator([0x45, 7]));
        Assert.AreEqual(0x07, (await tunnel.ReceiveAsync(CancellationToken.None)).Span[1]);
        tunnel.Dispose();
    }

    [TestMethod]
    public async Task Section65_PacketsReceivedAndNothingSent_OneKeepaliveAfterKeepaliveTimeout()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        using (tunnel)
        {
            peer.Deliver(peer.SealToInitiator([0x45, 1]));
            peer.Deliver(peer.SealToInitiator([0x45, 2]));
            await tunnel.ReceiveAsync(CancellationToken.None);
            await tunnel.ReceiveAsync(CancellationToken.None);

            clock.Advance(WireGuardPacketTunnel.KeepaliveTimeout);
            await tunnel.SendAsync(new byte[] { 0x45, 3 }, CancellationToken.None);

            Assert.IsEmpty(peer.Responder.OpenTransport(await peer.NextSentAsync())!);
            Assert.HasCount(16, peer.Responder.OpenTransport(await peer.NextSentAsync())!);
        }
    }

    [TestMethod]
    public async Task Section65_PacketSentAfterOneReceived_NoKeepalive()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        using (tunnel)
        {
            peer.Deliver(peer.SealToInitiator([0x45, 1]));
            await tunnel.ReceiveAsync(CancellationToken.None);
            await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None);

            clock.Advance(WireGuardPacketTunnel.KeepaliveTimeout);
            await tunnel.SendAsync(new byte[] { 0x45, 3 }, CancellationToken.None);

            Assert.AreEqual(0x02, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
            Assert.AreEqual(0x03, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
        }
    }

    [TestMethod]
    public async Task Section65_PersistentKeepalive_SentEveryIntervalWithoutTraffic()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync(persistentKeepalive: 25);
        using (tunnel)
        {
            clock.Advance(TimeSpan.FromSeconds(25));
            Assert.IsEmpty(peer.Responder.OpenTransport(await peer.NextSentAsync())!);
            clock.Advance(TimeSpan.FromSeconds(25));
            Assert.IsEmpty(peer.Responder.OpenTransport(await peer.NextSentAsync())!);
        }
    }

    [TestMethod]
    public async Task Section65_PersistentKeepalivePastRejectAfterTime_StartsARekeyInstead()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync(persistentKeepalive: 200);
        using (tunnel)
        {
            clock.Advance(TimeSpan.FromSeconds(200));

            Assert.AreEqual(InitiationType, (await peer.NextSentAsync())[0]);
            Assert.IsFalse(peer.HasUnreadDatagram);
        }
    }

    [TestMethod]
    public async Task SendAsync_KeysPastRejectAfterTime_ThePacketsWaitForTheNewSessionAndThenGoOut()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        clock.Advance(WireGuardTransportSession.RejectAfterTime);

        await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);
        await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None);
        var receiving = tunnel.ReceiveAsync(CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();

        Assert.AreEqual(0x01, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
        Assert.AreEqual(0x02, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
        peer.Deliver(peer.SealToInitiator([0x45, 3]));
        Assert.AreEqual(0x03, (await receiving).Span[1]);
        clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
        Assert.IsFalse(peer.HasUnreadDatagram, "the answered rekey is not sent again");
        tunnel.Dispose();
    }

    [TestMethod]
    public async Task SendAsync_MorePacketsWaitThanAreKept_DropsTheOldest()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        clock.Advance(WireGuardTransportSession.RejectAfterTime);
        for (int packet = 0; packet <= WireGuardPacketTunnel.MaximumWaitingPackets; packet++)
        {
            await tunnel.SendAsync(new byte[] { 0x45, (byte)packet }, CancellationToken.None);
        }

        var receiving = tunnel.ReceiveAsync(CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();

        for (int packet = 1; packet <= WireGuardPacketTunnel.MaximumWaitingPackets; packet++)
        {
            Assert.AreEqual((byte)packet, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
        }

        tunnel.Dispose();
        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => receiving);
    }

    [TestMethod]
    public async Task Section64_RekeyAttemptTimePassesWithAPacketWaiting_FailsTheTunnelForEveryone()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        clock.Advance(WireGuardTransportSession.RejectAfterTime);
        await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);
        var receiving = tunnel.ReceiveAsync(CancellationToken.None).AsTask();

        for (int attempt = 0; attempt < WireGuardTunnelHandshake.MaximumAttempts; attempt++)
        {
            Assert.AreEqual(InitiationType, (await peer.NextSentAsync())[0]);
            clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
        }

        TimeoutException failure = await Assert.ThrowsExactlyAsync<TimeoutException>(() => receiving);
        IOException refused = await Assert.ThrowsExactlyAsync<IOException>(async () => await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None));
        Assert.AreEqual("the WireGuard handshake had no response after 18 initiations", failure.Message);
        Assert.AreEqual(failure.Message, refused.Message);
        clock.FireEveryTimer();
        Assert.IsFalse(peer.HasUnreadDatagram);
        tunnel.Dispose();
    }

    [TestMethod]
    public async Task Section64_RekeyAttemptTimePassesWithNothingWaiting_TheNextSendStartsANewRekey()
    {
        var (peer, tunnel, clock) = await OpenTunnelAsync();
        using (tunnel)
        {
            clock.Advance(WireGuardTransportSession.RekeyAfterTime);
            await tunnel.SendAsync(new byte[] { 0x45, 1 }, CancellationToken.None);
            await peer.NextSentAsync();
            for (int attempt = 0; attempt < WireGuardTunnelHandshake.MaximumAttempts; attempt++)
            {
                Assert.AreEqual(InitiationType, (await peer.NextSentAsync())[0]);
                clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
            }

            clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
            Assert.IsFalse(peer.HasUnreadDatagram, "the rekey was given up");
            await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None);

            Assert.AreEqual(InitiationType, (await peer.NextSentAsync())[0]);
        }
    }

    [TestMethod]
    public async Task SendAsync_SocketFails_EndsTheTunnelForTheReceiverToo()
    {
        var (peer, tunnel, _) = await OpenTunnelAsync();
        var receiving = tunnel.ReceiveAsync(CancellationToken.None).AsTask();
        peer.SendFailure = new SocketException((int)SocketError.ConnectionRefused);

        await Assert.ThrowsExactlyAsync<SocketException>(async () => await tunnel.SendAsync(new byte[] { 0x45 }, CancellationToken.None));

        Assert.AreEqual(SocketError.ConnectionRefused, (await Assert.ThrowsExactlyAsync<SocketException>(() => receiving)).SocketErrorCode);
        tunnel.Dispose();
    }

    [TestMethod]
    public async Task SendAsync_DatagramTooLargeForThePath_FailsThatSendAlone()
    {
        var (peer, tunnel, _) = await OpenTunnelAsync();
        using (tunnel)
        {
            peer.SendFailure = new SocketException((int)SocketError.MessageSize);
            await Assert.ThrowsExactlyAsync<SocketException>(async () => await tunnel.SendAsync(new byte[] { 0x45 }, CancellationToken.None));
            peer.SendFailure = null;

            await tunnel.SendAsync(new byte[] { 0x45, 2 }, CancellationToken.None);

            Assert.AreEqual(0x02, peer.Responder.OpenTransport(await peer.NextSentAsync())![1]);
        }
    }

    [TestMethod]
    public async Task SendAsync_FromSeveralThreads_SealsEachPacketUnderItsOwnCounter()
    {
        const int Senders = 8;
        const int PacketsEach = 50;
        var (peer, tunnel, _) = await OpenTunnelAsync();
        using (tunnel)
        {
            await Task.WhenAll(Enumerable.Range(0, Senders).Select(_ => Task.Run(async () =>
            {
                for (int packet = 0; packet < PacketsEach; packet++)
                {
                    await tunnel.SendAsync(new byte[] { 0x45 }, CancellationToken.None);
                }
            })));

            HashSet<ulong> counters = [];
            for (int packet = 0; packet < Senders * PacketsEach; packet++)
            {
                Assert.IsTrue(TransportDataMessage.TryDecode(await peer.NextSentAsync(), out var message));
                Assert.IsTrue(counters.Add(message.Counter), $"counter {message.Counter} was used twice under one key");
            }
        }
    }

    [TestMethod]
    public async Task ReceiveAsync_DatagramArrivesAsTheTunnelCloses_IsNotOpenedWithTheZeroedKeys()
    {
        TunnelTestPeer peer = new();
        WireGuardConfiguration configuration = TunnelTestPeer.Configuration();
        LateChannel channel = new(peer);
        var opening = WireGuardPacketTunnel.OpenAsync(configuration.Interface, configuration.Peers[0], channel, new ManualTimeProvider(), RandomNumberGenerator.Create(), CancellationToken.None);
        await peer.AcceptHandshakeAsync();
        WireGuardPacketTunnel tunnel = await opening;
        TaskCompletionSource<ReadOnlyMemory<byte>> late = new();
        channel.Late = late.Task;
        var receiving = tunnel.ReceiveAsync(CancellationToken.None).AsTask();

        tunnel.Dispose();
        late.SetResult(peer.SealToInitiator([0x45, 1]));

        await Assert.ThrowsExactlyAsync<ObjectDisposedException>(() => receiving);
    }

    /// <summary>A path whose next receive ends with <see cref="Late" />, cancelled or not, as a datagram already on its way up does.</summary>
    private sealed class LateChannel(TunnelTestPeer peer) : IWireGuardDatagramChannel
    {
        public Task<ReadOnlyMemory<byte>>? Late { get; set; }

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken) => peer.SendAsync(datagram, cancellationToken);

        public ValueTask<ReadOnlyMemory<byte>> ReceiveAsync(CancellationToken cancellationToken)
        {
            Task<ReadOnlyMemory<byte>>? late = Late;
            Late = null;
            return late is null ? peer.ReceiveAsync(cancellationToken) : new(late);
        }
    }

    [TestMethod]
    [DataRow(25, 25.0)]
    [DataRow(null, -1.0 / 1000)]
    public void PersistentKeepaliveIntervalOf_Peer_GivesSecondsOrInfinite(int? seconds, double expectedSeconds)
    {
        WireGuardPeer peer = TunnelTestPeer.Configuration().Peers[0] with { PersistentKeepalive = seconds };

        Assert.AreEqual(TimeSpan.FromSeconds(expectedSeconds), WireGuardPacketTunnel.PersistentKeepaliveIntervalOf(peer));
    }

    internal static async Task<(TunnelTestPeer Peer, WireGuardPacketTunnel Tunnel, ManualTimeProvider Clock)> OpenTunnelAsync(int? persistentKeepalive = null)
    {
        TunnelTestPeer peer = new();
        WireGuardConfiguration configuration = TunnelTestPeer.Configuration();
        ManualTimeProvider clock = new();
        var opening = WireGuardPacketTunnel.OpenAsync(configuration.Interface, configuration.Peers[0] with { PersistentKeepalive = persistentKeepalive }, peer, clock, RandomNumberGenerator.Create(), CancellationToken.None);
        await peer.AcceptHandshakeAsync();
        return (peer, await opening, clock);
    }
}
