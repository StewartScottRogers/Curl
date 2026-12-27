using CountingTransferEvents = Curl.Networking.HandshakeCapturingTransferEventsTests.CountingTransferEvents;

namespace Curl.Networking;

/// <summary>
/// Pins the <c>[DNS] get Nth result</c>, cache look-up, resolver and <c>probe done</c> lines to curl 8.24.0's
/// (measured, BL-7454 Notes).
/// </summary>
[TestClass]
public sealed class DnsAddressRequestTraceTests
{
    [TestMethod]
    [DataRow(true, false, 23)]
    [DataRow(false, true, 30)]
    [DataRow(false, false, 10)]
    public void Ipv6FamilyNumber_GivesThePlatformsNumber(bool onWindows, bool onMacOs, int expected) =>
        Assert.AreEqual(expected, DnsAddressRequestTrace.Ipv6FamilyNumber(onWindows, onMacOs));

    [TestMethod]
    public void RequestLines_ForBothFamiliesRefused_AlternateAsCurls()
    {
        // curl 8.24.0 -v --trace-config dns http://localhost:P/ (refused at ::1 and 127.0.0.1).
        var trace = new DnsAddressRequestTrace("localhost", 9, ipv6Family: 10);
        List<string> lines = [];

        foreach (var text in (string[])["IPv6: ::1", "IPv4: 127.0.0.1", "  Trying [::1]:9...", "connect to ::1 port 9 failed", "  Trying 127.0.0.1:9...", "connect to 127.0.0.1 port 9 failed", "other"])
        {
            lines.AddRange(trace.Before(text));
            lines.Add(text);
            lines.AddRange(trace.After(text));
        }

        CollectionAssert.AreEqual(
            new[]
            {
                "IPv6: ::1",
                "IPv4: 127.0.0.1",
                "[DNS] get 0th result for localhost:9, family=10, dns=1",
                "  Trying [::1]:9...",
                "[DNS] get 0th result for localhost:9, family=2, dns=1",
                "[DNS] get 0th result for localhost:9, family=2, dns=1",
                "connect to ::1 port 9 failed",
                "[DNS] get 0th result for localhost:9, family=2, dns=1",
                "[DNS] get 0th result for localhost:9, family=2, dns=1",
                "  Trying 127.0.0.1:9...",
                "[DNS] get 1th result for localhost:9, family=2, dns=1",
                "[DNS] get 1th result for localhost:9, family=10, dns=1",
                "[DNS] get 1th result for localhost:9, family=2, dns=1",
                "[DNS] get 1th result for localhost:9, family=10, dns=1",
                "connect to 127.0.0.1 port 9 failed",
                "[DNS] get 1th result for localhost:9, family=10, dns=1",
                "[DNS] get 1th result for localhost:9, family=2, dns=1",
                "other",
            },
            lines);
    }

    [TestMethod]
    public void RequestLines_ForAListWithNoAddressOfAFamily_AsksTheOtherNext()
    {
        var trace = new DnsAddressRequestTrace("h", 9, ipv6Family: 10);
        trace.After("IPv6: (none)");
        trace.After("IPv4: 192.0.2.1, 192.0.2.2");

        CollectionAssert.AreEqual(
            new[] { "[DNS] get 0th result for h:9, family=10, dns=1", "[DNS] get 0th result for h:9, family=2, dns=1" },
            trace.Before("  Trying 192.0.2.1:9...").ToArray());
        CollectionAssert.AreEqual(
            new[] { "[DNS] get 1th result for h:9, family=2, dns=1", "[DNS] get 1th result for h:9, family=2, dns=1" },
            trace.After("  Trying 192.0.2.1:9...").ToArray());
    }

    [TestMethod]
    [DataRow(true, "Host h:9 was resolved.", "[DNS] [DoH] probe done|[DNS] cached entry for h:9 queries=A+AAAA|[DNS] [DoH] probe done|[DNS] [A+AAAA] resolve complete for h:9|[DNS] cached entry for h:9 queries=A+AAAA|Host h:9 was resolved.")]
    [DataRow(false, "Host h:9 was resolved.", "[DNS] [A+AAAA] resolve complete for h:9|[DNS] cached entry for h:9 queries=A+AAAA|Host h:9 was resolved.")]
    [DataRow(true, "Could not resolve host: h", "[DNS] [DoH] probe done|[DNS] [DoH] probe done|Could not resolve host: h")]
    public void ReportInfo_AfterTheLookUp_WritesTheDohProbesOfADohResolve(bool resolvesOverDoh, string line, string expected)
    {
        // curl 8.24.0 -v --trace-config dns --doh-url ... http://h:9/.
        var inner = new CountingTransferEvents();
        var events = DnsFilterTraceEvents.Start(inner, "h", 9, resolvesOverDoh: resolvesOverDoh);
        inner.Calls.Clear();

        events.ReportInfo(line);

        CollectionAssert.AreEqual(
            (string[])["[DNS] cache lookup h:9 queries=A+AAAA -> 0 not found", "[DNS] [A+AAAA] hostip_resolv started -> 81", .. expected.Split('|')],
            inner.Calls);
    }

    [TestMethod]
    public void ReportInfo_ACacheHit_WritesTheLookUpAsFoundAndStartsNoResolver()
    {
        var inner = new CountingTransferEvents();
        var events = DnsFilterTraceEvents.Start(inner, "h", 9);
        inner.Calls.Clear();

        events.ReportInfo("Hostname h was found in DNS cache");

        CollectionAssert.AreEqual(new[] { "[DNS] cache lookup h:9 queries=A+AAAA -> 0 found", "Hostname h was found in DNS cache" }, inner.Calls);
    }

    [TestMethod]
    public void ReportInfo_AnAddressThatFailsToResolve_CachesNoEntry()
    {
        var inner = new CountingTransferEvents();
        var events = DnsFilterTraceEvents.Start(inner, "192.0.2.1", 9);
        inner.Calls.Clear();

        events.ReportInfo(DnsFilterTraceEvents.CouldNotResolveLine("192.0.2.1", 9));

        Assert.IsFalse(inner.Calls.Any(line => line.StartsWith("[DNS] cached entry", StringComparison.Ordinal)));
    }
}
