using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <see cref="TcpConnector.OpenUdpTunnelAsync" /> (BL-6468): the CONNECT-UDP tunnel (RFC 9298) a UDP-based protocol
/// opens through an HTTP or HTTPS proxy, carrying each datagram as a <c>DATAGRAM</c> capsule (RFC 9297), as the tunnel
/// QUIC runs in through <c>-x</c> does.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task OpenUdpTunnelAsync_ThroughAnHttpProxy_SendsTheConnectUdpRequestAndCarriesDatagramsAsCapsules()
    {
        var proxy = new EchoingUdpTunnelProxyConnection(UpgradeReply);
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("proxy", "http://proxy.example:3128, answering 101 and echoing the tunnel");

        var result = await TunnelConnector(_ => proxy).OpenUdpTunnelAsync(new ConnectTarget("coap.test", 5683, UseTls: false) { Proxy = TunnelHttpProxy, Events = events }, CancellationToken.None);

        Diagnostics.Act("request head", proxy.RequestHead);
        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(
            "GET http://proxy.example:3128/.well-known/masque/udp/coap.test/5683/ HTTP/1.1\r\n"
                + "Host: proxy.example:3128\r\nUser-Agent: curl/8.23.0\r\nProxy-Connection: Keep-Alive\r\n"
                + "Connection: Upgrade\r\nUpgrade: connect-udp\r\nCapsule-Protocol: ?1\r\n\r\n",
            proxy.RequestHead);
        CollectionAssert.Contains(events.Info, "CONNECT-UDP tunnel established, response 101");
        await using var channel = result.Channel!;
        Assert.AreEqual(new IPEndPoint(TunnelProxyAddress, 3128), channel.ServerEndPoint);

        await channel.SendAsync(new byte[] { 1, 2, 3 }, new DnsEndPoint("coap.test", 5683), CancellationToken.None);
        var buffer = new byte[16];
        var received = await channel.ReceiveAsync(buffer, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 0x00, 0x04, 0x00, 1, 2, 3 }, proxy.WrittenAfterHead);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, buffer[..received.Length]);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_WhenTheProxyRefusesTheTunnel_FailsWithExit7AndDisposesTheConnection()
    {
        var proxy = new CapsuleQuicProxyConnection("HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\n\r\n", null);
        Diagnostics.Arrange("proxy reply", "403 Forbidden");

        var result = await TunnelConnector(_ => proxy).OpenUdpTunnelAsync(new ConnectTarget("coap.test", 5683, UseTls: false) { Proxy = TunnelHttpProxy }, CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("CONNECT-UDP tunnel failed, response 403", result.ErrorMessage);
        Assert.IsNull(result.Channel);
        Assert.IsTrue(proxy.IsDisposed);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(ProxyKind.Socks4)]
    public async Task OpenUdpTunnelAsync_WithoutAnHttpOrSocks5Proxy_FailsWithExit7AndDialsNothing(ProxyKind? kind)
    {
        var dials = 0;
        var target = new ConnectTarget("coap.test", 5683, UseTls: false) { Proxy = kind is { } socks ? TunnelHttpProxy with { Kind = socks } : null };
        Diagnostics.Arrange("proxy", kind?.ToString() ?? "none");

        var result = await TunnelConnector(_ =>
        {
            dials++;
            return new FakeConnection();
        }).OpenUdpTunnelAsync(target, CancellationToken.None);

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("A UDP tunnel to coap.test:5683 needs an HTTP, HTTPS or SOCKS5 proxy", result.ErrorMessage);
        Assert.AreEqual(0, dials);
    }

    [TestMethod]
    public async Task OpenUdpTunnelAsync_NullTarget_Throws() =>
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(async () => await TunnelConnector(_ => new FakeConnection()).OpenUdpTunnelAsync(null!, CancellationToken.None));
}
