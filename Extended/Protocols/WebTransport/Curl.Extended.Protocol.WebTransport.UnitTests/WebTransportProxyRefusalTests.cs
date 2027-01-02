using Curl.Core;
using Curl.Extended.Protocol.WebTransport.Session;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>
/// Checks that a WebTransport transfer never bypasses the proxy it was given (EXT-153, ADR-1546): through an HTTP or
/// HTTPS proxy QUIC dials in a CONNECT-UDP tunnel curl's connector opens (RFC 9298, BL-6468), and through a SOCKS5
/// proxy in its UDP relay (RFC 1928 section 7, BL-6469); through a SOCKS4 proxy, or
/// with no connector to open the tunnel, it fails with exit 97 before opening any channel; and through a datagram
/// connector that itself reaches targets through a proxy it goes on to dial.
/// </summary>
[TestClass]
public sealed class WebTransportProxyRefusalTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);

    private static readonly ProxyEndpoint Socks4Proxy = new(ProxyKind.Socks4, "127.0.0.1", 27605, null);

    [TestMethod]
    public async Task ExecuteAsync_ThroughASocks4ProxyWithoutMasque_FailsWithExit97AndOpensNothing()
    {
        var connector = new FakeDatagramConnector(null);
        var tunnels = new TunnelOpeningConnector();

        TransferResult result = await new WebTransportProtocolHandler(connector, new AcceptingTlsProvider(), tunnels).ExecuteAsync(Context(Socks4Proxy));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("webtransport:// cannot go through the proxy 127.0.0.1:27605: WebTransport runs over QUIC on UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, or --noproxy to connect directly", result.ErrorMessage);
        Assert.IsEmpty(connector.Opens);
        Assert.IsEmpty(tunnels.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAnHttpProxyWithNoTunnelConnector_FailsWithExit97AndOpensNothing()
    {
        var connector = new FakeDatagramConnector(null);

        TransferResult result = await new WebTransportProtocolHandler(connector, new AcceptingTlsProvider()).ExecuteAsync(Context(Proxy));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.IsEmpty(connector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAnHttpProxy_DialsInAConnectUdpTunnelAndOpensNoDirectChannel()
    {
        var connector = new FakeDatagramConnector(null);
        var tunnels = new TunnelOpeningConnector();

        TransferResult result = await new WebTransportProtocolHandler(connector, new AcceptingTlsProvider(), tunnels).ExecuteAsync(Context(Proxy));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        Assert.IsEmpty(connector.Opens);
        ConnectTarget target = tunnels.Targets.Single();
        Assert.AreEqual(("127.0.0.1", 27443), (target.Host, target.Port));
        Assert.AreSame(Proxy, target.Proxy);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task ExecuteAsync_ThroughASocks5Proxy_DialsThroughItsUdpRelayAndOpensNoDirectChannel(ProxyKind kind)
    {
        var socks5 = Proxy with { Kind = kind };
        var connector = new FakeDatagramConnector(null);
        var tunnels = new TunnelOpeningConnector();

        TransferResult result = await new WebTransportProtocolHandler(connector, new AcceptingTlsProvider(), tunnels).ExecuteAsync(Context(socks5));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsEmpty(connector.Opens);
        ConnectTarget target = tunnels.Targets.Single();
        Assert.AreEqual(("127.0.0.1", 27443), (target.Host, target.Port));
        Assert.AreSame(socks5, target.Proxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxyWithAProxyDatagramConnector_DialsThroughIt()
    {
        var connector = new ProxyDatagramConnector();

        TransferResult result = await new WebTransportProtocolHandler(connector, new AcceptingTlsProvider()).ExecuteAsync(Context(Proxy));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Opens);
    }

    [TestMethod]
    public async Task ExecuteAsync_ADialGivenThroughAProxy_FailsWithExit97WithoutDialling()
    {
        var dials = 0;
        var handler = new WebTransportProtocolHandler((_, _, _) =>
        {
            dials++;
            throw new InvalidOperationException("never dialled");
        });

        TransferResult result = await handler.ExecuteAsync(Context(Proxy));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual(0, dials);
    }

    private static TransferContext Context(ProxyEndpoint proxy) => new()
    {
        Url = CurlUrl.Parse("webtransport://127.0.0.1:27443/ep1"),
        Output = new MemoryStream(),
        PostData = "GET hello.txt"u8.ToArray(),
        Proxy = proxy,
    };

    /// <summary>A datagram connector that reaches targets through a proxy, as <c>--masque</c>'s does, and fails every open.</summary>
    private sealed class ProxyDatagramConnector : IProxyDatagramConnector
    {
        public int Opens { get; private set; }

        public bool ProxyResolvesHostNames => true;

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
        {
            Opens++;
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "refused"));
        }
    }

    /// <summary>curl's connector as the handler sees it: records each CONNECT-UDP tunnel asked for and refuses it as a proxy's 403 does.</summary>
    private sealed class TunnelOpeningConnector : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403"));
        }
    }
}
