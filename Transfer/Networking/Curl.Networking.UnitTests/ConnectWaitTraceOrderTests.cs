using System.Net;

using CountingTransferEvents = Curl.Networking.HandshakeCapturingTransferEventsTests.CountingTransferEvents;

namespace Curl.Networking;

/// <summary>
/// Pins where a connect's <c>[TIMER]</c> lines come among its filters' lines under <c>--trace-config network</c>, as curl 8.24.0 for
/// Windows wrote them (BL-7710): the sockets are collected first, then the timers are read.
/// </summary>
[TestClass]
public sealed class ConnectWaitTraceOrderTests
{
    private static readonly IPEndPoint IPv4 = new(IPAddress.Loopback, 48763);

    private static readonly IPEndPoint IPv6 = new(IPAddress.IPv6Loopback, 48763);

    [TestMethod]
    public void OneAddressUnderAConnectTimeout_ThePollRoundComesBeforeTheTimers()
    {
        // curl -sS -v --trace-config network --connect-timeout 5 http://127.0.0.1:P/
        var inner = new CountingTransferEvents();
        var events = NetworkTrace(inner, "127.0.0.1");

        events.ReportInfo("  Trying 127.0.0.1:48763...");
        events.AttemptConnected(IPv4, new IPEndPoint(IPAddress.Loopback, 58628));

        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying 127.0.0.1:48763...",
                "[TCP] Set TCP_KEEP* on fd=3",
                "[TCP] cf_socket_open() -> 0, fd=3",
                "[TCP] local address 127.0.0.1 port 58628",
                "[HAPPY-EYEBALLS] checked connect attempts: 1 ongoing, 0 inconclusive",
                "[TCP] adjust_pollset, !connected, POLLOUT fd=3",
                "[HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks",
                "[TIMER] [CONNECTTIMEOUT] expires in 5000000us",
                "[TIMER] [CONNECTTIMEOUT] gives multi timeout in 5000ms",
                "[HAPPY-EYEBALLS] attempt [CHAIN]...[!TCP]<fd=3>",
                "[TCP] connected on fd=3",
                "[HAPPY-EYEBALLS] connect attempt #0 successful",
            },
            FromTrying(inner).Take(12).ToArray());
    }

    [TestMethod]
    public void TwoFamiliesUnderAConnectTimeout_ThePollRoundComesAfterTheSecondFamilysTimerIsSet()
    {
        // curl -sS -v --trace-config network --connect-timeout 5 http://localhost:P/, the IPv6 address refusing
        var inner = new CountingTransferEvents();
        var events = NetworkTrace(inner, "localhost");

        events.RaceStarting(TimeSpan.FromMilliseconds(200));
        events.ReportInfo("  Trying [::1]:48763...");
        events.AttemptFailing(IPv6, new IPEndPoint(IPAddress.IPv6Any, 58636));

        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying [::1]:48763...",
                "[TCP] Set TCP_KEEP* on fd=3",
                "[TCP] cf_socket_open() -> 0, fd=3",
                "[TCP] local address :: port 58636",
                "[HAPPY-EYEBALLS] checked connect attempts: 1 ongoing, 0 inconclusive",
                "[HAPPY-EYEBALLS] next HAPPY_EYEBALLS timeout in 200ms",
                "[TIMER] [HAPPY_EYEBALLS] set for 200000us",
                "[TCP] adjust_pollset, !connected, POLLOUT fd=3",
                "[HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks",
                "[TIMER] [HAPPY_EYEBALLS] expires in 200000us",
                "[TIMER] [CONNECTTIMEOUT] expires in 5000000us",
                "[TIMER] [HAPPY_EYEBALLS] gives multi timeout in 200ms",
                "[TCP] poll/select error on fd=3",
            },
            FromTrying(inner));
    }

    private static ConnectAttemptTraceEvents NetworkTrace(CountingTransferEvents inner, string host) =>
        new(inner, host, tracesHappyEyeballs: true, tracesTcp: true, tracesTimer: true, tracesTimerExpiry: true, connectTimeout: TimeSpan.FromSeconds(5), runsOnWindows: true);

    private static string[] FromTrying(CountingTransferEvents inner) =>
        [.. inner.Calls.SkipWhile(line => !line.StartsWith("  Trying", StringComparison.Ordinal))];
}
