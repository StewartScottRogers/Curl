using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// Pins which datagram connector a UDP-based protocol's transfer opens its channel through (BL-6468, BL-6469, ADR-1546):
/// a CONNECT-UDP tunnel through an HTTP or HTTPS proxy, the UDP relay of a SOCKS5 or SOCKS5h proxy, and the given
/// connector for no proxy, a SOCKS4 proxy, a connector that already proxies (<c>--masque</c>) or no tunnel connector; and
/// what each tunnel connector asks curl's connector.
/// </summary>
[TestClass]
public sealed class ProxyDatagramRouteTests
{
    private static readonly ProxyEndpoint HttpProxy = new(ProxyKind.Http, "127.0.0.1", 27605, null);

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    public void ConnectorFor_HttpProxy_GivesATunnelThroughThatProxy(ProxyKind kind)
    {
        var proxy = HttpProxy with { Kind = kind };

        IDatagramConnector routed = ProxyDatagramRoute.ConnectorFor(ContextOf(proxy), new DirectDatagramConnector(), new TunnelRecordingConnector());

        Assert.AreSame(proxy, ((HttpProxyUdpTunnelConnector)routed).Proxy);
        Assert.IsTrue(((IProxyDatagramConnector)routed).ProxyResolvesHostNames);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks4a)]
    public void ConnectorFor_Socks4Proxy_GivesTheDatagramConnector(ProxyKind kind)
    {
        var direct = new DirectDatagramConnector();

        Assert.AreSame(direct, ProxyDatagramRoute.ConnectorFor(ContextOf(HttpProxy with { Kind = kind }), direct, new TunnelRecordingConnector()));
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks5, false)]
    [DataRow(ProxyKind.Socks5Hostname, true)]
    public void ConnectorFor_Socks5Proxy_GivesItsUdpRelay(ProxyKind kind, bool proxyResolvesHostNames)
    {
        var proxy = HttpProxy with { Kind = kind };

        IDatagramConnector routed = ProxyDatagramRoute.ConnectorFor(ContextOf(proxy), new DirectDatagramConnector(), new TunnelRecordingConnector());

        Assert.AreSame(proxy, ((Socks5ProxyUdpAssociateConnector)routed).Proxy);
        Assert.AreEqual(proxyResolvesHostNames, ((IProxyDatagramConnector)routed).ProxyResolvesHostNames);
    }

    [TestMethod]
    public async Task OpenAsync_Socks5_AsksTheConnectorForAUdpTunnelToTheUnbracketedTargetThroughTheProxy()
    {
        var connector = new TunnelRecordingConnector();
        var socks = HttpProxy with { Kind = ProxyKind.Socks5Hostname };
        var events = new ConnectionOpenedCapturingTransferEvents(NoTransferEvents.Instance);

        DatagramOpenResult result = await new Socks5ProxyUdpAssociateConnector(connector, socks, events).OpenAsync("[::1]", 53, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual("::1", target.Host);
        Assert.AreEqual(53, target.Port);
        Assert.IsFalse(target.UseTls);
        Assert.AreSame(socks, target.Proxy);
        Assert.AreSame(events, target.Events);
    }

    [TestMethod]
    public async Task OpenAsync_Socks5NullHost_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () =>
            await new Socks5ProxyUdpAssociateConnector(new TunnelRecordingConnector(), HttpProxy, NoTransferEvents.Instance).OpenAsync(null!, 1, CancellationToken.None));

    [TestMethod]
    public void ConnectorFor_NoProxy_GivesTheDatagramConnector()
    {
        var direct = new DirectDatagramConnector();

        Assert.AreSame(direct, ProxyDatagramRoute.ConnectorFor(ContextOf(null), direct, new TunnelRecordingConnector()));
    }

    [TestMethod]
    public void ConnectorFor_NoTunnelConnector_GivesTheDatagramConnector()
    {
        var direct = new DirectDatagramConnector();

        Assert.AreSame(direct, ProxyDatagramRoute.ConnectorFor(ContextOf(HttpProxy), direct, null));
    }

    [TestMethod]
    public void ConnectorFor_ADatagramConnectorThatAlreadyProxies_KeepsIt()
    {
        var masque = new HttpProxyUdpTunnelConnector(new TunnelRecordingConnector(), HttpProxy, NoTransferEvents.Instance);

        Assert.AreSame(masque, ProxyDatagramRoute.ConnectorFor(ContextOf(HttpProxy), masque, new TunnelRecordingConnector()));
    }

    [TestMethod]
    public void ConnectorFor_NullContext_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => ProxyDatagramRoute.ConnectorFor(null!, new DirectDatagramConnector(), null));

    [TestMethod]
    public async Task OpenAsync_AsksTheConnectorForATunnelToTheUnbracketedTargetThroughTheProxy()
    {
        var connector = new TunnelRecordingConnector();
        var events = new ConnectionOpenedCapturingTransferEvents(NoTransferEvents.Instance);
        var tunnel = new HttpProxyUdpTunnelConnector(connector, HttpProxy, events);

        DatagramOpenResult result = await tunnel.OpenAsync("[::1]", 5683, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        ConnectTarget target = connector.Targets.Single();
        Assert.AreEqual("::1", target.Host);
        Assert.AreEqual(5683, target.Port);
        Assert.IsFalse(target.UseTls);
        Assert.AreSame(HttpProxy, target.Proxy);
        Assert.AreSame(events, target.Events);
    }

    [TestMethod]
    public async Task OpenAsync_NullHost_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () =>
            await new HttpProxyUdpTunnelConnector(new TunnelRecordingConnector(), HttpProxy, NoTransferEvents.Instance).OpenAsync(null!, 1, CancellationToken.None));

    [TestMethod]
    public async Task OpenUdpTunnelAsync_NotOverridden_FailsWithExit7()
    {
        DatagramOpenResult result = await ((IConnector)new DefaultConnector()).OpenUdpTunnelAsync(new ConnectTarget("h", 1, UseTls: false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT-UDP is not available on this connector", result.ErrorMessage);
    }

    private static TransferContext ContextOf(ProxyEndpoint? proxy) =>
        new() { Url = CurlUrl.Parse("coap://127.0.0.1/x"), Output = new MemoryStream(), Proxy = proxy };

    private sealed class DirectDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class DefaultConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class TunnelRecordingConnector : IConnector
    {
        public List<ConnectTarget> Targets { get; } = [];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            Targets.Add(target);
            return ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "recorded"));
        }
    }
}
