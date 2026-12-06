using System.Net;
using System.Net.Sockets;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <see cref="TcpConnector.OpenUdpTunnelAsync" /> through a SOCKS5 or SOCKS5h proxy (BL-6469, ADR-1546): the greeting,
/// the UDP ASSOCIATE request from address and port all zeros (RFC 1928 section 6), and a channel whose datagrams go to
/// the relay the reply names behind the section 7 header, which names the destination by address for SOCKS5 and by
/// host name (address type 3) for SOCKS5h.
/// </summary>
[TestClass]
public sealed class TcpConnectorSocks5UdpAssociationTests
{
    private static readonly IPAddress ProxyAddress = IPAddress.Parse("192.0.2.10");

    private static readonly IPAddress DestinationAddress = IPAddress.Parse("192.0.2.53");

    private static readonly ProxyEndpoint Socks5 = new(ProxyKind.Socks5, "proxy.example", 1080, null);

    private static readonly ProxyEndpoint Socks5h = Socks5 with { Kind = ProxyKind.Socks5Hostname };

    // The greeting curl offers by default (no authentication and GSS-API), then UDP ASSOCIATE from 0.0.0.0 port 0.
    private static readonly byte[] GreetingAndAssociateRequest = [5, 2, 0, 1, 5, 3, 0, 1, 0, 0, 0, 0, 0, 0];

    // The proxy picks no authentication.
    private static readonly byte[] NoAuthenticationReply = [5, 0];

