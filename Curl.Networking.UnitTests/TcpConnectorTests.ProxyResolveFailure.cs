using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The <c>-v</c> lines <see cref="TcpConnector" /> writes when a tunnelling or SOCKS proxy, a SOCKS destination,
/// a CONNECT-UDP proxy or a QUIC destination does not resolve (measured on curl 8.22.0, BL-6161).
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    [DataRow(ProxyKind.Http, 3128)]
    [DataRow(ProxyKind.Https, 443)]
    [DataRow(ProxyKind.Socks4, 1080)]
    [DataRow(ProxyKind.Socks4a, 1080)]
    [DataRow(ProxyKind.Socks5, 1080)]
    [DataRow(ProxyKind.Socks5Hostname, 1080)]
    public async Task ConnectAsync_ThroughAProxyThatDoesNotResolve_WritesTheResolveFailureLinesAndFromTheThirdANegativeEntry(ProxyKind kind, int port)
    {
        // curl 8.22.0 -s -v -p -x http://t.invalid:3128 http://a.test/ (three times), and -x socks4://,
        // socks4a://, socks5:// and socks5h://t.invalid:1080: exit 5 and these lines.
        var connector = CreateConnector(new FakeDnsResolver(), new FakeTcpDialer(), new FakeTlsProvider());
        var target = new ConnectTarget("a.test", 80, UseTls: false) { Proxy = new ProxyEndpoint(kind, "t.invalid", port, null) };
        var first = new RecordingTransferEvents();
        var third = new RecordingTransferEvents();

        var result = await ConnectLoggedAsync(connector, target with { Events = first });
        await ConnectLoggedAsync(connector, target);
        await ConnectLoggedAsync(connector, target with { Events = third });

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("Could not resolve proxy: t.invalid", result.ErrorMessage);
        CollectionAssert.AreEqual(LookUpFailedLines("proxy", "t.invalid", port), first.Info.ToArray());
        CollectionAssert.AreEqual(NegativeEntryLines("proxy", "t.invalid", port), third.Info.ToArray());
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks5)]
    public async Task ConnectAsync_ThroughSocksToAHostThatDoesNotResolve_WritesTheResolveFailureLinesAndNoOtherFailureLine(ProxyKind kind)
    {
        // curl 8.22.0 -s -v -x socks4://127.0.0.1:P http://q.invalid/ (and socks5://) -> exit 6 and, after
        // Trying: Could not resolve host twice, Could not resolve: q.invalid:80, closing connection.
        var events = new RecordingTransferEvents();
        var resolver = new FakeDnsResolver(Loopback) { HostsWithNoAddress = new HashSet<string> { "q.invalid" } };

        var (result, _) = await ConnectThroughSocksAsync(kind, "q.invalid", [0x05, 0x00], resolver: resolver, events: events);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.AreEqual(LookUpFailedLines("host", "q.invalid", 8080), LinesFromTheResolveFailure(events));
    }

    [TestMethod]
    public async Task ConnectAsync_ThroughSocks4ToAHostWithOnlyAnIpv6Address_WritesTheResolveFailureLines()
    {
        // SOCKS4 sends an IPv4 address only, so an IPv6-only answer is no answer.
        var events = new RecordingTransferEvents();
        var resolver = new FakeDnsResolver(IPAddress.IPv6Loopback);

        var (result, _) = await ConnectThroughSocksAsync(ProxyKind.Socks4, "six.test", [], resolver: resolver, events: events);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.AreEqual(LookUpFailedLines("host", "six.test", 8080), LinesFromTheResolveFailure(events));
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow("h2", false)]
    public async Task ConnectMultiplexedAsync_ToAHostThatDoesNotResolve_WritesTheLinesOnlyWhenNoTcpAttemptFollows(string? secondAttemptVersion, bool writesLines)
    {
        // --http3-only writes them; under --http3 the TCP attempt's resolve does, so once a transfer.
        var connector = QuicConnectorResolvingNothing(secondAttemptVersion);
        var events = new RecordingTransferEvents();

        var result = await connector.ConnectMultiplexedAsync(new ConnectTarget("q.invalid", 443, UseTls: true) { Events = events }, CancellationToken.None);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        CollectionAssert.AreEqual(writesLines ? LookUpFailedLines("host", "q.invalid", 443) : [], events.Info.ToArray());
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_AfterATcpFirstAttempt_WritesNoResolveFailureLines()
    {
        var connector = QuicConnectorResolvingNothing(secondAttemptVersion: null);
        var events = new RecordingTransferEvents();

        var result = await connector.ConnectMultiplexedAsync(
            new ConnectTarget("q.invalid", 443, UseTls: true) { Events = events, TcpFirstAttemptVersion = "h2" },
            CancellationToken.None);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.IsEmpty(events.Info);
    }

    [TestMethod]
    [DataRow(null, true)]
    [DataRow("h2", false)]
    public async Task ConnectMultiplexedAsync_ThroughAProxyThatDoesNotResolve_WritesTheLinesOnlyWhenNoTcpAttemptFollows(string? secondAttemptVersion, bool writesLines)
    {
        var connector = QuicConnectorResolvingNothing(secondAttemptVersion);
        var events = new RecordingTransferEvents();
        var target = new ConnectTarget("a.test", 443, UseTls: true)
        {
            Events = events,
            Proxy = new ProxyEndpoint(ProxyKind.Http, "t.invalid", 3128, null),
        };

        var result = await connector.ConnectMultiplexedAsync(target, CancellationToken.None);

        Diagnostics.Assert("result.ExitCode", CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntResolveProxy, result.ExitCode);
        Assert.AreEqual("Could not resolve proxy: t.invalid", result.ErrorMessage);
        CollectionAssert.AreEqual(writesLines ? LookUpFailedLines("proxy", "t.invalid", 3128) : [], events.Info.ToArray());
    }

    private static TcpConnector QuicConnectorResolvingNothing(string? secondAttemptVersion)
    {
        var clock = new ManualTimeProvider();
        return new TcpConnector(
            new FakeDnsResolver(),
            new FakeTcpDialer(),
            new FakeTlsProvider(),
            clock,
            quicDialer: new QuicDialer(new UdpChannelOpener(), new TlsClientOptions(Insecure: true), clock))
        {
            HttpsConnectSecondAttemptVersion = secondAttemptVersion,
        };
    }

    private static string[] LinesFromTheResolveFailure(RecordingTransferEvents events) =>
        events.Info.SkipWhile(line => !line.StartsWith("Could not resolve", StringComparison.Ordinal)).ToArray();

    private static string[] LookUpFailedLines(string subject, string host, int port) =>
        [$"Could not resolve {subject}: {host}", $"Could not resolve {subject}: {host}", $"Could not resolve: {host}:{port}"];

    private static string[] NegativeEntryLines(string subject, string host, int port) =>
        ["Negative DNS entry", $"Could not resolve {subject}: {host}", $"Could not resolve: {host}:{port}", $"Could not resolve: {host}"];
}
