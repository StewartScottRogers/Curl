using System.Net;
using System.Text;
using Curl.Http2;
using Curl.Http3;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <c>--http3</c> and <c>--http3-only</c> end to end through the production composition
/// over <see cref="ScriptedQuicConnector" /> (BL-732, ADR-0144): a transfer over HTTP/3, the
/// fallback to TCP when the QUIC connect fails, and the failures curl.se's ngtcp2 build reports,
/// on every platform. The QUIC failure text is the one measured on Windows; the connector
/// supplies it, so the test is the same everywhere.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerHttp3Tests
{
    private const string HttpsUrl = "https://localhost:18443/q";

    private const string QuicRecvError = "QUIC: recvfrom() unexpectedly returned -1 (errno=10054; Connection was reset)";

    private static readonly MultiplexedConnectResult QuicRefused = MultiplexedConnectResult.Failed(CurlExitCode.RecvError, QuicRecvError);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("--http3")]
    [DataRow("--http3-only")]
    public async Task RunAsync_Http3OptionAndQuicConnects_RunsTheTransferOverHttp3(string option)
    {
        ScriptedMultiplexedStream stream = new(0, Http3Response("hello"));
        ScriptedMultiplexedConnection quic = new(stream) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 18443) };
        ScriptedQuicConnector connector = new(MultiplexedConnectResult.Connected(quic, null), new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));

        (int exitCode, string standardOutput, string standardError) = await RunAsync(connector, "-sS", "-i", "-w", "|%{http_version}", option, HttpsUrl);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stdout", "HTTP/3 200 \r\ncontent-length: 5\r\n\r\nhello|3", standardOutput);
        Diagnostics.Assert("QUIC target", new ConnectTarget("localhost", 18443, true) { RequestIdentity = new HttpRequestIdentity(null, null, null), PoolScheme = "https", SpeaksHttp = true }, connector.QuicTargets.Single() with { Events = NoTransferEvents.Instance, QuicConnectProgress = null });
        Diagnostics.Assert("TCP connects", 0, connector.TcpConnectCount);
        Diagnostics.Assert("QUIC close code", 0x100L, quic.CloseCode);
        Diagnostics.Assert("request bytes written on the QUIC stream", true, stream.Written.Length > 0L);

        Assert.AreEqual(0, exitCode, standardError);
        Assert.AreEqual("HTTP/3 200 \r\ncontent-length: 5\r\n\r\nhello|3", standardOutput);
        Assert.AreEqual(new ConnectTarget("localhost", 18443, true) { RequestIdentity = new HttpRequestIdentity(null, null, null), PoolScheme = "https", SpeaksHttp = true }, connector.QuicTargets.Single() with { Events = NoTransferEvents.Instance, QuicConnectProgress = null });
        Assert.AreEqual(0, connector.TcpConnectCount);
        Assert.AreEqual(0x100L, quic.CloseCode, "closed with H3_NO_ERROR");
        Assert.IsGreaterThan(0L, stream.Written.Length, "the request went out on the QUIC stream");
    }

    [TestMethod]
    public async Task RunAsync_Http3OnlyVerboseInclude_WritesCurlsLinesAndHttpVersion3()
    {
        // curl -s -v -i --http3-only https://cloudflare-quic.com/ -o out -w '%{http_version}\n' with
        // curl.se's ngtcp2 build (BL-734 Notes): from the OPENED line to "left intact" the lines are
        // the transfer's own; the connect and TLS lines before them come from the QUIC dialer.
        ScriptedMultiplexedStream stream = new(0, Http3Response("hello", ("content-type", "text/html"), ("server", "cloudflare")));
        ScriptedMultiplexedConnection quic = new(stream) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 18443) };
        ScriptedQuicConnector connector = new(MultiplexedConnectResult.Connected(quic, null), new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));

        (int exitCode, string standardOutput, string standardError) = await RunAsync(connector, "-s", "-v", "-i", "--http3-only", "-w", "%{http_version}\n", HttpsUrl);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Diff("stdout", "HTTP/3 200 \r\ncontent-length: 5\r\ncontent-type: text/html\r\nserver: cloudflare\r\n\r\nhello3\n", standardOutput);

        Assert.AreEqual(0, exitCode, standardError);
        Assert.AreEqual("HTTP/3 200 \r\ncontent-length: 5\r\ncontent-type: text/html\r\nserver: cloudflare\r\n\r\nhello3\n", standardOutput);
        // The header lines keep their CR LF and Windows' text mode adds a CR before each line
        // feed, so every CR is dropped to compare the same text on every platform.
        string verbose = standardError.Replace("\r", string.Empty, StringComparison.Ordinal);
        string expectedVerbose =
            "* [HTTP/3] [0] OPENED stream for https://localhost:18443/q\n"
            + "* [HTTP/3] [0] [:method: GET]\n"
            + "* [HTTP/3] [0] [:scheme: https]\n"
            + "* [HTTP/3] [0] [:authority: localhost:18443]\n"
            + "* [HTTP/3] [0] [:path: /q]\n"
            + "* [HTTP/3] [0] [user-agent: curl/8.24.0]\n"
            + "* [HTTP/3] [0] [accept: */*]\n"
            + "> GET /q HTTP/3\n"
            + "> Host: localhost:18443\n"
            + "> User-Agent: curl/8.24.0\n"
            + "> Accept: */*\n"
            + "> \n"
            + "* Request completely sent off\n"
            + "< HTTP/3 200 \n"
            + "< content-length: 5\n"
            + "< content-type: text/html\n"
            + "< server: cloudflare\n"
            + "< \n"
            + "{ [5 bytes data]\n"
            + "* Connection #0 to host localhost:18443 left intact\n";
        string verboseFromOpened = verbose[verbose.IndexOf("* [HTTP/3] [0] OPENED", StringComparison.Ordinal)..];

        Diagnostics.Diff("verbose stderr", expectedVerbose, verboseFromOpened);
        Assert.AreEqual(expectedVerbose, verboseFromOpened);
        Assert.DoesNotContain("using HTTP/", verbose);
    }

    [TestMethod]
    [DataRow("quic")]
    [DataRow("QUIC")]
    public async Task RunAsync_Http3OnlyVerboseUnderTraceConfigQuic_WritesExactlyTheVerboseLines(string component)
    {
        // curl.se's ngtcp2 build writes no [QUIC] lines of its own under --trace-config quic: the
        // run writes what -v alone writes (BL-1169 Notes, ADR-0376).
        (int verboseExitCode, _, string verboseLines) = await RunAsync(Http3Connector(), "-s", "-v", "--http3-only", HttpsUrl);

        (int tracedExitCode, string standardOutput, string tracedLines) = await RunAsync(Http3Connector(), "-s", "-v", "--trace-config", component, "--http3-only", HttpsUrl);

        Diagnostics.Assert("verbose exit code", 0, verboseExitCode);
        Diagnostics.Assert("traced exit code", 0, tracedExitCode);
        Diagnostics.Diff("traced stderr against verbose stderr", verboseLines, tracedLines);
        Diagnostics.Assert("stdout", "hello", standardOutput);
        Assert.AreEqual(0, verboseExitCode, verboseLines);
        Assert.AreEqual(0, tracedExitCode, tracedLines);
        Assert.AreEqual(verboseLines, tracedLines);
        Assert.AreEqual("hello", standardOutput);
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "network")]
    [DataRow("-v", "--trace-config", "protocol")]
    [DataRow("-v", "--trace-config", "all")]
    [DataRow("-vvvv")]
    public async Task RunAsync_Http3OnlyUnderAnUmbrellaComponent_WritesNoQuicLine(params string[] verbosity)
    {
        (int exitCode, _, string standardError) = await RunAsync(Http3Connector(), ["-s", .. verbosity, "--http3-only", HttpsUrl]);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr mentions [QUIC]", false, standardError.Contains("[QUIC]", StringComparison.Ordinal));
        Assert.AreEqual(0, exitCode, standardError);
        Assert.DoesNotContain("[QUIC]", standardError);
    }

    [TestMethod]
    public async Task RunAsync_Http3OnlyUnderTraceConfigQuicWithoutVerbose_WritesNothing()
    {
        (int exitCode, string standardOutput, string standardError) = await RunAsync(Http3Connector(), "-s", "--trace-config", "quic", "--http3-only", HttpsUrl);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stderr", string.Empty, standardError);
        Diagnostics.Assert("stdout", "hello", standardOutput);
        Assert.AreEqual(0, exitCode, standardError);
        Assert.AreEqual(string.Empty, standardError);
        Assert.AreEqual("hello", standardOutput);
    }

    [TestMethod]
    public async Task RunAsync_Http3AndQuicFails_FallsBackToTcp()
    {
        ScriptedConnector tcp = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]);
        ScriptedQuicConnector connector = new(QuicRefused, tcp);

        (int exitCode, string standardOutput, string standardError) = await RunAsync(connector, "-sS", "--http3", HttpsUrl);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stdout", "hello", standardOutput);
        Diagnostics.Assert("QUIC attempts", 1, connector.QuicTargets.Count);
        Diagnostics.Assert("TCP connects", 1, connector.TcpConnectCount);
        Diagnostics.Bytes("TCP request", tcp.Written);

        Assert.AreEqual(0, exitCode, standardError);
        Assert.AreEqual("hello", standardOutput);
        Assert.HasCount(1, connector.QuicTargets, standardError);
        Assert.AreEqual(1, connector.TcpConnectCount);
        StringAssert.StartsWith(Encoding.Latin1.GetString(tcp.Written), "GET /q HTTP/1.1\r\n");
    }

    [TestMethod]
    public async Task RunAsync_Http3AndBothConnectsFail_FailsWithTheQuicAttemptsExitAndTheTcpAttemptsMessage()
    {
        ScriptedQuicConnector connector = new(QuicRefused, new RecordingConnector(CurlExitCode.CouldntConnect, "Failed to connect to localhost port 18443 after 0 ms: Could not connect to server"));

        (int exitCode, _, string standardError) = await RunAsync(connector, "-sS", "--http3", HttpsUrl);

        Diagnostics.Assert("exit code", (int)CurlExitCode.RecvError, exitCode);
        Diagnostics.Assert("stderr", "curl: (56) Failed to connect to localhost port 18443 after 0 ms: Could not connect to server\n", NormalizedNewLines(standardError));

        Assert.AreEqual((int)CurlExitCode.RecvError, exitCode);
        Assert.AreEqual("curl: (56) Failed to connect to localhost port 18443 after 0 ms: Could not connect to server\n", NormalizedNewLines(standardError));
    }

    [TestMethod]
    public async Task RunAsync_Http3OnlyAndQuicFails_FailsWithoutTryingTcp()
    {
        ScriptedQuicConnector connector = new(QuicRefused, new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));

        (int exitCode, _, string standardError) = await RunAsync(connector, "-sS", "--http3-only", HttpsUrl);

        Diagnostics.Assert("exit code", (int)CurlExitCode.RecvError, exitCode);
        Diagnostics.Assert("stderr", $"curl: (56) {QuicRecvError}\n", NormalizedNewLines(standardError));
        Diagnostics.Assert("TCP connects", 0, connector.TcpConnectCount);

        Assert.AreEqual((int)CurlExitCode.RecvError, exitCode);
        Assert.AreEqual($"curl: (56) {QuicRecvError}\n", NormalizedNewLines(standardError));
        Assert.AreEqual(0, connector.TcpConnectCount);
    }

    [TestMethod]
    public async Task RunAsync_Http3OnlyWithAnHttpUrl_FailsWithExit3BeforeConnecting()
    {
        ScriptedQuicConnector connector = new(QuicRefused, new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));

        (int exitCode, _, string standardError) = await RunAsync(connector, "-sS", "--http3-only", "http://localhost:18080/");

        Diagnostics.Assert("exit code", (int)CurlExitCode.UrlMalformat, exitCode);
        Diagnostics.Assert("stderr", "curl: (3) HTTP/3 requested for non-HTTPS URL\n", NormalizedNewLines(standardError));
        Diagnostics.Assert("QUIC attempts", 0, connector.QuicTargets.Count);
        Diagnostics.Assert("TCP connects", 0, connector.TcpConnectCount);

        Assert.AreEqual((int)CurlExitCode.UrlMalformat, exitCode);
        Assert.AreEqual("curl: (3) HTTP/3 requested for non-HTTPS URL\n", NormalizedNewLines(standardError));
        Assert.IsEmpty(connector.QuicTargets);
        Assert.AreEqual(0, connector.TcpConnectCount);
    }

    [TestMethod]
    [DataRow("--http3", "http://localhost:18080/")]
    [DataRow("--http1.1", HttpsUrl)]
    [DataRow("--http2", HttpsUrl)]
    public async Task RunAsync_NoQuicAsked_ConnectsOverTcpOnly(string option, string url)
    {
        ScriptedConnector tcp = new([Encoding.Latin1.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 5\r\n\r\nhello")]);
        ScriptedQuicConnector connector = new(QuicRefused, tcp);

        (int exitCode, string standardOutput, string standardError) = await RunAsync(connector, "-sS", "--http3", option, url);

        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("stdout", "hello", standardOutput);
        Diagnostics.Assert("QUIC attempts", 0, connector.QuicTargets.Count);
        Diagnostics.Assert("TCP connects", 1, connector.TcpConnectCount);

        Assert.AreEqual(0, exitCode, standardError);
        Assert.AreEqual("hello", standardOutput);
        Assert.IsEmpty(connector.QuicTargets);
        Assert.AreEqual(1, connector.TcpConnectCount);
    }

    /// <summary>A response on the request stream: a 200 head with the body's length, then the body.</summary>
    [TestMethod]
    public async Task RunAsync_ParallelHttp3OnlyToOneOrigin_CarriesThreeTransfersOnStreams0And4And8OfOneQuicConnection()
    {
        // curl -Z --http3-only -v -w '%{num_connects}\n' with three URLs on one origin, curl.se's
        // ngtcp2 build (BL-735 Notes): one connection, the second and third transfers multiplexed
        // onto it on streams 4 and 8, num_connects 1, 0 and 0, and one "left intact".
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ScriptedMultiplexedStream[] streams = [.. new long[] { 0, 4, 8 }.Select(id => new ScriptedMultiplexedStream(id, Http3Response(string.Empty)) { ReadsAfter = release.Task })];
        ScriptedMultiplexedConnection quic = new(streams) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 18443) };
        ScriptedQuicConnector connector = new(MultiplexedConnectResult.Connected(quic, null), new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));

        PoolingConnector pool = new(connector, TimeProvider.System) { WaitsForMultiplexing = true };

        Task<(int ExitCode, string StandardOutput, string StandardError)> run = RunAsync(
            pool, "-Z", "--http3-only", "-s", "-v", "-w", "%{num_connects}\n", HttpsUrl + "1", HttpsUrl + "2", HttpsUrl + "3");
        await Task.WhenAll(streams.Select(stream => stream.FirstWrite)).WaitAsync(TimeSpan.FromSeconds(30));
        release.SetResult();
        (int exitCode, string standardOutput, string standardError) = await run;
        await pool.DisposeAsync();
        Diagnostics.Act("exit code", exitCode);

        string[] openedLines = NormalizedNewLines(standardError).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        Diagnostics.Assert("exit code", 0, exitCode);
        Diagnostics.Assert("QUIC attempts", 1, connector.QuicTargets.Count);
        Diagnostics.Assert("num_connects lines (sorted)", "0|0|1", string.Join("|", NormalizedNewLines(standardOutput).Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal)));
        Diagnostics.Assert("OPENED lines", 3, openedLines.Count(line => line.Contains("OPENED", StringComparison.Ordinal)));
        Diagnostics.Assert("Multiplexed connection found lines", 2, openedLines.Count(line => line == "* Multiplexed connection found"));
        Diagnostics.Assert("Reusing existing connection lines", 2, openedLines.Count(line => line == "* Reusing existing https: connection with host localhost"));
        Diagnostics.Assert("left intact lines", 1, openedLines.Count(line => line == "* Connection #0 to host localhost:18443 left intact"));
        Diagnostics.Assert("QUIC close count", 1, quic.CloseCount);
        Diagnostics.Assert("QUIC close code", 0x100L, quic.CloseCode);
        Assert.AreEqual(0, exitCode, standardError);
        Assert.HasCount(1, connector.QuicTargets, standardError);
        CollectionAssert.AreEquivalent(new[] { "1", "0", "0" }, NormalizedNewLines(standardOutput).Split('\n', StringSplitOptions.RemoveEmptyEntries));
        string[] lines = NormalizedNewLines(standardError).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        CollectionAssert.IsSubsetOf(
            new[] { "* [HTTP/3] [0] OPENED stream for https://localhost:18443/q1", "* [HTTP/3] [4] OPENED stream for https://localhost:18443/q2", "* [HTTP/3] [8] OPENED stream for https://localhost:18443/q3" },
            lines.Where(line => line.Contains("OPENED", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray());
        Assert.HasCount(2, lines.Where(line => line == "* Multiplexed connection found"));
        Assert.HasCount(2, lines.Where(line => line == "* Reusing existing https: connection with host localhost"));
        Assert.HasCount(1, lines.Where(line => line == "* Connection #0 to host localhost:18443 left intact"));
        Assert.AreEqual(1, quic.CloseCount, "closed once, at the end of the run");
        Assert.AreEqual(0x100L, quic.CloseCode);
    }

    private static byte[] Http3Response(string body, params (string Name, string Value)[] headers)
    {
        byte[] head = new QpackEncoder(0, 0).EncodeFieldSection(
            0,
            [
                new HeaderField(":status", "200"),
                new HeaderField("content-length", body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                .. headers.Select(header => new HeaderField(header.Name, header.Value)),
            ]);
        return [.. new Http3HeadersFrame(head).ToBytes(), .. new Http3DataFrame(Encoding.Latin1.GetBytes(body)).ToBytes()];
    }

    private static ScriptedQuicConnector Http3Connector()
    {
        ScriptedMultiplexedConnection quic = new(new ScriptedMultiplexedStream(0, Http3Response("hello"))) { RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 18443) };
        return new(MultiplexedConnectResult.Connected(quic, null), new RecordingConnector(CurlExitCode.CouldntConnect, "unused"));
    }

    private static string NormalizedNewLines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private async Task<(int ExitCode, string StandardOutput, string StandardError)> RunAsync(IConnector connector, params string[] arguments)
    {
        Diagnostics.Arrange("command line", string.Join(" ", arguments));
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();

        int exitCode;
        using (Diagnostics.Phase("run"))
        {
            exitCode = await CurlComposition
                .CreateRunner(standardOutput, standardError, standardInput, connector, new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"), parsesAsWindowsBuild: false, parsesAsQuicBuild: true)
                .RunAsync(arguments);
        }

        Diagnostics.Act("exit code", exitCode);
        Diagnostics.Bytes("stdout", standardOutput.ToArray());
        Diagnostics.Bytes("stderr", standardError.ToArray());
        return (exitCode, Encoding.Latin1.GetString(standardOutput.ToArray()), Encoding.Latin1.GetString(standardError.ToArray()));
    }
}