    [TestMethod]
    public async Task OpenUdpTunnelAsync_ThroughSocks5h_AssociatesAndSendsTheHostNameInEachDatagramToTheRelay()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]);
        var (connector, resolver, relays) = Connector(control);
        var events = new RecordingTransferEvents();

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(GreetingAndAssociateRequest, control.Written);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse("198.51.100.7"), 40000), relays.Single().ServerEndPoint);
        CollectionAssert.AreEqual(new[] { "proxy.example" }, resolver.ResolvedHosts);
        CollectionAssert.Contains(events.Info, "Opened SOCKS5 UDP association to dns.test port 53 (via relay 198.51.100.7 port 40000)");

        await using var channel = result.Channel!;
        await channel.SendAsync(new byte[] { 9 }, new DnsEndPoint("dns.test", 53), CancellationToken.None);

        CollectionAssert.AreEqual(
            (byte[])[0, 0, 0, 3, 8, .. Encoding.ASCII.GetBytes("dns.test"), 0, 53, 9],
            relays.Single().Sent.Single().Datagram);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyAnswersLater_StillAssociates()
    {
        var control = new YieldingConnection(new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]));
        var (connector, _, relays) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new IPEndPoint(IPAddress.Parse("198.51.100.7"), 40000), relays.Single().ServerEndPoint);
        await result.Channel!.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_UnderTheSocksTrace_WritesTheSocksLines()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]);
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => control }, new FakeTlsProvider(), new ManualTimeProvider())
        {
            TracesSocksFilter = true,
            OpenSocks5RelayChannel = relay => new ScriptedRelayDatagramChannel(relay),
        };

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.Contains(events.Info, "[SOCKS] SOCKS5: UDP ASSOCIATE for dns.test:53");
        CollectionAssert.Contains(events.Info, "[SOCKS] SOCKS5 UDP ASSOCIATE granted, relay 198.51.100.7:40000");
        await result.Channel!.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_ThroughSocks5_ResolvesTheHostLocallyAndSendsItsAddress()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]);
        var (connector, resolver, relays) = Connector(control, new FakeDnsResolver(DestinationAddress));

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.Contains(resolver.ResolvedHosts, "dns.test");
        await using var channel = result.Channel!;
        await channel.SendAsync(new byte[] { 9 }, channel.ServerEndPoint, CancellationToken.None);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 0, 1, 192, 0, 2, 53, 0, 53, 9 }, relays.Single().Sent.Single().Datagram);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_ThroughSocks5h_AnAddressLiteralGoesAsAnAddressAndResolvesNothing()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]);
        var (connector, resolver, relays) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target("::1", 5683, Socks5h), CancellationToken.None);

        await using var channel = result.Channel!;
        await channel.SendAsync(new byte[] { 9 }, channel.ServerEndPoint, CancellationToken.None);
        CollectionAssert.AreEqual(
            new byte[] { 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0x16, 0x33, 9 },
            relays.Single().Sent.Single().Datagram);
        CollectionAssert.AreEqual(new[] { "proxy.example" }, resolver.ResolvedHosts);
    }

    [TestMethod]
    [DataRow(new byte[] { 5, 0, 0, 1, 0, 0, 0, 0, 0x9C, 0x40 }, DisplayName = "IPv4 any")]
    [DataRow(new byte[] { 5, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x9C, 0x40 }, DisplayName = "IPv6 any")]
    public async Task OpenUdpTunnelAsync_RelayBoundToAnUnspecifiedAddress_IsReachedAtTheProxysAddress(byte[] associateReply)
    {
        var (connector, _, relays) = Connector(new ScriptedConnection([.. NoAuthenticationReply, .. associateReply]));

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new IPEndPoint(ProxyAddress, 40000), relays.Single().ServerEndPoint);
        await result.Channel!.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_RelayNamedByHostName_IsResolved()
    {
        var (connector, resolver, relays) = Connector(new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 3, 5, .. "relay"u8, 0x9C, 0x40]));

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(new IPEndPoint(ProxyAddress, 40000), relays.Single().ServerEndPoint);
        CollectionAssert.Contains(resolver.ResolvedHosts, "relay");
        await result.Channel!.DisposeAsync();
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_RelayNamedByAHostNameThatDoesNotResolve_FailsWithExit6()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 3, 5, .. "relay"u8, 0x9C, 0x40]);
        var (connector, _, relays) = Connector(control, new FakeDnsResolver(ProxyAddress) { HostsWithNoAddress = new HashSet<string> { "relay" } });

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.IsTrue(control.IsDisposed);
        Assert.IsEmpty(relays);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_Socks5DestinationThatDoesNotResolve_FailsWithExit6()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply]);
        var (connector, _, _) = Connector(control, new FakeDnsResolver(ProxyAddress) { HostsWithNoAddress = new HashSet<string> { "dns.test" } });

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.IsTrue(control.IsDisposed);
    }

    [TestMethod]
    [DataRow(new byte[] { 5, 0, 5, 2, 0, 1, 0, 0, 0, 0, 0, 0 }, "cannot complete SOCKS5 connection to dns.test. (2)", DisplayName = "not allowed")]
    [DataRow(new byte[] { 5, 0, 5, 0, 0, 1, 198 }, SocksProxyTunnel.ProxyClosedMessage, DisplayName = "closed in the bound address")]
    [DataRow(new byte[] { 5, 0, 5, 0 }, SocksProxyTunnel.ProxyClosedMessage, DisplayName = "closed in the header")]
    [DataRow(new byte[] { 5, 0xFF }, "No authentication method was acceptable.", DisplayName = "no method")]
    public async Task OpenUdpTunnelAsync_WhenTheProxyRefusesOrCloses_FailsWithExit97AndDisposesTheControlConnection(byte[] replies, string message)
    {
        var control = new ScriptedConnection(replies);
        var events = new RecordingTransferEvents();
        var (connector, _, relays) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual(message, events.Info[^1]);
        Assert.IsTrue(control.IsDisposed);
        Assert.IsEmpty(relays);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_HostNameTooLongForSocks5h_FailsWithExit97BeforeTheGreeting()
    {
        var control = new ScriptedConnection([]);
        var (connector, _, _) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target(new string('a', 256), 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("SOCKS5: the destination hostname is too long to be resolved remotely by the proxy.", result.ErrorMessage);
        Assert.IsEmpty(control.Written);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheAssociateRequestCannotBeSent_FailsWithExit97()
    {
        var control = new ScriptedConnection(NoAuthenticationReply) { ExceptionOnWrite = Reset(), BytesWrittenBeforeException = 4 };
        var (connector, _, _) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("Failed to send SOCKS5 UDP ASSOCIATE request.", result.ErrorMessage);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyResetsWhileReplying_FailsWithExit97RecvFailure()
    {
        var control = new ScriptedConnection(NoAuthenticationReply) { ExceptionAfterScript = Reset() };
        var (connector, _, _) = Connector(control);

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        StringAssert.StartsWith(result.ErrorMessage, "Recv failure");
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenReadingTheReplyThrows_DisposesTheControlConnectionAndRethrows()
    {
        var control = new ScriptedConnection([]) { ReadException = new InvalidOperationException("read failed") };
        var (connector, _, _) = Connector(control);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () => await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None));

        Assert.IsTrue(control.IsDisposed);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheRelaySocketCannotBeOpened_FailsWithExit7AndDisposesTheControlConnection()
    {
        var control = new ScriptedConnection([.. NoAuthenticationReply, 5, 0, 0, 1, 198, 51, 100, 7, 0x9C, 0x40]);
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer { DialOutcome = _ => control }, new FakeTlsProvider(), new ManualTimeProvider())
        {
            OpenSocks5RelayChannel = _ => throw new SocketException((int)SocketError.AddressFamilyNotSupported),
        };

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to open a UDP socket to the SOCKS5 relay 198.51.100.7 port 40000: AddressFamilyNotSupported", result.ErrorMessage);
        Assert.IsTrue(control.IsDisposed);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyDoesNotResolve_FailsWithCouldntResolveProxy()
    {
        var (connector, _, _) = Connector(new ScriptedConnection([]), new FakeDnsResolver());

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("Could not resolve proxy: proxy.example", result.ErrorMessage);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyRefusesTheConnection_FailsNamingTheTargetAndTheProxy()
    {
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => throw new SocketException((int)SocketError.ConnectionRefused) },
            new FakeTlsProvider(),
            new ManualTimeProvider());

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to dns.test:53 over proxy proxy.example after 0 ms: Could not connect to server", result.ErrorMessage);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WithABadResolveEntry_FailsWithExit49()
    {
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) },
            new FakeTlsProvider(),
            new ManualTimeProvider(),
            resolveOverrides: ResolveOverrides.Parse(["bad"]));

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SetoptOptionSyntax, result.ExitCode);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyStallsPastTheConnectTimeout_FailsWithExit28()
    {
        var time = new ManualTimeProvider();
        var events = new RecordingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new StallingTcpDialer { OnStalled = () => time.Advance(1001) },
            new FakeTlsProvider(),
            time,
            connectTimeout: TimeSpan.FromSeconds(1));

        var result = await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h, events), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1001 milliseconds", result.ErrorMessage);
        CollectionAssert.Contains(events.Info, "Connection timed out after 1001 milliseconds");
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheCallerCancelsBeforeTheTimeout_Throws()
    {
        using var caller = new CancellationTokenSource();
        var connector = new TcpConnector(
            new FakeDnsResolver(ProxyAddress),
            new StallingTcpDialer { OnStalled = caller.Cancel },
            new FakeTlsProvider(),
            new ManualTimeProvider());

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await connector.OpenUdpTunnelAsync(Target("dns.test", 53, Socks5h), caller.Token));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks4a)]
    public async Task OpenUdpTunnelAsync_WithoutAnHttpOrSocks5Proxy_FailsWithExit7AndDialsNothing(ProxyKind? kind)
    {
        var dialer = new FakeTcpDialer { DialOutcome = _ => new ScriptedConnection([]) };
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), dialer, new FakeTlsProvider(), new ManualTimeProvider());

        var result = await connector.OpenUdpTunnelAsync(new ConnectTarget("coap.test", 5683, UseTls: false) { Proxy = kind is { } socks ? Socks5 with { Kind = socks } : null }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("A UDP tunnel to coap.test:5683 needs an HTTP, HTTPS or SOCKS5 proxy", result.ErrorMessage);
        Assert.IsEmpty(dialer.DialedEndPoints);
    }

    [TestMethod]
    public async Task OpenSocks5RelayChannel_ByDefault_OpensAUdpSocketToTheRelayWithoutSendingAByte()
    {
        var connector = new TcpConnector(new FakeDnsResolver(ProxyAddress), new FakeTcpDialer(), new FakeTlsProvider(), new ManualTimeProvider());
        var relay = new IPEndPoint(IPAddress.Loopback, 40000);

        await using var channel = connector.OpenSocks5RelayChannel(relay);

        Assert.AreEqual(relay, channel.ServerEndPoint);
    }

    // A connection whose every read yields before it answers, as a proxy whose reply has not arrived yet does.
    private sealed class YieldingConnection(ScriptedConnection inner) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            await Task.Yield();
            return await inner.ReadAsync(buffer, cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private static IOException Reset() => new("reset", new SocketException((int)SocketError.ConnectionReset));

    private static ConnectTarget Target(string host, int port, ProxyEndpoint proxy, RecordingTransferEvents? events = null) =>
        new(host, port, UseTls: false) { Proxy = proxy, Events = events ?? new RecordingTransferEvents() };

    private static (TcpConnector Connector, FakeDnsResolver Resolver, List<ScriptedRelayDatagramChannel> Relays) Connector(IConnection control, FakeDnsResolver? resolver = null)
    {
        resolver ??= new FakeDnsResolver(ProxyAddress);
        List<ScriptedRelayDatagramChannel> relays = [];
        var connector = new TcpConnector(resolver, new FakeTcpDialer { DialOutcome = _ => control }, new FakeTlsProvider(), new ManualTimeProvider())
        {
            OpenSocks5RelayChannel = relay =>
            {
                var channel = new ScriptedRelayDatagramChannel(relay);
                relays.Add(channel);
                return channel;
            },
        };
        return (connector, resolver, relays);
    }
}
