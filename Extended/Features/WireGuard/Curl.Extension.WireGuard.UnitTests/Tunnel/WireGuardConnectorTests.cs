using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.IpStack;
using Curl.Extension.WireGuard.Tunnel;
using Curl.Extension.WireGuard.UnitTests.IpStack;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard.UnitTests.Tunnel;

/// <summary>Checks the tunnel connector against a peer written from the whitepaper, with no network.</summary>
[TestClass]
public sealed class WireGuardConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_AddressInsideAllowedIps_HandshakesAndCarriesTcpThroughTheTunnel()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        var (packet, syn) = await peer.AcceptTcpAsync();
        ConnectResult result = await connecting;
        IConnection connection = result.Connection!;
        await connection.WriteAsync(Encoding.ASCII.GetBytes("GET"), CancellationToken.None);
        TcpSegment request = await peer.ReceiveSegmentAsync(TcpFlags.None);
        peer.Reply(packet, new TcpSegment(syn.DestinationPort, syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, request.SequenceNumber + 3, TcpFlags.Ack | TcpFlags.Psh, 65535, null, Encoding.ASCII.GetBytes("OK")));
        byte[] response = new byte[2];
        int read = await connection.ReadAsync(response, CancellationToken.None);
        var closing = connection.DisposeAsync().AsTask();
        TcpSegment fin = await peer.ReceiveSegmentAsync(TcpFlags.Fin);
        peer.Reply(packet, new TcpSegment(syn.DestinationPort, syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 3, fin.SequenceNumber + 1, TcpFlags.Ack | TcpFlags.Fin, 65535, null, []));
        await closing;

        Assert.AreEqual(new WireGuardEndpoint("192.0.2.1", 51820), peer.OpenedEndpoint);
        Assert.AreEqual(IPAddress.Parse("10.0.0.2"), packet.Source);
        Assert.AreEqual(IPAddress.Parse("10.0.0.1"), packet.Destination);
        Assert.AreEqual((ushort)80, syn.DestinationPort);
        Assert.AreEqual((ushort)(WireGuardConnector.DefaultMtu - 40), syn.MaximumSegmentSize);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse("10.0.0.1"), 80), connection.RemoteEndPoint);
        Assert.AreEqual("GET", Encoding.ASCII.GetString(request.Payload));
        Assert.AreEqual("OK", Encoding.ASCII.GetString(response, 0, read));
        Assert.IsFalse(peer.IsDisposed, "the tunnel stays open for the run's next connection");
    }

    [TestMethod]
    public async Task ConnectAsync_Ipv6TargetWithMtu_OffersTheMtuLessTheIpv6AndTcpHeaders()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "MTU = 1280"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        _ = connector.ConnectAsync(new ConnectTarget("[fd00::1]", 443, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        var (packet, syn) = await peer.ReceiveSegmentAsync();

        Assert.AreEqual(IPAddress.Parse("fd00::2"), packet.Source);
        Assert.AreEqual((ushort)(1280 - 60), syn.MaximumSegmentSize);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5Hostname)]
    [DataRow(ProxyKind.Http, DisplayName = "CONNECT-UDP")]
    public async Task ConnectMultiplexed_TargetWithAProxy_IsRefusedWithExit4AndNothingIsOpened(ProxyKind kind)
    {
        const string Refusal = "--wireguard cannot go through the proxy proxy.example:1080, so 10.0.0.1 port 443 is not connected to";
        TunnelTestPeer peer = new();
        WireGuardConnector unused = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()), quicConnector: unused);
        ConnectTarget target = new("10.0.0.1", 443, false) { Proxy = new ProxyEndpoint(kind, "proxy.example", 1080, null) };

        MultiplexedConnectResult quic = await connector.ConnectMultiplexedAsync(target, CancellationToken.None);
        ConnectResult session = await connector.ConnectMultiplexedSessionAsync(target, _ => throw new AssertFailedException("nothing opens"), CancellationToken.None);
        ConnectResult withoutCurl = await unused.ConnectAsync(target, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, Refusal), (quic.ExitCode, quic.ErrorMessage));
        Assert.AreEqual((CurlExitCode.NotBuiltIn, Refusal), (session.ExitCode, session.ErrorMessage));
        Assert.AreEqual((CurlExitCode.NotBuiltIn, Refusal), (withoutCurl.ExitCode, withoutCurl.ErrorMessage));
        Assert.IsNull(peer.OpenedEndpoint);
    }

    [TestMethod]
    public async Task ConnectAsync_Socks5ForAHostName_IsRefusedBecauseItsLookupWouldLeaveTheTunnel()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("example.com", 80, false) { Proxy = new ProxyEndpoint(ProxyKind.Socks5, "10.0.0.2", 1080, null) }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.IsNull(peer.OpenedEndpoint);
    }

    [TestMethod]
    public async Task ConnectAsync_TargetWithAProxy_HandsCurlsConnectorAnOpenerThatReachesTheProxyThroughTheTunnel()
    {
        TunnelTestPeer peer = new();
        FirstHopOpeningConnector curl = new();
        ManualTimeProvider clock = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, clock, RandomNumberGenerator.Create()), quicConnector: curl, routing: new TunnelRouting(["proxy.example:1080:10.0.0.1"], []));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false) { Proxy = new ProxyEndpoint(ProxyKind.Socks5Hostname, "proxy.example", 1080, null) }, CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        await peer.AcceptTcpAsync();
        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsNotNull(peer.OpenedEndpoint);
        Assert.AreEqual("10.0.0.1:1080", result.Connection!.RemoteEndPoint!.ToString());

        // The peer answers nothing from here on: disposing still ends, after a short bound (BL-7550).
        var waiting = clock.NextTimerAsync();
        var disposing = result.Connection.DisposeAsync().AsTask();
        await waiting;
        clock.Advance(TcpConnection.CloseAcknowledgementLimit);
        await disposing;
    }

    // Stands for curl's connector: it asks the opener for the proxy, as TcpConnector does.
    private sealed class FirstHopOpeningConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            target.OpenFirstHop!(target.Proxy!.Host, target.Proxy.Port, cancellationToken);
    }
    [TestMethod]
    public async Task ConnectAsync_TlsTargetWithoutTlsProvider_IsNotBuiltIn()
    {
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(new TunnelTestPeer(), TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("10.0.0.1", 443, true), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
    }

    [TestMethod]
    [DataRow("", "example.com", DisplayName = "no DNS line")]
    [DataRow("DNS = corp.example", "example.com", DisplayName = "a search domain only")]
    [DataRow("DNS = 10.0.0.53", "a..b", DisplayName = "an invalid host name")]
    public async Task ConnectAsync_HostNameWithNoDnsServerToAsk_CannotBeResolvedAndOpensNothing(string dnsLine, string host)
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: dnsLine), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget(host, 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual($"Could not resolve host: {host}", result.ErrorMessage);
        Assert.IsNull(peer.OpenedEndpoint);
    }

    [TestMethod]
    public async Task ConnectAsync_HostName_ResolvesItByDnsOverTcpThroughTheTunnelThenConnectsToTheAnswer()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = corp.example, 10.0.0.53, 10.0.0.54"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None).AsTask();
        var (dnsPacket, dnsSyn, query) = await AcceptDnsQueryAsync(peer);
        await AnswerAndCloseAsync(peer, dnsPacket, dnsSyn, query, WireGuardDnsMessageTests.Record([0xC0, 0x0C], WireGuardDnsMessage.AddressType, 1, [10, 0, 0, 1]));
        var (packet, syn) = await peer.AcceptTcpAsync();
        ConnectResult result = await connecting;

        Assert.AreEqual(IPAddress.Parse("10.0.0.53"), dnsPacket.Destination);
        Assert.AreEqual((ushort)53, dnsSyn.DestinationPort);
        CollectionAssert.AreEqual(WireGuardDnsMessage.EncodeQuery(IdOf(query), "example.com", WireGuardDnsMessage.AddressType), query);
        Assert.AreEqual(IPAddress.Parse("10.0.0.1"), packet.Destination);
        Assert.AreEqual((ushort)80, syn.DestinationPort);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse("10.0.0.1"), 80), result.Connection!.RemoteEndPoint);
    }

    [TestMethod]
    public async Task ConnectAsync_HostNameWithAnIpv6InterfaceOnly_AsksForTheIpv6Address()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(addresses: "fd00::2/128", extraInterfaceLine: "DNS = fd00::53"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None).AsTask();
        var (dnsPacket, dnsSyn, query) = await AcceptDnsQueryAsync(peer);
        await AnswerAndCloseAsync(peer, dnsPacket, dnsSyn, query, WireGuardDnsMessageTests.Record([0xC0, 0x0C], WireGuardDnsMessage.Ipv6AddressType, 1, IPAddress.Parse("fd00::1").GetAddressBytes()));
        var (packet, _) = await peer.AcceptTcpAsync();
        ConnectResult result = await connecting;

        Assert.AreEqual(IPAddress.Parse("fd00::53"), dnsPacket.Destination);
        CollectionAssert.AreEqual(WireGuardDnsMessage.EncodeQuery(IdOf(query), "example.com", WireGuardDnsMessage.Ipv6AddressType), query);
        Assert.AreEqual(IPAddress.Parse("fd00::1"), packet.Destination);
        Assert.IsNotNull(result.Connection);
    }

    [TestMethod]
    public async Task ConnectAsync_AnswerWithNoAddress_CannotBeResolved()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = 10.0.0.53"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None).AsTask();
        var (dnsPacket, dnsSyn, query) = await AcceptDnsQueryAsync(peer);
        await AnswerAndCloseAsync(peer, dnsPacket, dnsSyn, query);
        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual("Could not resolve host: example.com", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(0, DisplayName = "before the length")]
    [DataRow(2, DisplayName = "after the length")]
    public async Task ConnectAsync_DnsServerClosesBeforeTheWholeAnswer_CannotBeResolved(int bytesBeforeClose)
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = 10.0.0.53"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None).AsTask();
        var (dnsPacket, dnsSyn, query) = await AcceptDnsQueryAsync(peer);
        byte[] partial = new byte[] { 0, 30 }[..bytesBeforeClose];
        peer.Reply(dnsPacket, new TcpSegment(dnsSyn.DestinationPort, dnsSyn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, dnsSyn.SequenceNumber + 1 + (uint)query.Length, TcpFlags.Ack | TcpFlags.Psh | TcpFlags.Fin, 65535, null, partial));
        TcpSegment fin = await peer.ReceiveSegmentAsync(TcpFlags.Fin);
        peer.Reply(dnsPacket, new TcpSegment(dnsSyn.DestinationPort, dnsSyn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 2 + (uint)bytesBeforeClose, fin.SequenceNumber + 1, TcpFlags.Ack, 65535, null, []));
        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_DnsServerResetsTheConnection_CouldNotConnectThroughTheTunnel()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = 10.0.0.53"), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None).AsTask();
        var (dnsPacket, dnsSyn, query) = await AcceptDnsQueryAsync(peer);
        peer.Reply(dnsPacket, new TcpSegment(dnsSyn.DestinationPort, dnsSyn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, dnsSyn.SequenceNumber + 1 + (uint)query.Length, TcpFlags.Rst | TcpFlags.Ack, 0, null, []));
        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.StartsWith("Failed to connect to 10.0.0.53 port 53 through the WireGuard tunnel: ", result.ErrorMessage);
    }

    internal static ushort IdOf(byte[] query) => (ushort)((query[2] << 8) | query[3]);

    /// <summary>Accepts the tunnel's handshake and the DNS connection in it and reads the framed query.</summary>
    internal static async Task<(IpPacket Packet, TcpSegment Syn, byte[] Query)> AcceptDnsQueryAsync(TunnelTestPeer peer)
    {
        await peer.AcceptHandshakeAsync();
        var (packet, syn) = await peer.AcceptTcpAsync();
        TcpSegment query = await peer.ReceiveSegmentAsync(TcpFlags.None);
        return (packet, syn, query.Payload);
    }

    /// <summary>Sends a framed NOERROR answer holding <paramref name="answers" />, then acknowledges the client's FIN with the server's own.</summary>
    internal static async Task AnswerAndCloseAsync(TunnelTestPeer peer, IpPacket packet, TcpSegment syn, byte[] query, params byte[][] answers)
    {
        byte[] answer = WireGuardDnsMessageTests.Response(IdOf(query), 0x8180, answers);
        byte[] framed = [(byte)(answer.Length >> 8), (byte)answer.Length, .. answer];
        peer.Reply(packet, new TcpSegment(syn.DestinationPort, syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1, syn.SequenceNumber + 1 + (uint)query.Length, TcpFlags.Ack | TcpFlags.Psh, 65535, null, framed));
        TcpSegment fin = await peer.ReceiveSegmentAsync(TcpFlags.Fin);
        peer.Reply(packet, new TcpSegment(syn.DestinationPort, syn.SourcePort, TunnelTestPeer.ServerInitialSequenceNumber + 1 + (uint)framed.Length, fin.SequenceNumber + 1, TcpFlags.Ack | TcpFlags.Fin, 65535, null, []));
    }

    [TestMethod]
    [DataRow("10.0.0.2/32, fd00::2/128", "192.168.1.1")]
    [DataRow("10.0.0.2/32", "fd00::1")]
    public async Task ConnectAsync_NoPeerOrNoSourceAddressForTheTarget_CouldNotConnect(string addresses, string host)
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(addresses), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget(host, 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual($"Failed to connect to {host} port 80: no WireGuard peer's AllowedIPs and interface Address cover it", result.ErrorMessage);
        Assert.IsNull(peer.OpenedEndpoint);
    }

    [TestMethod]
    public async Task ConnectAsync_EndpointCannotBeOpened_CouldNotConnect()
    {
        TunnelTestPeer peer = new() { OpenFailure = new SocketException((int)SocketError.HostNotFound) };
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.StartsWith("Failed to connect to 10.0.0.1 port 80 through the WireGuard tunnel: ", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_DnsServerNoPeerRoutes_CouldNotConnectAndOpensNothing()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = 192.168.1.1"), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsNull(peer.OpenedEndpoint);
    }

    [TestMethod]
    public async Task ConnectAsync_HostNameWithAnUnreachablePeer_CouldNotConnectNotUnresolved()
    {
        TunnelTestPeer peer = new() { OpenFailure = new SocketException((int)SocketError.NetworkUnreachable) };
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(extraInterfaceLine: "DNS = 10.0.0.53"), new WireGuardSharedTunnels(peer, TimeProvider.System, RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("example.com", 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.StartsWith("Failed to connect to 10.0.0.53 port 53 through the WireGuard tunnel: ", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_SocketFailsDuringTheHandshake_CouldNotConnectAndClosesTheSocket()
    {
        SocketBreakingUdp udp = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(udp, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        ConnectResult result = await connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.StartsWith("Failed to connect to 10.0.0.1 port 80 through the WireGuard tunnel: ", result.ErrorMessage);
        Assert.IsTrue(udp.IsDisposed);
    }

    /// <summary>A UDP socket whose every receive fails as Windows does after an ICMP port unreachable.</summary>
    private sealed class SocketBreakingUdp : IWireGuardUdpOpener, IWireGuardUdpChannel
    {
        public bool IsDisposed { get; private set; }

        public ValueTask<IWireGuardUdpChannel> OpenAsync(WireGuardEndpoint endpoint, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IWireGuardUdpChannel>(this);

        public ValueTask SendAsync(ReadOnlyMemory<byte> datagram, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask<ReadOnlyMemory<byte>> ReceiveAsync(CancellationToken cancellationToken) =>
            ValueTask.FromException<ReadOnlyMemory<byte>>(new SocketException((int)SocketError.ConnectionReset));

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    [TestMethod]
    public async Task ConnectAsync_PeerNeverResponds_GivesUpAfterRekeyAttemptTimeAndClosesTheSocket()
    {
        TunnelTestPeer peer = new();
        ManualTimeProvider clock = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, clock, RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None).AsTask();
        for (int attempt = 0; attempt < WireGuardTunnelHandshake.MaximumAttempts; attempt++)
        {
            await peer.NextSentAsync();
            clock.Advance(WireGuardTunnelHandshake.RekeyTimeout);
        }

        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to 10.0.0.1 port 80 through the WireGuard tunnel: the WireGuard handshake had no response after 18 initiations", result.ErrorMessage);
        Assert.IsTrue(peer.IsDisposed);
    }

    [TestMethod]
    public async Task ConnectAsync_ServerResetsTheSyn_CouldNotConnect()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));

        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        var (packet, syn) = await peer.ReceiveSegmentAsync();
        peer.Reply(packet, new TcpSegment(syn.DestinationPort, syn.SourcePort, 0, syn.SequenceNumber + 1, TcpFlags.Rst | TcpFlags.Ack, 0, null, []));
        ConnectResult result = await connecting;

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsFalse(peer.IsDisposed, "one refused connection leaves the tunnel to the others");
    }

    [TestMethod]
    public async Task ConnectAsync_CancelledDuringTheHandshake_ThrowsAndClosesTheSocket()
    {
        TunnelTestPeer peer = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()));
        using CancellationTokenSource cancellation = new();

        var connecting = connector.ConnectAsync(new ConnectTarget("10.0.0.1", 80, false), cancellation.Token).AsTask();
        await peer.NextSentAsync();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => connecting);
        Assert.IsTrue(peer.IsDisposed);
    }

    [TestMethod]
    [DataRow("example.com", "example.com")]
    [DataRow(null, "10.0.0.1")]
    public async Task ConnectAsync_TlsTarget_RunsCurlsHandshakeOverTheTunnelWithCurlsAlpn(string? tlsServerName, string expectedTargetHost)
    {
        TunnelTestPeer peer = new();
        RecordingTlsProvider tls = new();
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(peer, new ManualTimeProvider(), RandomNumberGenerator.Create()), tls, ["h2", "http/1.1"]);

        ConnectTarget target = new("10.0.0.1", 443, true) { PoolScheme = "https", TlsServerName = tlsServerName, IgnoresInsecure = true };

        var connecting = connector.ConnectAsync(target, CancellationToken.None).AsTask();
        await peer.AcceptHandshakeAsync();
        await peer.AcceptTcpAsync();
        ConnectResult result = await connecting;

        Assert.IsInstanceOfType<WireGuardConnection>(result.Connection);
        Assert.AreEqual(expectedTargetHost, tls.TargetHost);
        Assert.AreSame(target, tls.TrustedTarget);
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, tls.ApplicationProtocols!.ToArray());
    }

    [TestMethod]
    public void ApplicationProtocolsFor_EachScheme_OffersCurlsListForHttpsAloneUnlessTheTargetNamesOne()
    {
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(new TunnelTestPeer(), TimeProvider.System, RandomNumberGenerator.Create()));

        CollectionAssert.AreEqual(new[] { "http/1.1" }, connector.ApplicationProtocolsFor(new ConnectTarget("10.0.0.1", 443, true) { PoolScheme = "https" }).ToArray());
        CollectionAssert.AreEqual(new[] { "h2" }, connector.ApplicationProtocolsFor(new ConnectTarget("10.0.0.1", 443, true) { PoolScheme = "HTTPS", ApplicationProtocols = ["h2"] }).ToArray());
        Assert.IsEmpty(connector.ApplicationProtocolsFor(new ConnectTarget("10.0.0.1", 993, true) { PoolScheme = "imaps" }));
        ConnectTarget proxy = new("10.0.0.1", 443, true) { IsForwardProxy = true, PoolScheme = "http" };
        CollectionAssert.AreEqual(new[] { "http/1.1" }, connector.ApplicationProtocolsFor(proxy).ToArray());
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, connector.ApplicationProtocolsFor(proxy with { ApplicationProtocols = ["h2", "http/1.1"] }).ToArray());
    }

    [TestMethod]
    public async Task ConnectAsync_NullTarget_Throws()
    {
        WireGuardConnector connector = new(TunnelTestPeer.Configuration(), new WireGuardSharedTunnels(new TunnelTestPeer(), TimeProvider.System, RandomNumberGenerator.Create()));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => connector.ConnectAsync(null!, CancellationToken.None).AsTask());
    }

    private sealed class RecordingTlsProvider : ITlsProvider
    {
        public ConnectTarget? TrustedTarget { get; private set; }

        public ITlsProvider TrustedFor(ConnectTarget target)
        {
            TrustedTarget = target;
            return this;
        }

        public string? TargetHost { get; private set; }

        public IReadOnlyList<string>? ApplicationProtocols { get; private set; }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new AssertFailedException("The connector should hand its ALPN list.");

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken)
        {
            TargetHost = targetHost;
            ApplicationProtocols = applicationProtocols;
            return ValueTask.FromResult(ConnectResult.Connected(plaintext));
        }
    }
}
