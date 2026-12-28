using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

using CountingTransferEvents = Curl.Networking.HandshakeCapturingTransferEventsTests.CountingTransferEvents;

namespace Curl.Networking;

/// <summary>
/// The <c>[SETUP]</c> lines curl 8.24.0 writes between the handshake and <c>Established connection</c> under
/// <c>--trace-config setup</c>, as it picks the HTTP version (measured on Windows and Linux, STD-564).
/// </summary>
public sealed partial class TcpConnectorTests
{
    private static readonly string[] _http1Picked = ["[SETUP] query ALPN", "[SETUP] using HTTP/1.x"];

    private static readonly string[] _http2AgreedPicked = ["[SETUP] query ALPN", "[SETUP] adding HTTP/2 filter", "[SETUP] using HTTP/2 (via ALPN)"];

    private static readonly string[] _http2AssumedPicked = ["[SETUP] query ALPN", "[SETUP] adding HTTP/2 filter", "[SETUP] using HTTP/2 (over clean TCP)"];

    [TestMethod]
    [DataRow("http", false, DisplayName = "http")]
    [DataRow("https", true, DisplayName = "https")]
    public async Task ConnectAsync_TracingTheSetupFilterForHttp_SaysItUsesHttp1(string scheme, bool useTls) =>
        await AssertVersionLinesAsync(HttpTarget(scheme, useTls), null, priorKnowledge: false, _http1Picked);

    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupFilterForRtsp_SaysItUsesHttp1() =>
        await AssertVersionLinesAsync(new ConnectTarget("h.test", 554, UseTls: false) { PoolScheme = "rtsp" }, null, priorKnowledge: false, _http1Picked);

    [TestMethod]
    [DataRow(false, DisplayName = "smtp")]
    [DataRow(true, DisplayName = "smtps")]
    public async Task ConnectAsync_TracingTheSetupFilterForAnotherScheme_SaysNothingOfTheVersion(bool useTls) =>
        await AssertVersionLinesAsync(new ConnectTarget("h.test", 25, useTls), null, priorKnowledge: true, []);

    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupFilterWhenAlpnAgreedH2_SaysItUsesHttp2ViaAlpn() =>
        await AssertVersionLinesAsync(HttpTarget("https", useTls: true), "h2", priorKnowledge: true, _http2AgreedPicked);

    [TestMethod]
    [DataRow("http", false, DisplayName = "http")]
    [DataRow("https", true, DisplayName = "https without an agreed protocol")]
    public async Task ConnectAsync_TracingTheSetupFilterWithPriorKnowledge_SaysItUsesHttp2OverCleanTcp(string scheme, bool useTls) =>
        await AssertVersionLinesAsync(HttpTarget(scheme, useTls), null, priorKnowledge: true, _http2AssumedPicked);

    [TestMethod]
    public async Task ConnectAsync_TracingTheSetupFilterWithPriorKnowledgeForWsOrAForwardProxy_SaysItUsesHttp1()
    {
        await AssertVersionLinesAsync(new ConnectTarget("h.test", 8080, UseTls: false) { PoolScheme = "http", IsForwardProxy = true }, null, priorKnowledge: true, _http1Picked);
        await AssertVersionLinesAsync(new ConnectTarget("h.test", 80, UseTls: false) { SpeaksHttp = true }, null, priorKnowledge: true, _http1Picked);
    }

    private static ConnectTarget HttpTarget(string scheme, bool useTls) =>
        new("h.test", 8080, useTls) { PoolScheme = scheme, SpeaksHttp = true };

    private async Task AssertVersionLinesAsync(ConnectTarget target, string? agreedProtocol, bool priorKnowledge, string[] expected)
    {
        var events = new CountingTransferEvents();
        var connector = new TcpConnector(
            new FakeDnsResolver(Loopback),
            new FakeTcpDialer { DialOutcome = _ => new FakeConnection() },
            new FakeTlsProvider { ApplicationProtocolToReturn = agreedProtocol },
            new ManualTimeProvider(),
            proxyTlsProvider: new FakeTlsProvider())
        {
            TracesSetupFilter = true,
            UsesHttp2PriorKnowledge = priorKnowledge,
        };

        await ConnectLoggedAsync(connector, target with { Events = events });

        string[] sslAdded = target.UseTls ? [TcpConnector.SslFilterAddedLine] : [];
        CollectionAssert.AreEqual(
            (string[])["[SETUP] happy eyeballing to origin h.test:" + target.Port, "  Trying 127.0.0.1:" + target.Port + "...", .. sslAdded, .. expected, "opened", "[SETUP] removing connected setup filter", "[SETUP] destroy"],
            events.Calls.Where(call => call.StartsWith("[SETUP]", StringComparison.Ordinal) || call.StartsWith("  Trying", StringComparison.Ordinal) || call == "opened").ToArray());
    }
}
