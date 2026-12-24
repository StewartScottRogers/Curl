using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.IpStack;
using Curl.Extension.WireGuard.IpStack.Udp;
using Curl.Extension.WireGuard.Noise;
using Curl.Extension.WireGuard.Tunnel;
using Curl.Extension.WireGuard.UnitTests.IpStack;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard.UnitTests.Tunnel;

/// <summary>Checks that the connections to one peer share one tunnel, and what each of them sees when it fails or closes (ADR-1862).</summary>
[TestClass]
public sealed class WireGuardSharedTunnelsTests
{
    private static readonly WireGuardConfiguration Configuration = TunnelTestPeer.Configuration();

    [TestMethod]
    public async Task ConnectAsync_TwoConnectionsAtOnce_MakeOneHandshakeAndEachGetsItsOwnBytes()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(Configuration, Tunnels(peer, new ManualTimeProvider()));

        var (first, second) = await ConnectTwoAsync(connector, peer);
        SendFromServer(peer, second, "two");
        SendFromServer(peer, first, "one");

        Assert.AreEqual("one", await ReadTextAsync(first.Connection));
        Assert.AreEqual("two", await ReadTextAsync(second.Connection));
        Assert.AreNotEqual(first.Syn.SourcePort, second.Syn.SourcePort);
        Assert.AreEqual(1, peer.OpenCount);
        Assert.IsFalse(peer.HasUnreadInitiation());
    }

    [TestMethod]
    public async Task OpenAsync_AUdpLookupBesideATcpConnection_UsesTheConnectionsTunnel()
    {
        TunnelTestPeer peer = new();
        WireGuardSharedTunnels tunnels = Tunnels(peer, new ManualTimeProvider());
        WireGuardConnector connector = new(Configuration, tunnels);
        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 443, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        var (packet, syn) = await peer.AcceptTcpAsync();
        IConnection connection = (await connecting).Connection!;

        DatagramOpenResult lookup = await new WireGuardDatagramConnector(Configuration, tunnels, connector).OpenAsync("10.0.0.1", 53, CancellationToken.None);
        await lookup.Channel!.DisposeAsync();
        SendFromServer(peer, new OpenConnection(connection, packet, syn), "still here");

        Assert.AreEqual("still here", await ReadTextAsync(connection));
        Assert.AreEqual(1, peer.OpenCount);
        Assert.IsFalse(peer.HasUnreadInitiation());
    }

    [TestMethod]
    public async Task DisposeAsync_OneOfTwoConnections_LeavesTheTunnelToTheOther()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        WireGuardConnector connector = new(Configuration, Tunnels(peer, clock));
        var (first, second) = await ConnectTwoAsync(connector, peer);

        await CloseAsync(peer, first);
        clock.Advance(WireGuardSharedTunnels.IdleTime - TimeSpan.FromSeconds(70));
        SendFromServer(peer, second, "still here");

        Assert.AreEqual("still here", await ReadTextAsync(second.Connection));
        Assert.IsFalse(peer.IsDisposed);
    }

    [TestMethod]
    public async Task OpenPortAsync_WithinIdleTimeOfTheLastConnection_UsesTheSameTunnel()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        WireGuardSharedTunnels tunnels = Tunnels(peer, clock);
        await (await OpenPortAsync(tunnels, peer)).DisposeAsync();
        clock.Advance(WireGuardSharedTunnels.IdleTime - TimeSpan.FromSeconds(1));

        WireGuardTunnelPort second = await tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], UdpDatagramCodec.UdpProtocol, CancellationToken.None);
        clock.Advance(WireGuardSharedTunnels.IdleTime);

        Assert.IsFalse(peer.IsDisposed, "a held tunnel is not idle");
        Assert.AreEqual(1, peer.OpenCount);
        await second.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenPortAsync_AfterTheTunnelWasIdleTooLong_FindsItClosedAndOpensANewOne()
    {
        TunnelTestPeer first = new();
        TunnelTestPeer second = new();
        ManualTimeProvider clock = new();
        WireGuardSharedTunnels tunnels = Tunnels(new SuccessivePeers(first, second), clock);
        await (await OpenPortAsync(tunnels, first)).DisposeAsync();

        clock.Advance(WireGuardSharedTunnels.IdleTime);
        WireGuardTunnelPort port = await OpenPortAsync(tunnels, second);

        await first.WaitForDisposeAsync();
        Assert.IsFalse(second.IsDisposed);
        await port.DisposeAsync();
    }

    [TestMethod]
    public async Task IdleTimerFiresLate_TheTunnelIsHeldOrAlreadyClosed_DoesNothing()
    {
        TunnelTestPeer peer = new();
        TimerRecordingTimeProvider clock = new();
        WireGuardSharedTunnels tunnels = Tunnels(peer, clock);
        await (await OpenPortAsync(tunnels, peer)).DisposeAsync();
        Action idle = clock.Callbacks[^1];
        WireGuardTunnelPort held = await tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);

        idle();
        Assert.IsFalse(peer.IsDisposed, "the tunnel was held when the timer fired");
        await held.DisposeAsync();
        idle();
        await peer.WaitForDisposeAsync();
        idle();
    }

    [TestMethod]
    public async Task OpenPortAsync_OneOfTwoWaitersIsCancelled_TheOtherStillGetsTheTunnel()
    {
        TunnelTestPeer peer = new();
        WireGuardSharedTunnels tunnels = Tunnels(peer, new ManualTimeProvider());
        using CancellationTokenSource cancellation = new();

        var cancelled = tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, cancellation.Token);
        var other = tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => cancelled);
        await peer.AcceptHandshakeAsync();

        await using WireGuardTunnelPort port = await other;
        Assert.IsFalse(peer.IsDisposed);
        Assert.AreEqual(1, peer.OpenCount);
    }

    [TestMethod]
    public async Task ConnectAsync_CancelledWhileTheServerIsSilent_ThrowsAndGivesItsHoldOnTheTunnelBack()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        WireGuardConnector connector = new(Configuration, Tunnels(peer, clock));
        using CancellationTokenSource cancellation = new();

        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), cancellation.Token).AsTask();
        await peer.AcceptHandshakeAsync();
        await peer.ReceiveSegmentAsync();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => connecting);
        Assert.IsFalse(peer.IsDisposed);
        clock.Advance(WireGuardSharedTunnels.IdleTime);
        await peer.WaitForDisposeAsync();
    }

    [TestMethod]
    public async Task OpenPortAsync_HandshakeFails_FailsEveryWaiterAndTheNextConnectionTriesAgain()
    {
        TunnelTestPeer broken = new();
        TunnelTestPeer working = new();
        WireGuardSharedTunnels tunnels = Tunnels(new SuccessivePeers(broken, working), new ManualTimeProvider());

        var first = tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);
        var second = tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);
        broken.FailReceiving(new SocketException((int)SocketError.ConnectionReset));

        await Assert.ThrowsExactlyAsync<SocketException>(() => first);
        await Assert.ThrowsExactlyAsync<SocketException>(() => second);
        Assert.IsTrue(broken.IsDisposed);
        await using WireGuardTunnelPort port = await OpenPortAsync(tunnels, working);
        Assert.AreEqual(1, working.OpenCount);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "the socket's receive fails")]
    [DataRow(false, DisplayName = "one connection's send fails")]
    public async Task ReadAsync_TheTunnelFailsUnderTwoConnections_BothFailAndTheNextConnectionOpensANewTunnel(bool receiveFails)
    {
        TunnelTestPeer broken = new();
        TunnelTestPeer working = new();
        WireGuardSharedTunnels tunnels = Tunnels(new SuccessivePeers(broken, working), new ManualTimeProvider());
        var (first, second) = await ConnectTwoAsync(new WireGuardConnector(Configuration, tunnels), broken);
        SocketException failure = new((int)SocketError.ConnectionReset);

        if (receiveFails)
        {
            broken.FailReceiving(failure);
        }
        else
        {
            broken.SendFailure = failure;
            await Assert.ThrowsAsync<Exception>(async () => await first.Connection.WriteAsync(new byte[] { 1 }, CancellationToken.None));
        }

        foreach (IConnection connection in new[] { first.Connection, second.Connection })
        {
            IOException error = await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));
            Assert.AreEqual(SocketError.ConnectionReset, Assert.IsInstanceOfType<SocketException>(error.InnerException).SocketErrorCode);
        }

        await first.Connection.DisposeAsync();
        await second.Connection.DisposeAsync();
        Assert.IsTrue(broken.IsDisposed);
        await using WireGuardTunnelPort port = await OpenPortAsync(tunnels, working);
    }

    [TestMethod]
    public async Task ReadAsync_ARekeyIsNeverAnswered_FailsEveryConnectionInTheTunnel()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        var (first, second) = await ConnectTwoAsync(new WireGuardConnector(Configuration, Tunnels(peer, clock)), peer);
        clock.Advance(WireGuardTransportSession.RejectAfterTime);

        await first.Connection.WriteAsync(new byte[] { 1 }, CancellationToken.None);
        for (int attempt = 0; attempt < WireGuardTunnelHandshake.MaximumAttempts; attempt++)
        {
            clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
        }

        foreach (IConnection connection in new[] { first.Connection, second.Connection })
        {
            IOException error = await Assert.ThrowsExactlyAsync<IOException>(async () => await connection.ReadAsync(new byte[1], CancellationToken.None));
            Assert.AreEqual("the WireGuard handshake had no response after 18 initiations", error.Message);
        }

        Assert.IsTrue(peer.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_TheTunnelsKeysExpiredWhileItWasHeld_RekeysAndConnects()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        WireGuardSharedTunnels tunnels = Tunnels(peer, clock);
        await using WireGuardTunnelPort idleConnection = await OpenPortAsync(tunnels, peer);
        clock.Advance(WireGuardTransportSession.RejectAfterTime);

        var connecting = new WireGuardConnector(Configuration, tunnels).ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        await peer.AcceptTcpAsync();

        Assert.IsNotNull((await connecting).Connection);
        Assert.AreEqual(1, peer.OpenCount);
    }

    [TestMethod]
    public async Task OpenPortAsync_AnotherKeyPresharedKeyOrEndpoint_OpensAnotherTunnel()
    {
        WireGuardPeer peer = Configuration.Peers[0];
        WireGuardPeer[] others =
        [
            peer with { PublicKey = TunnelTestPeer.PublicKey(TunnelTestPeer.InitiatorPrivateKey) },
            peer with { PresharedKey = new byte[32] },
            peer with { Endpoint = new WireGuardEndpoint("192.0.2.2", 51820) },
        ];
        TunnelTestPeer socket = new();
        WireGuardSharedTunnels tunnels = Tunnels(socket, new ManualTimeProvider());
        using CancellationTokenSource cancellation = new();

        Task[] opening = [.. others.Prepend(peer).Select(each => tunnels.OpenPortAsync(Configuration.Interface, each, IpPacketCodec.TcpProtocol, cancellation.Token))];

        Assert.AreEqual(4, socket.OpenCount);
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => Task.WhenAll(opening));
    }

    [TestMethod]
    public async Task OpenPortAsync_RandomPortIsTaken_PicksAnother()
    {
        TunnelTestPeer peer = new();
        WireGuardSharedTunnels tunnels = new(peer, new ManualTimeProvider(), new ScriptedPortRandom(7, 7, 9));

        await using WireGuardTunnelPort first = await OpenPortAsync(tunnels, peer);
        await using WireGuardTunnelPort second = await tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);

        Assert.AreEqual(WireGuardSharedTunnel.FirstEphemeralPort + 7, first.Number);
        Assert.AreEqual(WireGuardSharedTunnel.FirstEphemeralPort + 9, second.Number);
    }

    [TestMethod]
    public async Task TakePort_AfterTheTunnelFailed_ThrowsTheFailure()
    {
        TunnelTestPeer peer = new();
        List<WireGuardSharedTunnel> ended = [];
        WireGuardSharedTunnel tunnel = new("peer", Configuration.Interface, Configuration.Peers[0], peer, new ManualTimeProvider(), RandomNumberGenerator.Create(), ended.Add, _ => { });
        var opening = tunnel.OpenAsync();
        await peer.AcceptHandshakeAsync();
        await opening;

        await tunnel.CloseAsync();

        Assert.AreEqual("peer", tunnel.Identity);
        CollectionAssert.AreEqual(new[] { tunnel }, ended);
        Assert.IsFalse(tunnel.IsOpen);
        Assert.ThrowsExactly<IOException>(() => tunnel.TakePort(IpPacketCodec.TcpProtocol, () => ValueTask.CompletedTask));
    }

    [TestMethod]
    public async Task Deliver_PacketsForNoPort_AreDroppedAndTheTunnelGoesOn()
    {
        TunnelTestPeer peer = new();
        await using WireGuardTunnelPort port = await OpenPortAsync(Tunnels(peer, new ManualTimeProvider()), peer);
        IPAddress server = IPAddress.Parse("10.0.0.1");
        IPAddress client = IPAddress.Parse("10.0.0.2");

        peer.Deliver(peer.SealToInitiator([1, 2, 3]));
        peer.Deliver(peer.SealToInitiator(IpPacketCodec.Build(new IpPacket(server, client, IpPacketCodec.TcpProtocol, [0, 80, 1]))));
        peer.Deliver(peer.SealToInitiator(IpPacketCodec.Build(new IpPacket(server, client, IpPacketCodec.TcpProtocol, ToPort(port.Number ^ 1)))));
        peer.Deliver(peer.SealToInitiator(IpPacketCodec.Build(new IpPacket(server, client, UdpDatagramCodec.UdpProtocol, ToPort(port.Number)))));
        peer.Deliver(peer.SealToInitiator(IpPacketCodec.Build(new IpPacket(server, client, IpPacketCodec.TcpProtocol, ToPort(port.Number)))));

        Assert.IsTrue(IpPacketCodec.TryParse((await port.ReceiveAsync(CancellationToken.None)).Span, out IpPacket? packet));
        Assert.AreEqual(IpPacketCodec.TcpProtocol, packet!.Protocol);
        CollectionAssert.AreEqual(ToPort(port.Number), packet.Payload);
    }

    private static byte[] ToPort(int number)
    {
        byte[] payload = new byte[4];
        BinaryPrimitives.WriteUInt16BigEndian(payload.AsSpan(2), (ushort)number);
        return payload;
    }

    private static WireGuardSharedTunnels Tunnels(IWireGuardUdpOpener opener, TimeProvider clock) => new(opener, clock, RandomNumberGenerator.Create());

    private static async Task<WireGuardTunnelPort> OpenPortAsync(WireGuardSharedTunnels tunnels, TunnelTestPeer peer)
    {
        var opening = tunnels.OpenPortAsync(Configuration.Interface, Configuration.Peers[0], IpPacketCodec.TcpProtocol, CancellationToken.None);
        await peer.AcceptHandshakeAsync();
        return await opening;
    }

    /// <summary>Opens two connections before the handshake is answered, one to port 80 and one to port 81.</summary>
    private static async Task<(OpenConnection First, OpenConnection Second)> ConnectTwoAsync(WireGuardConnector connector, TunnelTestPeer peer)
    {
        var first = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None).AsTask();
        var second = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 81, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        Dictionary<ushort, (IpPacket Packet, TcpSegment Syn)> accepted = [];
        while (accepted.Count < 2)
        {
            var (packet, segment) = await peer.ReceiveSegmentAsync();
            if (segment.Flags.HasFlag(TcpFlags.Syn))
            {
                accepted.Add(segment.DestinationPort, (packet, segment));
                peer.Reply(packet, new TcpSegment(segment.DestinationPort, segment.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber, segment.SequenceNumber + 1, TcpFlags.Syn | TcpFlags.Ack, 65535, 1200, []));
            }
        }

        return (
            new OpenConnection((await first).Connection!, accepted[80].Packet, accepted[80].Syn),
            new OpenConnection((await second).Connection!, accepted[81].Packet, accepted[81].Syn));
    }

    private static void SendFromServer(TunnelTestPeer peer, OpenConnection to, string text) =>
        peer.Reply(to.Packet, new TcpSegment(to.Syn.DestinationPort, to.Syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, to.Syn.SequenceNumber + 1, TcpFlags.Ack | TcpFlags.Psh, 65535, null, Encoding.ASCII.GetBytes(text)));

    private static async Task CloseAsync(TunnelTestPeer peer, OpenConnection connection)
    {
        var closing = connection.Connection.DisposeAsync().AsTask();
        TcpSegment fin = await peer.ReceiveSegmentAsync(TcpFlags.Fin);
        peer.Reply(connection.Packet, new TcpSegment(connection.Syn.DestinationPort, connection.Syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, fin.SequenceNumber + 1, TcpFlags.Ack, 65535, null, []));
        await closing;
    }

    private static async Task<string> ReadTextAsync(IConnection connection)
    {
        byte[] buffer = new byte[32];
        return Encoding.ASCII.GetString(buffer, 0, await connection.ReadAsync(buffer, CancellationToken.None));
    }

    private sealed record OpenConnection(IConnection Connection, IpPacket Packet, TcpSegment Syn);

    /// <summary>Opens each tunnel's socket to the next of <paramref name="peers" />.</summary>
    private sealed class SuccessivePeers(params TunnelTestPeer[] peers) : IWireGuardUdpOpener
    {
        private int next;

        public ValueTask<IWireGuardUdpChannel> OpenAsync(WireGuardEndpoint endpoint, CancellationToken cancellationToken) =>
            peers[next++].OpenAsync(endpoint, cancellationToken);
    }

    /// <summary>Gives the scripted numbers for the two-byte reads local ports come from, and random bytes for the keys.</summary>
    private sealed class ScriptedPortRandom(params ushort[] numbers) : RandomNumberGenerator
    {
        private int next;

        public override void GetBytes(byte[] data)
        {
            if (data.Length == sizeof(ushort))
            {
                BinaryPrimitives.WriteUInt16BigEndian(data, numbers[next++]);
            }
            else
            {
                Fill(data);
            }
        }
    }

    /// <summary>A real clock whose timers never fire by themselves; a test calls their callbacks, stopped or not.</summary>
    private sealed class TimerRecordingTimeProvider : TimeProvider
    {
        public List<Action> Callbacks { get; } = [];

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Callbacks.Add(() => callback(state));
            return System.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }
}
