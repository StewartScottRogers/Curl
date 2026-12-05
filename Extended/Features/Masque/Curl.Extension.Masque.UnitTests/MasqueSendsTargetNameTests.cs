using Curl.Extension.Masque.Tunnel;
using Curl.Extension.Masque.Wire;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Masque;

/// <summary>
/// EXT-150 (BL-6380): a CONNECT-UDP tunnel lets the proxy resolve the target's name (RFC 9298 section 2 allows
/// <c>target_host</c> to be a DNS name), so <c>--masque</c> tells curl's QUIC dialer not to resolve it locally and
/// the upgrade carries the name, as TFTP's already does. A CONNECT-IP tunnel needs an address, so it does not.
/// </summary>
[TestClass]
public sealed class MasqueSendsTargetNameTests
{
    private const string Template = "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}";

    [TestMethod]
    public void DatagramConnectorOver_ConnectUdp_IsAProxyConnectorThatResolvesHostNames()
    {
        var hook = new MasqueConnectionHook(Template, MasqueTunnelKind.ConnectUdp);

        var connector = hook.DatagramConnectorOver(new NoDatagramConnector());

        Assert.IsInstanceOfType<IProxyDatagramConnector>(connector);
        Assert.IsTrue(((IProxyDatagramConnector)connector).ProxyResolvesHostNames);
    }

    [TestMethod]
    public void DatagramConnectorOver_ConnectIp_IsAProxyConnectorThatNeedsAnAddress()
    {
        var hook = new MasqueConnectionHook("https://proxy.example/{target}/{ipproto}", MasqueTunnelKind.ConnectIp);

        var connector = (IProxyDatagramConnector)hook.DatagramConnectorOver(new NoDatagramConnector());

        Assert.IsFalse(connector.ProxyResolvesHostNames);
    }

    [TestMethod]
    public async Task OpenAsync_HostName_SendsTheNameInTheUpgradeRequest()
    {
        var connection = new ScriptedProxyConnection();
        connection.Enqueue(MasqueProxyBytes.SwitchingProtocols("connect-udp"));
        var connector = new RecordingConnector(ConnectResult.Connected(connection));

        var result = await new MasqueDatagramConnector(connector, Template, MasqueTunnelKind.ConnectUdp)
            .OpenAsync("localhost", 39943, CancellationToken.None);

        Assert.IsNotNull(result.Channel);
        var request = MasqueUpgrade.BuildRequest(new Uri("http://127.0.0.1:39944/masque?h=localhost&p=39943"), MasqueTunnelKind.ConnectUdp);
        CollectionAssert.AreEqual(request, connection.Written);
    }

    private sealed class NoDatagramConnector : IDatagramConnector
    {
        public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken) =>
            ValueTask.FromResult(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "unused"));
    }
}
