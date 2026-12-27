using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using CountingTransferEvents = Curl.Networking.HandshakeCapturingTransferEventsTests.CountingTransferEvents;

namespace Curl.Networking;

/// <summary>
/// Drives <see cref="TcpConnector.TracesSetupFilter" />, curl 8.24.0's <c>[SETUP]</c> filter lines
/// under <c>-vv</c> and <c>--trace-config setup</c>, alone and beside the <c>[DNS]</c> lines
/// (measured, BL-1103 Notes, STD-564).
/// </summary>
public sealed partial class TcpConnectorTests
{
    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupFilter_WritesCurlsSetupLinesAroundTheConnect()
    {
        // curl -s -vv http://127.0.0.1:47320/ (BL-1103 Notes).
        var events = new CountingTransferEvents();
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, new FakeTlsProvider(), new ManualTimeProvider())
        {
            TracesSetupFilter = true,
        };

        await ConnectLoggedAsync(connector, new ConnectTarget("127.0.0.1", 47320, UseTls: false) { Events = events });

        Diagnostics.Assert("call count", 5, events.Calls.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                "[SETUP] happy eyeballing to origin 127.0.0.1:47320",
                "  Trying 127.0.0.1:47320...",
                "opened",
                "[SETUP] removing connected setup filter",
                "[SETUP] destroy",
            },
            events.Calls);
    }

    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupAndDnsFilters_NestsTheDnsLinesInsideTheSetupLines()
    {
        // curl -s -v --trace-config setup,dns (the [SETUP] and [DNS] lines of -vvvv, BL-1103 Notes).
        var events = new CountingTransferEvents();
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), new FakeTcpDialer { DialOutcome = _ => new FakeConnection() }, new FakeTlsProvider(), new ManualTimeProvider())
        {
            TracesSetupFilter = true,
            TracesDnsFilter = true,
        };

        await ConnectLoggedAsync(connector, new ConnectTarget("127.0.0.1", 47313, UseTls: false) { Events = events });

        Diagnostics.Assert("call count", 13, events.Calls.Count);
        CollectionAssert.AreEqual(
            new[]
            {
                "[DNS] [A+AAAA] created DNS filter for 127.0.0.1:47313, transport=3",
                "[DNS] [A+AAAA] cf_dns_start host 127.0.0.1:47313",
                "[DNS] cache lookup 127.0.0.1:47313 queries=A+AAAA -> 0 not found",
                "[DNS] [A+AAAA] hostip_resolv started -> 0",
                "[DNS] cached entry for 127.0.0.1:47313 queries=A+AAAA",
                "[SETUP] happy eyeballing to origin 127.0.0.1:47313",
                $"[DNS] get 0th result for 127.0.0.1:47313, family={Ipv6Family}, dns=1",
                "[DNS] get 0th result for 127.0.0.1:47313, family=2, dns=1",
                "  Trying 127.0.0.1:47313...",
                "[DNS] get 1th result for 127.0.0.1:47313, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47313, family={Ipv6Family}, dns=1",
                "[DNS] get 1th result for 127.0.0.1:47313, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47313, family={Ipv6Family}, dns=1",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=0",
                "[DNS] connected filter chain below",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=1",
                "opened",
                "[DNS] removing connected setup filter",
                "[DNS] destroy",
                "[SETUP] removing connected setup filter",
                "[SETUP] destroy",
            },
            events.Calls);
    }

    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupFilterWhenTheDialIsRefused_WritesNoRemovalLines()
    {
        // curl -s -v --trace-config setup http://127.0.0.1:1/: happy eyeballing only.
        var events = new CountingTransferEvents();
        var dialer = new FakeTcpDialer { DialOutcome = _ => throw new SocketException((int)SocketError.ConnectionRefused) };
        var connector = new TcpConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider(), new ManualTimeProvider()) { TracesSetupFilter = true };

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("127.0.0.1", 1, UseTls: false) { Events = events });

        Diagnostics.Assert("exit code", CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "[SETUP] happy eyeballing to origin 127.0.0.1:1" },
            events.Calls.Where(line => line.StartsWith("[SETUP]", StringComparison.Ordinal)).ToArray());
    }
}
