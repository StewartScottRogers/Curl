using System.Text;
using Curl.Extended.Protocol.Coap.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Coap.Client;

/// <summary>
/// Checks that a CoAP transfer never bypasses the proxy it was given (EXT-153, ADR-1546): through an HTTP or HTTPS
/// proxy its datagrams go in a CONNECT-UDP tunnel curl's connector opens (RFC 9298, BL-6468), through a SOCKS5 proxy in
/// its UDP relay (RFC 1928 section 7, BL-6469); through a SOCKS4 proxy, or
/// with no connector to open the tunnel, it fails with exit 97 before opening any channel; and through a datagram
/// connector that itself reaches targets through a proxy (<c>--masque</c>) it goes on.
/// </summary>
[TestClass]
public sealed class CoapProxyRefusalTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);

    private static readonly ProxyEndpoint Socks4Proxy = new(ProxyKind.Socks4, "127.0.0.1", 27605, null);

    [TestMethod]
    [DataRow("coap://127.0.0.1:27683/", "coap")]
    [DataRow("coaps://127.0.0.1/", "coaps")]
    public async Task ExecuteAsync_ThroughASocks4ProxyWithoutMasque_FailsWithExit97AndOpensNothing(string url, string scheme)
    {
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));
        var tunnels = new TunnelOpeningConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!, tunnels).ExecuteAsync(Context(url, Socks4Proxy));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual($"{scheme}:// cannot go through the proxy 127.0.0.1:27605: CoAP runs over UDP, which reaches a proxy only through an HTTP proxy's CONNECT-UDP, a SOCKS5 proxy's UDP ASSOCIATE or --masque; give an HTTP or SOCKS5 proxy, --masque, or --noproxy to connect directly", result.ErrorMessage);
        Assert.IsEmpty(connector.Opened);
        Assert.IsEmpty(tunnels.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task ExecuteAsync_ThroughASocks5Proxy_OpensItsUdpRelayToTheServerAndNoDirectChannel(ProxyKind kind)
    {
        var socks5 = Proxy with { Kind = kind };
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));
        var tunnels = new TunnelOpeningConnector(DatagramOpenResult.Failed(CurlExitCode.Proxy, "cannot complete SOCKS5 connection to 127.0.0.1. (2)"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!, tunnels).ExecuteAsync(Context("coap://127.0.0.1:27683/", socks5));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.AreEqual("cannot complete SOCKS5 connection to 127.0.0.1. (2)", result.ErrorMessage);
        Assert.IsEmpty(connector.Opened);
        ConnectTarget target = tunnels.Targets.Single();
        Assert.AreEqual(("127.0.0.1", 27683), (target.Host, target.Port));
        Assert.AreSame(socks5, target.Proxy);
    }
    [TestMethod]
    public async Task ExecuteAsync_ThroughAnHttpProxyWithNoTunnelConnector_FailsWithExit97AndOpensNothing()
    {
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!).ExecuteAsync(Context("coap://127.0.0.1:27683/", Proxy));

        Assert.AreEqual(CurlExitCode.Proxy, result.ExitCode);
        Assert.IsEmpty(connector.Opened);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAnHttpProxy_OpensAConnectUdpTunnelToTheServerAndNoDirectChannel()
    {
        var connector = new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));
        var tunnels = new TunnelOpeningConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "CONNECT-UDP tunnel failed, response 403"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!, tunnels).ExecuteAsync(Context("coap://127.0.0.1:27683/", Proxy));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        Assert.IsEmpty(connector.Opened);
        ConnectTarget target = tunnels.Targets.Single();
        Assert.AreEqual(("127.0.0.1", 27683), (target.Host, target.Port));
        Assert.AreSame(Proxy, target.Proxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_AGetThroughAnHttpProxyThatGrantsTheTunnel_WritesThePayloadWithExit0()
    {
        var channel = new ScriptedDatagramChannel((_, sent) =>
            [CoapMessageEncoding.Encode(new CoapMessage(CoapMessageType.Acknowledgement, CoapCode.Content, sent.MessageId, sent.Token, [], Encoding.ASCII.GetBytes("hello")))]);
        var tunnels = new TunnelOpeningConnector(DatagramOpenResult.Opened(channel));
        var output = new MemoryStream();

        TransferResult result = await new CoapProtocolHandler(new ScriptedDatagramConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused")), length => new byte[length], null!, tunnels)
            .ExecuteAsync(Context("coap://example.test/hello", Proxy, output));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual(CoapCode.Get, channel.Sent.Single().Code);
        Assert.AreEqual("example.test", tunnels.Targets.Single().Host);
    }

    [TestMethod]
    public async Task ExecuteAsync_ThroughAProxyWithAProxyDatagramConnector_OpensTheChannelThroughIt()
    {
        var connector = new ProxyDatagramConnector();
        var tunnels = new TunnelOpeningConnector(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));

        TransferResult result = await new CoapProtocolHandler(connector, length => new byte[length], null!, tunnels).ExecuteAsync(Context("coap://127.0.0.1:27683/", Proxy));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(1, connector.Opens);
        Assert.IsEmpty(tunnels.Targets);
    }

    private static TransferContext Context(string url, ProxyEndpoint proxy, Stream? output = null) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = output ?? new MemoryStream(),
        Proxy = proxy,
        TimeProvider = new ImmediateTimeProvider(),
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

    /// <summary>curl's connector as the handler sees it: records each CONNECT-UDP tunnel asked for and gives the scripted result.</summary>
    private sealed class TunnelOpeningConnector(DatagramOpenResult result) : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(result);
        }
    }
}
