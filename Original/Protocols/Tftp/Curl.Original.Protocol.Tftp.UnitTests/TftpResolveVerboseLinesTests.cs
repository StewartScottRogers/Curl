using System.Net;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins the name-resolution <c>-v</c> lines a <c>tftp://</c> transfer notes before <c>Trying</c>
/// (BL-6224), as curl 8.23.0 prints them for <c>tftp://localhost:45069/x</c> with and without a
/// <c>--resolve</c> entry: <c>Host H:P was resolved.</c>, <c>IPv6: ...</c> and <c>IPv4: ...</c>,
/// after <c>Hostname H was found in DNS cache</c> for a <c>--resolve</c> answer.
/// </summary>
[TestClass]
public sealed class TftpResolveVerboseLinesTests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 45069);

    [TestMethod]
    public async Task ExecuteAsync_LookedUpHost_ReportsResolvedLinesBeforeTrying()
    {
        var resolution = new DatagramResolution("localhost", 45069, [IPAddress.IPv6Loopback, IPAddress.Loopback], IsFromDnsCache: false);

        var steps = await StepsOfAsync(resolution);

        string[] expected =
        [
            "Host localhost:45069 was resolved.",
            "IPv6: ::1",
            "IPv4: 127.0.0.1",
            "  Trying 127.0.0.1:45069...",
        ];
        CollectionAssert.AreEqual(expected, steps.Take(4).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ResolveEntry_ReportsDnsCacheHitThenResolvedLinesWithNoIpv6()
    {
        var resolution = new DatagramResolution("localhost", 45069, [IPAddress.Loopback], IsFromDnsCache: true);

        var steps = await StepsOfAsync(resolution);

        string[] expected =
        [
            "Hostname localhost was found in DNS cache",
            "Host localhost:45069 was resolved.",
            "IPv6: (none)",
            "IPv4: 127.0.0.1",
            "  Trying 127.0.0.1:45069...",
        ];
        CollectionAssert.AreEqual(expected, steps.Take(5).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_AddressLiteral_ReportsNoResolvedLines()
    {
        var resolution = new DatagramResolution("127.0.0.1", 45069, [IPAddress.Loopback], IsFromDnsCache: false);

        var steps = await StepsOfAsync(resolution);

        Assert.AreEqual("  Trying 127.0.0.1:45069...", steps[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_AddressLiteralFromTheDnsCache_ReportsOnlyTheCacheLineBeforeTrying()
    {
        // Measured with curl 8.24.0: -v tftp://127.0.0.1:20711/ok given twice (BL-7547).
        var resolution = new DatagramResolution("127.0.0.1", 45069, [IPAddress.Loopback], IsFromDnsCache: true);

        var steps = await StepsOfAsync(resolution);

        string[] expected = ["Hostname 127.0.0.1 was found in DNS cache", "  Trying 127.0.0.1:45069..."];
        CollectionAssert.AreEqual(expected, steps.Take(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_NoResolution_ReportsNoResolvedLines()
    {
        var steps = await StepsOfAsync(null);

        Assert.AreEqual("  Trying 127.0.0.1:45069...", steps[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFailsAfterResolving_ReportsResolvedLinesAndTheFailure()
    {
        var resolution = new DatagramResolution("localhost", 45069, [IPAddress.Loopback], IsFromDnsCache: false);
        var failed = DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "Failed to connect to localhost:45069 after 0 ms: Could not connect to server")
            .WithResolution(resolution);
        var events = new RecordingTransferEvents();

        var result = await new TftpProtocolHandler(new RecordingDatagramConnector(failed)).ExecuteAsync(Context(events));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        string[] expected = ["Host localhost:45069 was resolved.", "IPv6: (none)", "IPv4: 127.0.0.1"];
        CollectionAssert.AreEqual(expected, events.Steps.ToArray());
    }

    private static async Task<List<string>> StepsOfAsync(DatagramResolution? resolution)
    {
        var channel = new ScriptedDatagramChannel(ServerEndPoint, ([0, 5, 0, 1, (byte)'x', 0], ServerEndPoint));
        var opened = DatagramOpenResult.Opened(channel);
        var events = new RecordingTransferEvents();
        var connector = new RecordingDatagramConnector(resolution is null ? opened : opened.WithResolution(resolution));

        await new TftpProtocolHandler(connector).ExecuteAsync(Context(events));

        return events.Steps;
    }

    private static TransferContext Context(ITransferEvents events) => new()
    {
        Url = CurlUrl.Parse("tftp://localhost:45069/hello.txt"),
        Output = new MemoryStream(),
        Events = events,
        TimeProvider = new ManualTimeProvider(),
    };
}
