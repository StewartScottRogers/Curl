using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A name answered from a negative DNS cache entry writes <c>Negative DNS entry</c> once a transfer,
/// by the TCP attempt under <c>--http3</c> and by the QUIC one under <c>--http3-only</c>, as curl.se's
/// curl 8.18.0 ngtcp2 build writes it (measured, BL-6161, ADR-1516).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private const string NegativeEntry = "Negative DNS entry";

    [TestMethod]
    public async Task ConnectAsync_AfterAQuicConnectAnsweredFromANegativeEntry_WritesNegativeDnsEntryOnce()
    {
        var events = new RecordingTransferEvents();
        var connector = UnresolvingConnector("quic.test", "h2");
        var target = Target(events);
        // The first transfer's two look-ups keep the negative entry.
        await ConnectMultiplexedAsync(connector, target);
        await ConnectAsync(connector, target);
        events.Info.Clear();
        Diagnostics.Arrange("second attempt version", "h2");

        var quic = await ConnectMultiplexedAsync(connector, target);
        var tcp = await ConnectAsync(connector, target);

        ActEvents(events);
        Diagnostics.Assert("negative entry lines", 1, events.Info.Count(line => line == NegativeEntry));
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, quic.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, tcp.ExitCode);
        CollectionAssert.AreEqual(
            new[] { NegativeEntry, "Could not resolve host: quic.test", "Could not resolve: quic.test:443", "Could not resolve: quic.test" },
            events.Info);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithNoSecondAttemptAnsweredFromANegativeEntry_WritesNegativeDnsEntry()
    {
        var events = new RecordingTransferEvents();
        var connector = UnresolvingConnector("quic.test", null);
        var target = Target(events);
        await ConnectMultiplexedAsync(connector, target);
        await ConnectMultiplexedAsync(connector, target);
        events.Info.Clear();
        Diagnostics.Arrange("second attempt version", null);

        var quic = await ConnectMultiplexedAsync(connector, target);

        ActEvents(events);
        Diagnostics.Assert("first line", NegativeEntry, events.Info[0]);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, quic.ExitCode);
        CollectionAssert.AreEqual(
            new[] { NegativeEntry, "Could not resolve host: quic.test", "Could not resolve: quic.test:443", "Could not resolve: quic.test" },
            events.Info);
    }

    [TestMethod]
    [DataRow("h2")]
    [DataRow(null)]
    public async Task ConnectMultiplexedAsync_ThroughAProxyAnsweredFromANegativeEntry_WritesNegativeDnsEntryOnceATransfer(string? secondAttemptVersion)
    {
        var events = new RecordingTransferEvents();
        var connector = UnresolvingConnector("proxy.example", secondAttemptVersion);
        var target = Target(events) with { Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.example", 3128, null) };
        await TransferAsync(connector, target, secondAttemptVersion);
        await TransferAsync(connector, target, secondAttemptVersion);
        events.Info.Clear();
        Diagnostics.Arrange("second attempt version", secondAttemptVersion);

        await TransferAsync(connector, target, secondAttemptVersion);

        ActEvents(events);
        Diagnostics.Assert("negative entry lines", 1, events.Info.Count(line => line == NegativeEntry));
        Assert.ContainsSingle(line => line == NegativeEntry, events.Info);
    }

    // The QUIC attempt and, under --http3, the TCP attempt that follows its failure.
    private async Task TransferAsync(TcpConnector connector, ConnectTarget target, string? secondAttemptVersion)
    {
        await ConnectMultiplexedAsync(connector, target);
        if (secondAttemptVersion is not null)
        {
            await ConnectAsync(connector, target);
        }
    }

    private static TcpConnector UnresolvingConnector(string unresolvedHost, string? secondAttemptVersion)
    {
        var clock = new ManualTimeProvider();
        return new TcpConnector(
            new FakeDnsResolver(IPAddress.Loopback) { HostsWithNoAddress = new HashSet<string> { unresolvedHost } },
            new FakeTcpDialer { DialOutcome = _ => new FakeConnection() },
            new FakeTlsProvider(),
            clock,
            quicDialer: new QuicDialer(new QuicServerChannelOpener(), new TlsClientOptions(Insecure: true), true, clock, SystemTlsRandomSource.Instance))
        {
            HttpsConnectSecondAttemptVersion = secondAttemptVersion,
        };
    }
}
