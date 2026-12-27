using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Certificates;

/// <summary>Pins ADR-1828 (BL-7238): a check's own lookups go through the option group's tunnel, or are refused.</summary>
[TestClass]
public sealed class CertificateCheckTunnelTests
{
    private static readonly ExtensionOption Check = new("example-check", ExtensionOptionArgument.None, "Check the chain");

    private static readonly ExtensionOption Tunnel = new("example-tunnel", ExtensionOptionArgument.None, "Connect through a tunnel");

    private readonly LookingUpHook check = new();

    private readonly CurlTransport curl = new();

    [TestMethod]
    public void LookUpThroughTunnelOf_ATunnel_HandsEachCheckTheTunnelsConnectorsOverCurls()
    {
        TunnelHook tunnel = new(opensTunnel: true);

        Checks().LookUpThroughTunnelOf(HooksOf(tunnel), curl, curl, curl);

        Assert.AreSame(tunnel.Transport, check.GivenTunnel!.Connector);
        Assert.AreSame(tunnel.Transport, check.GivenTunnel.DatagramConnector);
        Assert.AreSame(curl, tunnel.GivenConnector);
    }

    [TestMethod]
    public async Task LookUpThroughTunnelOf_ATunnelKeepingCurlsDatagrams_GivesTheChecksNoDatagramPath()
    {
        Checks().LookUpThroughTunnelOf(HooksOf(new PlainHook(reachesOneEndpointOnly: false)), curl, curl, curl);

        DatagramOpenResult opened = await check.GivenTunnel!.DatagramConnector.OpenAsync("192.0.2.53", 53, CancellationToken.None);

        Assert.IsNull(opened.Channel);
    }

    [TestMethod]
    public void NoTunnel_LeavesTheChecksToLookUpDirectly()
    {
        CertificateCheckHooks checks = Checks();
        ConnectionHooks keepsCurls = HooksOf(new TunnelHook(opensTunnel: false));

        checks.LookUpThroughTunnelOf(ConnectionHooks.None, curl, curl, curl);
        checks.LookUpThroughTunnelOf(keepsCurls, curl, curl, curl);

        Assert.AreSame(checks, checks.RefusingLookupsBesideTunnelOf(ConnectionHooks.None));
        Assert.AreSame(checks, checks.RefusingLookupsBesideTunnelOf(keepsCurls));
        Assert.IsNull(check.GivenTunnel);
        Assert.ThrowsExactly<ArgumentNullException>(() => checks.LookUpThroughTunnelOf(null!, curl, curl, curl));
        Assert.ThrowsExactly<ArgumentNullException>(() => checks.RefusingLookupsBesideTunnelOf(null!));
    }

    [TestMethod]
    public async Task RefusingLookupsBesideTunnelOf_ATunnel_HandsEachCheckConnectorsThatOpenNothing()
    {
        CertificateCheckHooks checks = Checks();

        Assert.AreSame(checks, checks.RefusingLookupsBesideTunnelOf(HooksOf(new TunnelHook(opensTunnel: true))));

        ConnectResult connected = await check.GivenTunnel!.Connector.ConnectAsync(new ConnectTarget("192.0.2.53", 53, UseTls: false), CancellationToken.None);
        DatagramOpenResult opened = await check.GivenTunnel.DatagramConnector.OpenAsync("192.0.2.53", 53, CancellationToken.None);
        Assert.IsNull(connected.Connection);
        Assert.AreEqual(CurlExitCode.CouldntConnect, connected.ExitCode);
        Assert.IsNull(opened.Channel);
        Assert.AreEqual(CurlExitCode.CouldntConnect, opened.ExitCode);
    }

    [TestMethod]
    public void LookingUpThroughProxyOf_ASelector_HandsItToEachCheck()
    {
        EndpointProxySelector selector = EndpointProxySelection.Always(null);
        CertificateCheckHooks checks = Checks();

        Assert.AreSame(checks, checks.LookingUpThroughProxyOf(selector));

        Assert.AreSame(selector, check.GivenSelector);
        Assert.ThrowsExactly<ArgumentNullException>(() => checks.LookingUpThroughProxyOf(null!));
    }

    [TestMethod]
    public async Task CarryingStreamsOnly_AConnector_KeepsItAndRefusesDatagrams()
    {
        CertificateCheckTunnel path = CertificateCheckTunnel.CarryingStreamsOnly(curl);

        DatagramOpenResult opened = await path.DatagramConnector.OpenAsync("192.0.2.53", 53, CancellationToken.None);

        Assert.AreSame(curl, path.Connector);
        Assert.IsNull(opened.Channel);
    }

    [TestMethod]
    public void LookUpThrough_ACheckThatOpensNothing_ChangesNothing()
    {
        ICertificateCheckHook passive = new PassiveHook();

        passive.LookUpThrough(new CertificateCheckTunnel(curl, curl));
        passive.LookUpThroughProxyOf(EndpointProxySelection.Always(null));

        Assert.AreSame(Check, passive.Option);
    }

    [TestMethod]
    public void OpensTunnel_IsSoUnlessTheHookReachesOneEndpointOrSaysNot()
    {
        Assert.IsTrue(((IConnectionHook)new PlainHook(false)).OpensTunnel);
        Assert.IsFalse(((IConnectionHook)new PlainHook(true)).OpensTunnel);
        Assert.IsTrue(HooksOf(new TunnelHook(opensTunnel: true)).OpensTunnel);
        Assert.IsFalse(HooksOf(new TunnelHook(opensTunnel: false)).OpensTunnel);
        Assert.IsFalse(ConnectionHooks.None.OpensTunnel);
    }

    private static ConnectionHooks HooksOf(IConnectionHook hook) => ConnectionHooks.ActivatedBy(ExtensionOptionValues.None, [_ => hook]);

    private CertificateCheckHooks Checks() => CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => check]);

    private sealed class LookingUpHook : ICertificateCheckHook
    {
        public ExtensionOption Option => Check;

        public CertificateCheckTunnel? GivenTunnel { get; private set; }

        public EndpointProxySelector? GivenSelector { get; private set; }

        public void LookUpThrough(CertificateCheckTunnel tunnel) => GivenTunnel = tunnel;

        public void LookUpThroughProxyOf(EndpointProxySelector selectProxy) => GivenSelector = selectProxy;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never checks");
    }

    private sealed class PassiveHook : ICertificateCheckHook
    {
        public ExtensionOption Option => Check;

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never checks");
    }

    private sealed class PlainHook(bool reachesOneEndpointOnly) : IConnectionHook
    {
        public ExtensionOption Option => Tunnel;

        public bool ReachesOneEndpointOnly => reachesOneEndpointOnly;

        public IConnector ConnectorOver(IConnector curlConnector) => curlConnector;
    }

    private sealed class TunnelHook(bool opensTunnel) : IConnectionHook
    {
        public ExtensionOption Option => Tunnel;

        public bool OpensTunnel => opensTunnel;

        public CurlTransport Transport { get; } = new();

        public IConnector? GivenConnector { get; private set; }

        public IConnector ConnectorOver(IConnector curlConnector)
        {
            GivenConnector = curlConnector;
            return Transport;
        }

        public IDatagramConnector DatagramConnectorOver(IDatagramConnector curlDatagramConnector) => Transport;
    }

    private sealed class CurlTransport : IConnector, IDatagramConnector, ITlsProvider
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never connects");

        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never opens");

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }
}
