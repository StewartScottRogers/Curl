using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport;
using Curl.Extended.Protocol.DnsQuery.Transport.Https;
using Curl.Extended.Protocol.DnsQuery.Transport.Tcp;
using Curl.Extended.Protocol.DnsQuery.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.Transport.Udp;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Client;

/// <summary>
/// Checks that a <c>dns://</c> query never bypasses the proxy it was given (EXT-153, ADR-1546): the TCP-based transports
/// tunnel through it; UDP and QUIC go in a CONNECT-UDP tunnel through an HTTP proxy (RFC 9298, BL-6468) and in the UDP
/// relay of a SOCKS5 proxy (RFC 1928 section 7, BL-6469); through a
/// SOCKS4 proxy a UDP query goes over TCP through it and DNS over QUIC is refused with exit 97; and a datagram connector
/// that itself reaches targets through a proxy (<c>--masque</c>) keeps the named transport.
/// </summary>
[TestClass]
public sealed class DnsQueryProxyRouteTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);
    private static readonly ProxyEndpoint Socks4Proxy = new(ProxyKind.Socks4, "127.0.0.1", 27605, null);
    private static readonly byte[] Answer = DnsWire.SingleAnswer(1, [192, 0, 2, 1]);

    [TestMethod]
    public async Task ExecuteAsync_UdpThroughAnHttpProxy_QueriesInAConnectUdpTunnelAndOpensNoDirectChannel()
    {
        var server = new ScriptedDnsServer((_, _) => [Answer], []);
        var events = new InfoLines();

        TransferResult result = await HandlerOver(server).ExecuteAsync(ContextOf("dns://127.0.0.1:27553/example.com", events));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(("connect-udp", "127.0.0.1", 27553), server.Opened.Single());
        Assert.AreSame(Proxy, server.TunnelProxies.Single());
        Assert.HasCount(1, server.Datagrams);
        Assert.IsEmpty(events.Lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_QuicThroughAnHttpProxy_DialsInAConnectUdpTunnel()
    {
        var server = new ScriptedDnsServer((_, _) => [], []) { TunnelFailure = DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403") };

        TransferResult result = await HandlerOver(server).ExecuteAsync(new DnsQueryContext(ContextOf("dns://127.0.0.1/ok.example", new InfoLines()), "quic", json: false));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(("connect-udp", "127.0.0.1", 853), server.Opened.Single());
        Assert.AreSame(Proxy, server.TunnelProxies.Single());
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task ExecuteAsync_UdpThroughASocks5Proxy_QueriesThroughItsUdpRelayAndOpensNoDirectChannel(ProxyKind kind)
    {
        var socks5 = Proxy with { Kind = kind };
        var server = new ScriptedDnsServer((_, _) => [Answer], []);
        var events = new InfoLines();

        TransferResult result = await HandlerOver(server).ExecuteAsync(ContextOf("dns://127.0.0.1:27553/example.com", events, socks5));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(("connect-udp", "127.0.0.1", 27553), server.Opened.Single());
        Assert.AreSame(socks5, server.TunnelProxies.Single());
        Assert.HasCount(1, server.Datagrams);
        Assert.IsEmpty(events.Lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_QuicThroughASocks5Proxy_DialsThroughItsUdpRelay()
    {
        var socks5 = Proxy with { Kind = ProxyKind.Socks5 };
        var server = new ScriptedDnsServer((_, _) => [], []) { TunnelFailure = DatagramOpenResult.Failed(CurlExitCode.Proxy, "cannot complete SOCKS5 connection to 127.0.0.1. (2)") };

        TransferResult result = await HandlerOver(server).ExecuteAsync(new DnsQueryContext(ContextOf("dns://127.0.0.1/ok.example", new InfoLines(), socks5), "quic", json: false));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual(("connect-udp", "127.0.0.1", 853), server.Opened.Single());
        Assert.AreSame(socks5, server.TunnelProxies.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_UdpThroughASocks4Proxy_QueriesOverTcpThroughTheProxyAndSendsNoDatagram()
    {
        var server = new ScriptedDnsServer((_, _) => [Answer], [.. DnsWire.UInt16(Answer.Length), .. Answer]);
        var events = new InfoLines();

        TransferResult result = await HandlerOver(server).ExecuteAsync(ContextOf("dns://127.0.0.1:27553/ok.example", events, Socks4Proxy));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(("tcp", "127.0.0.1", 27553), server.Opened.Single());
        Assert.AreSame(Socks4Proxy, server.ConnectProxies.Single());
        Assert.IsEmpty(server.Datagrams);
        CollectionAssert.AreEqual(new[] { "dns:// over UDP cannot go through the proxy 127.0.0.1:27605; querying over TCP through it" }, events.Lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_TcpThroughAProxy_TunnelsThroughTheProxy()
    {
        var server = new ScriptedDnsServer((_, _) => [], [.. DnsWire.UInt16(Answer.Length), .. Answer]);

        TransferResult result = await HandlerOver(server).ExecuteAsync(new DnsQueryContext(ContextOf("dns://127.0.0.1:27553/ok.example", new InfoLines()), "tcp", json: false));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreSame(Proxy, server.ConnectProxies.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_QuicThroughASocks4Proxy_FailsWithExit97AndOpensNothing()
    {
        var server = new ScriptedDnsServer((_, _) => [Answer], []);

        TransferResult result = await HandlerOver(server).ExecuteAsync(new DnsQueryContext(ContextOf("dns://127.0.0.1/ok.example", new InfoLines(), Socks4Proxy), "quic", json: false));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("dns:// over QUIC cannot go through the proxy 127.0.0.1:27605: QUIC runs over UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, another --dns-transport, or --noproxy to connect directly", result.ErrorMessage);
        Assert.IsEmpty(server.Opened);
    }

    [TestMethod]
    [DataRow("tls")]
    [DataRow("https")]
    public async Task ExchangeAsync_TlsAndHttpsTransports_TunnelThroughTheProxy(string name)
    {
        var server = new ScriptedDnsServer((_, _) => [], []) { ConnectFailure = ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused") };
        IDnsQueryTransport transport = name == "tls" ? new DnsTlsTransport(server, new HandshakingTlsProvider()) : new DnsHttpsTransport(server, new HandshakingTlsProvider());

        await Assert.ThrowsExactlyAsync<DnsQueryException>(async () => await transport.ExchangeAsync("127.0.0.1", 853, [0], ContextOf("dns://127.0.0.1/ok.example", new InfoLines())));

        Assert.AreSame(Proxy, server.ConnectProxies.Single());
    }

    [TestMethod]
    public async Task ExecuteAsync_TcpThroughASocks4Proxy_TunnelsThroughTheProxy()
    {
        var server = new ScriptedDnsServer((_, _) => [], [.. DnsWire.UInt16(Answer.Length), .. Answer]);

        TransferResult result = await HandlerOver(server).ExecuteAsync(new DnsQueryContext(ContextOf("dns://127.0.0.1:27553/ok.example", new InfoLines(), Socks4Proxy), "tcp", json: false));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreSame(Socks4Proxy, server.ConnectProxies.Single());
    }

    [TestMethod]
    public void TransportFor_NoProxy_GivesTheNamedTransport()
    {
        var server = new ScriptedDnsServer((_, _) => [], []);
        var context = new TransferContext { Url = CurlUrl.Parse("dns://h/x"), Output = new MemoryStream() };

        Assert.IsInstanceOfType<DnsUdpTransport>(DnsQueryTransportSelection.TransportFor("udp", new ProtocolHandlerServices(server, server, null!, null!), context));
    }

    [TestMethod]
    [DataRow("udp")]
    [DataRow("quic")]
    public void TransportFor_ProxyWithAProxyDatagramConnector_GivesTheNamedTransport(string name)
    {
        var server = new ScriptedDnsServer((_, _) => [], []);
        var services = new ProtocolHandlerServices(server, new ProxyDatagramConnector(), new HandshakingTlsProvider(), null!);

        IDnsQueryTransport transport = DnsQueryTransportSelection.TransportFor(name, services, ContextOf("dns://h/x", new InfoLines()));

        Assert.IsNotInstanceOfType<DnsTcpTransport>(transport);
    }

    private static DnsQueryProtocolHandler HandlerOver(ScriptedDnsServer server) =>
        new(new ProtocolHandlerServices(server, server, new HandshakingTlsProvider(), null!), () => [], _ => [0x12, 0x34]);

    private static TransferContext ContextOf(string url, ITransferEvents events, ProxyEndpoint? proxy = null) =>
        new() { Url = CurlUrl.Parse(url), Output = new MemoryStream(), Proxy = proxy ?? Proxy, Events = events, TimeProvider = new ImmediateTimeProvider() };

    /// <summary>Records the info lines a transfer reports and ignores every other event.</summary>
    private sealed class InfoLines : ITransferEvents
    {
        public List<string> Lines { get; } = [];

        public void ReportInfo(string text) => Lines.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }

    /// <summary>A datagram connector that reaches targets through a proxy, as <c>--masque</c>'s does; never opened here.</summary>
    private sealed class ProxyDatagramConnector : IProxyDatagramConnector
    {
        public bool ProxyResolvesHostNames => true;

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new NotSupportedException("The test never opens a channel.");
    }
}
