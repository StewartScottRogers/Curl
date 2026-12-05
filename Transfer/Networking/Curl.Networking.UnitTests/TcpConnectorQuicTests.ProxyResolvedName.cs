using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// EXT-150 (BL-6380): QUIC through a datagram connector whose proxy resolves host names (<c>--masque</c>'s
/// CONNECT-UDP, RFC 9298) hands the connector the target's name and resolves nothing locally, so the local
/// resolver never sees the name; an IP literal goes the same way (EXT-151, BL-6412); a connector whose proxy needs an address resolves it as before.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatResolvesNames_HandsItTheNameAndResolvesNothing()
    {
        var resolver = new FakeDnsResolver(IPAddress.Loopback);
        var proxy = new RecordingProxyDatagramConnector(new QuicServerChannelOpener { ServerFor = _ => Server() });
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(ProxyResolvedConnector(proxy, resolver), Target(events));

        Diagnostics.Act("opened", string.Join(", ", proxy.Opened));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        Assert.AreEqual("h3", connection.ApplicationProtocol);
        CollectionAssert.AreEqual(new[] { "quic.test:443" }, proxy.Opened);
        Assert.IsEmpty(resolver.ResolvedHosts);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("  Trying", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatResolvesNames_ANameTheLocalResolverLacksStillReachesTheProxy()
    {
        var resolver = new FakeDnsResolver(IPAddress.Loopback) { HostsWithNoAddress = new HashSet<string> { "quic.test" } };
        var proxy = new RecordingProxyDatagramConnector(new QuicServerChannelOpener())
        {
            Refusal = DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "MASQUE proxy refused the connect-udp upgrade with status 403"),
        };

        var result = await ConnectMultiplexedAsync(ProxyResolvedConnector(proxy, resolver), Target());

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("MASQUE proxy refused the connect-udp upgrade with status 403", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "quic.test:443" }, proxy.Opened);
        Assert.IsEmpty(resolver.ResolvedHosts);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatResolvesNames_AnIpLiteralGoesAsTheAddress()
    {
        var proxy = new RecordingProxyDatagramConnector(new QuicServerChannelOpener { ServerFor = _ => Server() });
        var target = new ConnectTarget("127.0.0.1", 443, UseTls: true) { Events = NoTransferEvents.Instance, PoolScheme = "https" };

        var result = await ConnectMultiplexedAsync(ProxyResolvedConnector(proxy, new FakeDnsResolver(IPAddress.Loopback)), target);
        Diagnostics.Act("opened", string.Join(", ", proxy.Opened));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        CollectionAssert.AreEqual(new[] { "127.0.0.1:443" }, proxy.Opened);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatResolvesNames_AnIpLiteralTheProxyRefusesFailsWithTheProxysExitCode()
    {
        var proxy = new RecordingProxyDatagramConnector(new QuicServerChannelOpener())
        {
            Refusal = DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "MASQUE proxy closed the connection before answering the connect-udp upgrade"),
        };
        var target = new ConnectTarget("127.0.0.1", 443, UseTls: true) { Events = NoTransferEvents.Instance, PoolScheme = "https" };

        var result = await ConnectMultiplexedAsync(ProxyResolvedConnector(proxy, new FakeDnsResolver(IPAddress.Loopback)), target);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("MASQUE proxy closed the connection before answering the connect-udp upgrade", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatNeedsAnAddress_ResolvesTheNameAndHandsItTheAddress()
    {
        var resolver = new FakeDnsResolver(IPAddress.Loopback);
        var proxy = new RecordingProxyDatagramConnector(new QuicServerChannelOpener { ServerFor = _ => Server() }) { ProxyResolvesHostNames = false };

        var result = await ConnectMultiplexedAsync(ProxyResolvedConnector(proxy, resolver), Target());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        CollectionAssert.AreEqual(new[] { "127.0.0.1:443" }, proxy.Opened);
        CollectionAssert.AreEqual(new[] { "quic.test" }, resolver.ResolvedHosts);
    }

    private static TcpConnector ProxyResolvedConnector(IDatagramConnector proxy, FakeDnsResolver resolver)
    {
        var clock = new SteppingTimeProvider(100);
        return new(
            resolver,
            new FakeTcpDialer { DialOutcome = _ => new FakeConnection() },
            new FakeTlsProvider(),
            clock,
            quicDialer: new QuicDialer(new DatagramConnectorUdpChannelOpener(proxy), new TlsClientOptions(Insecure: true), true, clock, SystemTlsRandomSource.Instance));
    }
}
