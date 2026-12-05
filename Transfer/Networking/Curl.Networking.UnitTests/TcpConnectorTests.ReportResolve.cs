using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-6136: <see cref="TcpConnector.ReportResolveAsync" /> reports a name's resolve and DNS cache lines without
/// dialling it, for a TFTP transfer's SOCKS proxy.
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task ReportResolveAsync_TwiceThroughAPool_ReportsTheResolvedLinesThenTheDnsCacheLine()
    {
        // Measured (BL-6136): curl 8.22.0 -sS -v -x socks5h://localhost:1 tftp://127.0.0.1:1/x tftp://127.0.0.1:1/y.
        var resolver = new FakeDnsResolver(IPAddress.IPv6Loopback, Loopback);
        await using var pool = new PoolingConnector(CreateConnectorOver(resolver, new DnsCache()), new ManualTimeProvider());
        var first = new RecordingTransferEvents();
        var second = new RecordingTransferEvents();

        await pool.ReportResolveAsync("localhost", 1, first, CancellationToken.None);
        await pool.ReportResolveAsync("localhost", 1, second, CancellationToken.None);

        string[] resolvedLines = ["Host localhost:1 was resolved.", "IPv6: ::1", "IPv4: 127.0.0.1"];
        CollectionAssert.AreEqual(resolvedLines, first.Info);
        CollectionAssert.AreEqual(new[] { "Hostname localhost was found in DNS cache" }.Concat(resolvedLines).ToArray(), second.Info);
        CollectionAssert.AreEqual(new[] { "localhost" }, resolver.ResolvedHosts);
    }

    [TestMethod]
    public async Task ReportResolveAsync_PoolOverAnotherConnector_ReportsNothing()
    {
        var resolver = new FakeDnsResolver(Loopback);
        await using var inner = new PoolingConnector(CreateConnectorOver(resolver, new DnsCache()), new ManualTimeProvider());
        await using var pool = new PoolingConnector(inner, new ManualTimeProvider());
        var events = new RecordingTransferEvents();

        await pool.ReportResolveAsync("localhost", 1, events, CancellationToken.None);

        Assert.IsEmpty(events.Info);
        Assert.IsEmpty(resolver.ResolvedHosts);
    }
}
