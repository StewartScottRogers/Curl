using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// EXT-172 (BL-6529): a CONNECT-UDP reply that does not upgrade to <c>connect-udp</c> fails the tunnel an extension
/// opens (RFC 9298 section 3.3), with exit 7 and no datagram sent.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", 200)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\n\r\n", 101)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: websocket\r\n\r\n", 101)]
    public async Task OpenUdpTunnelAsync_WhenTheReplyDoesNotUpgradeToConnectUdp_FailsWithExit7AndOpensNoChannel(string reply, int status)
    {
        var proxy = new CapsuleQuicProxyConnection(reply, null);
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("proxy reply", reply);

        var result = await TunnelConnector(_ => proxy).OpenUdpTunnelAsync(new ConnectTarget("coap.test", 5683, UseTls: false) { Proxy = TunnelHttpProxy, Events = events }, CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual($"CONNECT-UDP tunnel failed, response {status}", result.ErrorMessage);
        Assert.IsNull(result.Channel);
        Assert.IsTrue(proxy.IsDisposed);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\nUpgrade: connect-udp\r\n\r\n", true)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nconnection: keep-alive, UPGRADE\r\nupgrade: CONNECT-UDP\r\n\r\n", true)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nUpgrade: connect-udp\r\n\r\n", false)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nConnection: Upgrade\r\n\r\n", false)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nConnection: close\r\nUpgrade: connect-udp\r\n\r\n", false)]
    [DataRow("HTTP/1.1 200 OK\r\nConnection: Upgrade\r\nUpgrade: connect-udp\r\n\r\n", false)]
    public void UpgradesToConnectUdp_NeedsA101WithBothFields(string head, bool expected)
    {
        var status = int.Parse(head.Substring(9, 3), System.Globalization.CultureInfo.InvariantCulture);
        var reply = new HttpProxyTunnelReply(status, null) { Head = Encoding.Latin1.GetBytes(head) };
        Diagnostics.Arrange("head", head);

        Diagnostics.Assert("upgrades", expected, reply.UpgradesToConnectUdp);
        Assert.AreEqual(expected, reply.UpgradesToConnectUdp);
    }

    [TestMethod]
    public void UpgradesToConnectUdp_ForAReplyCurlGivesUpOn_IsFalse() =>
        Assert.IsFalse(HttpProxyTunnelReply.Failed("cut short").UpgradesToConnectUdp);
}
