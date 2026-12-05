using Curl.Authentication;
using Curl.Core;
using Curl.Engine;
using Curl.Networking;
using Curl.Original.Protocol.Http;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins how <c>-Z</c> transfers to one HTTP/2 origin share a connection (BL-717), through the
/// production <see cref="HttpProtocolHandler" /> and <see cref="PoolingConnector" /> over an
/// in-memory HTTP/2 server (<see cref="Http2ServerConnector" />), as curl 8.18.0 (OpenSSL,
/// nghttp2) does with <c>--http2-prior-knowledge</c> (measured, BL-717 Notes): three URLs go out
/// on streams 1, 3 and 5 of one connection, <c>%{num_connects}</c> is 1 for the transfer that
/// opened it and 0 for the others, a transfer that finds the server's
/// <c>SETTINGS_MAX_CONCURRENT_STREAMS</c> all taken opens a connection of its own, and under
/// <c>--parallel-immediate</c> transfers that find the first connection still being opened open
/// their own.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerHttp2MultiplexingTests
{
    private const string WriteOut = "%{url} %{num_connects}\\n";

    private readonly InMemoryFileSystem fileSystem = new();

    private readonly TextWaitingStream standardOutput = new();

    private readonly TextWaitingStream standardError = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_ThreeUrlsToOneOrigin_CarriesThemOnStreamsOneThreeAndFiveOfOneConnection()
    {
        Http2ServerConnector server = new() { HoldsResponses = true };

        Task<int> run = RunAsync(server, ["-Z", "--http2-prior-knowledge", "-s", "-w", WriteOut, "http://h/1", "http://h/2", "http://h/3"]);
        await WhenOpenedAsync(server, "h", 1);
        await server.To("h").Single().StreamsOpenedAsync(3);
        server.Opened[0].ReleaseResponses();

        int exitCode = await run;
        Http2ServerConnection connection = server.To("h").Single();
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stream ids", "1,3,5", string.Join(",", connection.StreamIds));
        Diagnostics.Assert(
            "stdout lines (sorted)",
            "http://h/1 1|http://h/2 0|http://h/3 0",
            string.Join("|", Lines(standardOutput.Text).Order(StringComparer.Ordinal)));
        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { 1, 3, 5 }, connection.StreamIds);
        CollectionAssert.AreEquivalent(new[] { "http://h/1 1", "http://h/2 0", "http://h/3 0" }, Lines(standardOutput.Text));
    }

    [TestMethod]
    public async Task RunAsync_ThreeUrlsWithVerbose_ReportsTheSharedConnectionAndLeavesItIntactOnce()
    {
        Http2ServerConnector server = new() { HoldsResponses = true };

        Task<int> run = RunAsync(server, ["-Z", "--http2-prior-knowledge", "-v", "-s", "http://h/1", "http://h/2", "http://h/3"]);
        await WhenOpenedAsync(server, "h", 1);
        await server.To("h").Single().StreamsOpenedAsync(3);
        server.Opened[0].ReleaseResponses();

        int exitCode = await run;
        string[] lines = Lines(standardError.Text);
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("Multiplexed connection found lines", 2, lines.Count(line => line == "* Multiplexed connection found"));
        Diagnostics.Assert("Reusing existing connection lines", 2, lines.Count(line => line == "* Reusing existing http: connection with host h"));
        Diagnostics.Assert("left intact lines", 1, lines.Count(line => line == "* Connection #0 to host h:80 left intact"));
        Assert.AreEqual(0, exitCode);
        Assert.HasCount(2, lines.Where(line => line == "* Multiplexed connection found"));
        Assert.HasCount(2, lines.Where(line => line == "* Reusing existing http: connection with host h"));
        Assert.HasCount(1, lines.Where(line => line == "* Connection #0 to host h:80 left intact"));
    }

    [TestMethod]
    public async Task RunAsync_WhenTheServersStreamsAreAllTaken_OpensAnotherConnectionForTheNextTransfer()
    {
        Http2ServerConnector server = new(maxConcurrentStreams: 1) { HoldsResponses = true };

        Task<int> run = RunAsync(server, ["-Z", "--http2-prior-knowledge", "--parallel-max", "2", "-v", "-s", "-w", WriteOut, "http://h/1", "http://other/2", "http://h/3"]);
        await WhenOpenedAsync(server, "h", 1);
        Http2ServerConnection first = server.To("h").Single();
        await first.StreamsOpenedAsync(1);
        await first.ReadsAskedAsync(2);
        await WhenOpenedAsync(server, "other", 1);
        Http2ServerConnection other = server.To("other").Single();
        await other.StreamsOpenedAsync(1);
        other.ReleaseResponses();
        await standardOutput.WhenEndsWithAsync("http://other/2 1\n");
        await WhenOpenedAsync(server, "h", 2);
        Http2ServerConnection second = server.To("h")[1];
        await second.StreamsOpenedAsync(1);
        first.ReleaseResponses();
        second.ReleaseResponses();

        int exitCode = await run;
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("first connection stream ids", "1", string.Join(",", first.StreamIds));
        Diagnostics.Assert("second connection stream ids", "1", string.Join(",", second.StreamIds));
        Diagnostics.Assert("stderr has MAX_CONCURRENT_STREAMS line", true, Lines(standardError.Text).Contains("* MAX_CONCURRENT_STREAMS reached, skip (1)"));
        Diagnostics.Assert(
            "stdout lines (sorted)",
            "http://h/1 1|http://h/3 1|http://other/2 1",
            string.Join("|", Lines(standardOutput.Text).Order(StringComparer.Ordinal)));
        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { 1 }, first.StreamIds);
        CollectionAssert.AreEqual(new[] { 1 }, second.StreamIds);
        CollectionAssert.Contains(Lines(standardError.Text), "* MAX_CONCURRENT_STREAMS reached, skip (1)");
        CollectionAssert.AreEquivalent(new[] { "http://h/1 1", "http://other/2 1", "http://h/3 1" }, Lines(standardOutput.Text));
    }

    [TestMethod]
    public async Task RunAsync_SixUrlsOnConnectionsOfTwoStreams_NumbersTheThreeConnectionsZeroOneTwoInTheTraceIdsAndConnId()
    {
        Http2ServerConnector server = new(maxConcurrentStreams: 2) { HoldsResponses = true };

        Task<int> run = RunAsync(server, ["-Z", "--http2-prior-knowledge", "-v", "--trace-ids", "-s", "-w", "%{conn_id}\\n", "http://h/1", "http://h/2", "http://h/3", "http://h/4", "http://h/5", "http://h/6"]);
        await WhenOpenedAsync(server, "h", 3);
        foreach (Http2ServerConnection connection in server.To("h"))
        {
            await connection.StreamsOpenedAsync(2);
        }

        foreach (Http2ServerConnection connection in server.To("h"))
        {
            connection.ReleaseResponses();
        }

        int exitCode = await run;
        string[] joins = Lines(standardError.Text).Where(line => line.EndsWith("* Multiplexed connection found", StringComparison.Ordinal)).ToArray();
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("conn_id lines (sorted)", "0|0|1|1|2|2", string.Join("|", Lines(standardOutput.Text).Where(line => line.Length == 1).Order(StringComparer.Ordinal)));
        Diagnostics.Assert("joining lines", 3, joins.Length);
        Assert.AreEqual(0, exitCode);
        CollectionAssert.AreEqual(new[] { "0", "0", "1", "1", "2", "2" }, Lines(standardOutput.Text).Where(line => line.Length == 1).Order(StringComparer.Ordinal).ToArray());
        Assert.HasCount(3, joins);
        Assert.IsTrue(joins.All(line => line.EndsWith("-x] * Multiplexed connection found", StringComparison.Ordinal)));
        long[] markedConnectionIds = [.. Lines(standardError.Text).Select(line => System.Text.RegularExpressions.Regex.Match(line, @"^\[\d+-(\d+)\] ")).Where(match => match.Success).Select(match => long.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.IsTrue(markedConnectionIds.Length > 0);
        Assert.IsTrue(markedConnectionIds.All(id => id <= 2));
    }

    [TestMethod]
    public async Task RunAsync_ParallelImmediateWhileTheFirstConnectionIsBeingOpened_OpensOneConnectionPerTransfer()
    {
        Http2ServerConnector server = new(connectsHeldTogether: 3);

        int exitCode = await RunAsync(server, ["-Z", "--parallel-immediate", "--http2-prior-knowledge", "-s", "-w", WriteOut, "http://h/1", "http://h/2", "http://h/3"]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("connections to h", 3, server.To("h").Length);
        Diagnostics.Assert("every connection carries stream 1 only", true, server.Opened.All(connection => connection.StreamIds.SequenceEqual([1])));
        Diagnostics.Assert(
            "stdout lines (sorted)",
            "http://h/1 1|http://h/2 1|http://h/3 1",
            string.Join("|", Lines(standardOutput.Text).Order(StringComparer.Ordinal)));
        Assert.AreEqual(0, exitCode);
        Assert.HasCount(3, server.To("h"));
        Assert.IsTrue(server.Opened.All(connection => connection.StreamIds.SequenceEqual([1])));
        CollectionAssert.AreEquivalent(new[] { "http://h/1 1", "http://h/2 1", "http://h/3 1" }, Lines(standardOutput.Text));
    }

    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(60);

    private static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string[] Lines(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd('\r')).ToArray();

    private static async Task WhenOpenedAsync(Http2ServerConnector server, string host, int count)
    {
        DateTime deadline = DateTime.UtcNow + WaitLimit;
        while (server.To(host).Length < count)
        {
            Assert.IsLessThan(deadline, DateTime.UtcNow, "the server was not opened to in time");
            await Task.Delay(1);
        }
    }

    /// <summary>
    /// Runs <paramref name="arguments" /> through the HTTP handler over a pool of
    /// <paramref name="server" />'s connections, the pool waiting for multiplexing as the
    /// composition sets it (<see cref="EngineComposition.WaitsForMultiplexing" />).
    /// </summary>
    private async Task<int> RunAsync(Http2ServerConnector server, string[] arguments)
    {
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        CurlCommandRunner runner = new(
            options =>
            {
                PoolingConnector pool = new(server, TimeProvider.System) { WaitsForMultiplexing = EngineComposition.WaitsForMultiplexing(EasyOptionsFromCommandLine.ToolOptionsOf(options)) };
                HttpProtocolHandler http = new(pool, new BasicAndBearerAuthenticator(CredentialEncoding.ForPlatform(isWindows: false)));
                return new TransferDispatch(new ProtocolDispatcher([http]), [], connectionPool: pool);
            },
            fileSystem,
            fileSystem,
            standardOutput,
            standardError,
            new MemoryStream(),
            runsOnWindows: false,
            parsesAsWindowsBuild: false,
            writesProgressMeter: false);

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await runner.RunAsync(arguments).WaitAsync(WaitLimit);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Act("stdout", Lf(standardOutput.Text));
        Diagnostics.Act("stderr", Lf(standardError.Text));
        return exitCode;
    }
}
