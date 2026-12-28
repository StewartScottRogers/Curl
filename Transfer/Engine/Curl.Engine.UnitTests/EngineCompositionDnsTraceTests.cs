using Curl.Cli;
using Curl.Console;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins curl 8.21.0's <c>[DNS]</c> lines under <c>-v --trace-config dns</c>, <c>doh</c> or <c>all</c>
/// for a plain transfer to <c>127.0.0.1</c>, measured with <c>Record-CurlExchange.ps1</c> on 2026-10-02
/// (BL-1102 Notes), and their absence without one of those components; beside them the <c>[SETUP]</c>
/// lines (BL-1103) and the <c>[HAPROXY]</c> lines of <c>--haproxy-protocol</c> (BL-1160). The server is a
/// <see cref="ScriptedConnector" />, so no socket is opened.
/// </summary>
[TestClass]
public sealed class EngineCompositionDnsTraceTests
{
    private static readonly int Ipv6Family = OperatingSystem.IsWindows() ? 23 : OperatingSystem.IsMacOS() ? 30 : 10;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("dns")]
    [DataRow("tls,DNS")]
    public async Task Connect_UnderTraceConfigDns_WritesTheDnsFilterLinesAroundTheConnect(string components)
    {
        // curl -s -v --trace-config dns http://127.0.0.1:47110/
        List<string> lines = await ConnectAsync("-v", "--trace-config", components);

        CollectionAssert.AreEqual(
            new[]
            {
                "[DNS] [A+AAAA] created DNS filter for 127.0.0.1:47110, transport=3",
                "[DNS] [A+AAAA] cf_dns_start host 127.0.0.1:47110",
                "[DNS] cache lookup 127.0.0.1:47110 queries=A+AAAA -> 0 not found",
                "[DNS] [A+AAAA] hostip_resolv started -> 0",
                "[DNS] cached entry for 127.0.0.1:47110 queries=A+AAAA",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] get 0th result for 127.0.0.1:47110, family=2, dns=1",
                "  Trying 127.0.0.1:47110...",
                "[DNS] get 1th result for 127.0.0.1:47110, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] get 1th result for 127.0.0.1:47110, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=0",
                "[DNS] connected filter chain below",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=1",
                "Established connection",
                "[DNS] removing connected setup filter",
                "[DNS] destroy",
            },
            lines);
    }

    [TestMethod]
    [DataRow("tls")]
    [DataRow("dns,-dns")]
    [DataRow("all,-all")]
    [DataRow("doh")]
    public async Task Connect_WithoutTheDnsComponent_WritesNoDnsLine(string components)
    {
        List<string> lines = await ConnectAsync("-v", "--trace-config", components);

        CollectionAssert.AreEqual(new[] { "  Trying 127.0.0.1:47110...", "Established connection" }, lines);
    }

    [TestMethod]
    [DataRow("-vv")]
    [DataRow("-vvv")]
    [DataRow("-v", "--trace-config", "setup")]
    [DataRow("--trace-config", "-setup", "-vv")]
    [DataRow("-vv", "--trace-config", "-network")]
    public async Task Connect_WithTheSetupComponent_WritesTheSetupFilterLinesAroundTheConnect(params string[] arguments)
    {
        // curl -s -vv http://127.0.0.1:47320/ and curl -s -v --trace-config setup (BL-1103 Notes).
        List<string> lines = await ConnectAsync(arguments);

        CollectionAssert.AreEqual(
            new[]
            {
                "[SETUP] happy eyeballing to origin 127.0.0.1:47110",
                "  Trying 127.0.0.1:47110...",
                "Established connection",
                "[SETUP] removing connected setup filter",
                "[SETUP] destroy",
            },
            lines);
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "all")]
    [DataRow("-vvvv")]
    [DataRow("-v", "--trace-config", "setup,dns")]
    public async Task Connect_WithTheSetupAndDnsComponents_WritesBothFiltersLinesInCurlsOrder(params string[] arguments)
    {
        // The [SETUP] and [DNS] lines of curl -s -vvvv and --trace-config all -v (BL-1103 Notes).
        List<string> lines = await ConnectAsync(arguments);

        CollectionAssert.AreEqual(
            new[]
            {
                "[DNS] [A+AAAA] created DNS filter for 127.0.0.1:47110, transport=3",
                "[DNS] [A+AAAA] cf_dns_start host 127.0.0.1:47110",
                "[DNS] cache lookup 127.0.0.1:47110 queries=A+AAAA -> 0 not found",
                "[DNS] [A+AAAA] hostip_resolv started -> 0",
                "[DNS] cached entry for 127.0.0.1:47110 queries=A+AAAA",
                "[SETUP] happy eyeballing to origin 127.0.0.1:47110",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] get 0th result for 127.0.0.1:47110, family=2, dns=1",
                "  Trying 127.0.0.1:47110...",
                "[DNS] get 1th result for 127.0.0.1:47110, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] get 1th result for 127.0.0.1:47110, family=2, dns=1",
                $"[DNS] get 0th result for 127.0.0.1:47110, family={Ipv6Family}, dns=1",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=0",
                "[DNS] connected filter chain below",
                "[DNS] Curl_conn_connect(block=0) -> 0, done=1",
                "Established connection",
                "[DNS] removing connected setup filter",
                "[DNS] destroy",
                "[SETUP] removing connected setup filter",
                "[SETUP] destroy",
            },
            WithoutConnectAttemptLines(lines));
    }

    [TestMethod]
    [DataRow("-v")]
    [DataRow("-vv", "--trace-config", "-setup")]
    [DataRow("-vv", "--trace-config", "-all")]
    [DataRow("-vv", "-v")]
    [DataRow("-vv", "--no-verbose", "-v")]
    [DataRow("-v", "--trace-config", "network")]
    public async Task Connect_WithoutTheSetupComponent_WritesNoSetupLine(params string[] arguments)
    {
        List<string> lines = await ConnectAsync(arguments);

        Assert.IsFalse(lines.Any(line => line.StartsWith("[SETUP]", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "setup,haproxy")]
    [DataRow("-v", "--trace-config", "setup,proxy")]
    public async Task Connect_WithTheSetupAndHaproxyComponents_WritesTheHaproxyFilterLinesAfterTheSetupLines(params string[] arguments)
    {
        // curl -s -v --trace-config setup,haproxy --haproxy-protocol http://127.0.0.1:18475/x (BL-1160 Notes),
        // [DNS] lines (on under -vvvv) aside.
        List<string> lines = await ConnectAsync([.. arguments, "--haproxy-protocol"]);

        CollectionAssert.AreEqual(
            new[]
            {
                "[SETUP] happy eyeballing to origin 127.0.0.1:47110",
                "  Trying 127.0.0.1:47110...",
                "[SETUP] added HAPROXY filter",
                "Established connection",
                "[SETUP] removing connected setup filter",
                "[SETUP] destroy",
                "[HAPROXY] removing connected setup filter",
                "[HAPROXY] destroy",
            },
            WithoutConnectAttemptLines(lines).Where(line => !line.StartsWith("[DNS]", StringComparison.Ordinal)).ToArray());
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "haproxy")]
    [DataRow("-v", "--trace-config", "proxy")]
    public async Task Connect_WithTheHaproxyComponent_WritesItsRemovalAfterTheConnection(params string[] arguments)
    {
        // curl -s -v --trace-config haproxy --haproxy-protocol http://127.0.0.1:18471/x (BL-1160 Notes).
        List<string> lines = await ConnectAsync([.. arguments, "--haproxy-protocol"]);

        CollectionAssert.AreEqual(
            new[] { "  Trying 127.0.0.1:47110...", "Established connection", "[HAPROXY] removing connected setup filter", "[HAPROXY] destroy" },
            lines);
    }

    [TestMethod]
    [DataRow("-v", "--haproxy-protocol")]
    [DataRow("-v", "--trace-config", "network", "--haproxy-protocol")]
    [DataRow("-v", "--trace-config", "haproxy")]
    public async Task Connect_WithoutTheHaproxyComponentOrProtocol_WritesNoHaproxyLine(params string[] arguments)
    {
        List<string> lines = await ConnectAsync(arguments);

        Assert.IsFalse(lines.Any(line => line.StartsWith("[HAPROXY]", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void CreateTransports_UnderTraceConfigDns_TracesTheDnsFilterAndPointsTheResolverEvents()
    {
        Diagnostics.Arrange("traced arguments", "-v --trace-config dns");
        Diagnostics.Arrange("plain arguments", "-v");
        CurlTransports traced = EngineComposition.CreateTransports(EasyOptionsFromCommandLine.ToolOptionsOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.NetworkOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.TlsOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.HttpOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.ProxyOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.AuthenticationOf(Parse("-v", "--trace-config", "dns")), EasyOptionsFromCommandLine.TraceComponentsOf(Parse("-v", "--trace-config", "dns")));
        CurlTransports plain = EngineComposition.CreateTransports(EasyOptionsFromCommandLine.ToolOptionsOf(Parse("-v")), EasyOptionsFromCommandLine.NetworkOf(Parse("-v")), EasyOptionsFromCommandLine.TlsOf(Parse("-v")), EasyOptionsFromCommandLine.HttpOf(Parse("-v")), EasyOptionsFromCommandLine.ProxyOf(Parse("-v")), EasyOptionsFromCommandLine.AuthenticationOf(Parse("-v")));

        Diagnostics.Act("traced: traces DNS filter", traced.TcpConnector.TracesDnsFilter);
        Diagnostics.Act("plain: traces DNS filter", plain.TcpConnector.TracesDnsFilter);
        Diagnostics.Assert("traced: traces DNS filter", true, traced.TcpConnector.TracesDnsFilter);
        Assert.IsTrue(traced.TcpConnector.TracesDnsFilter);
        Diagnostics.Assert("traced.TcpConnector.ResolverEvents is not null", true, traced.TcpConnector.ResolverEvents is not null);
        Assert.IsNotNull(traced.TcpConnector.ResolverEvents);
        Assert.IsFalse(plain.TcpConnector.TracesDnsFilter);
        Assert.IsNull(plain.TcpConnector.ResolverEvents);
    }

    [TestMethod]
    [DataRow("happy-eyeballs", true, false)]
    [DataRow("tcp", false, true)]
    [DataRow("network", true, true)]
    [DataRow("all", true, true)]
    [DataRow("dns,setup", false, false)]
    public async Task Connect_UnderTraceConfig_WritesTheHappyEyeballsAndTcpLinesOfItsComponents(string components, bool happyEyeballs, bool tcp)
    {
        // curl -s -v --trace-config happy-eyeballs, tcp and network (BL-1161 Notes).
        List<string> lines = await ConnectAsync("-v", "--trace-config", components);

        Diagnostics.Assert("happy eyeballs connected line present", happyEyeballs, lines.Contains("[HAPPY-EYEBALLS] Connected to 127.0.0.1 (127.0.0.1) port 47110"));
        Assert.AreEqual(happyEyeballs, lines.Contains("[HAPPY-EYEBALLS] Connected to 127.0.0.1 (127.0.0.1) port 47110"));
        Diagnostics.Assert("happy eyeballs destroy line present", happyEyeballs, lines.Contains("[HAPPY-EYEBALLS] destroy"));
        Assert.AreEqual(happyEyeballs, lines.Contains("[HAPPY-EYEBALLS] destroy"));
        Diagnostics.Assert("tcp connected line present", tcp, lines.Contains("[TCP] connected on fd=3"));
        Assert.AreEqual(tcp, lines.Contains("[TCP] connected on fd=3"));
        Assert.AreEqual(happyEyeballs || tcp, lines.Any(line => line.StartsWith("[HAPPY-EYEBALLS]", StringComparison.Ordinal) || line.StartsWith("[TCP]", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("-vvvv")]
    [DataRow("-v", "--trace-config", "network")]
    public async Task Connect_UnderVvvvOrNetwork_WritesBothComponentsLines(params string[] arguments)
    {
        // curl -s -vvvv and -v --trace-config network (BL-1103 and BL-1161 Notes).
        List<string> lines = await ConnectAsync(arguments);

        CollectionAssert.IsSubsetOf(
            new[] { "[HAPPY-EYEBALLS] starting first attempt for ipv4 -> 0", "[TCP] cf_socket_open() -> 0, fd=3", "[HAPPY-EYEBALLS] removing connected setup filter" },
            lines);
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "timer")]
    [DataRow("-v", "--trace-config", "network")]
    [DataRow("-v", "--trace-config", "all")]
    [DataRow("-vvvv")]
    public async Task Connect_WithTheTimerComponent_WritesTheHappyEyeballsTimerClearedLine(params string[] arguments)
    {
        // curl -s -v --trace-config timer http://127.0.0.1:P/ (BL-1186 Notes): cleared once connected.
        List<string> lines = await ConnectAsync(arguments);

        Diagnostics.Assert("timer cleared line count", 1, lines.Count(line => line == "[TIMER] [HAPPY_EYEBALLS] cleared"));
        Assert.AreEqual(1, lines.Count(line => line == "[TIMER] [HAPPY_EYEBALLS] cleared"));
        Assert.IsGreaterThan(lines.IndexOf("[TIMER] [HAPPY_EYEBALLS] cleared"), lines.IndexOf("Established connection"));
    }

    [TestMethod]
    public async Task Connect_UnderTraceConfigTimer_WritesClearedBetweenTryingAndEstablished()
    {
        // curl -s -v --trace-config timer http://127.0.0.1:P/ (BL-1186 Notes).
        List<string> lines = await ConnectAsync("-v", "--trace-config", "timer");

        CollectionAssert.AreEqual(
            new[]
            {
                "[TIMER] [CONNECTTIMEOUT] set for 300000000us",
                "  Trying 127.0.0.1:47110...",
                "[TIMER] [CONNECTTIMEOUT] gives multi timeout in 300000ms",
                "[TIMER] [HAPPY_EYEBALLS] cleared",
                "Established connection",
            },
            lines);
    }

    [TestMethod]
    public async Task Connect_UnderTraceConfigTimerWithAConnectTimeout_WritesTheConnectTimeoutSetAndGivesLinesButNoExpiresIn()
    {
        // curl -s -v --trace-config timer --connect-timeout 1 http://127.0.0.1:P/ (BL-1210 Notes).
        List<string> lines = await ConnectAsync("-v", "--trace-config", "timer", "--connect-timeout", "1");

        CollectionAssert.AreEqual(
            new[]
            {
                "[TIMER] [CONNECTTIMEOUT] set for 1000000us",
                "  Trying 127.0.0.1:47110...",
                "[TIMER] [CONNECTTIMEOUT] gives multi timeout in 1000ms",
                "[TIMER] [HAPPY_EYEBALLS] cleared",
                "Established connection",
            },
            lines);
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "network", "--connect-timeout", "1")]
    [DataRow("-v", "--trace-config", "timer,multi", "--connect-timeout", "1")]
    [DataRow("-v", "--trace-config", "all", "--connect-timeout", "1")]
    [DataRow("-vvvv", "--connect-timeout", "1")]
    public async Task Connect_WithTheTimerAndMultiComponentsAndAConnectTimeout_WritesTheExpiresInLine(params string[] arguments)
    {
        // curl -s -v --trace-config network --connect-timeout 1 http://127.0.0.1:P/ (BL-1210 Notes).
        List<string> lines = await ConnectAsync(arguments);

        string[] timerLines = [.. lines.Where(line => line.StartsWith("[TIMER] [CONNECTTIMEOUT]", StringComparison.Ordinal))];
        CollectionAssert.AreEqual(
            new[]
            {
                "[TIMER] [CONNECTTIMEOUT] set for 1000000us",
                "[TIMER] [CONNECTTIMEOUT] expires in 1000000us",
                "[TIMER] [CONNECTTIMEOUT] gives multi timeout in 1000ms",
            },
            timerLines);
    }

    [TestMethod]
    public async Task Connect_UnderTraceConfigTimerWithMaxTime_WritesTheTimeoutsSetAndGivesLines()
    {
        // curl -s -v --trace-config timer -m 5 http://127.0.0.1:P/ (BL-1258 Notes).
        List<string> lines = await ConnectAsync("-v", "--trace-config", "timer", "-m", "5");

        CollectionAssert.AreEqual(
            new[]
            {
                "[TIMER] [TIMEOUT] set for 5000000us",
                "[TIMER] [CONNECTTIMEOUT] set for 300000000us",
                "  Trying 127.0.0.1:47110...",
                "[TIMER] [TIMEOUT] gives multi timeout in 5000ms",
                "[TIMER] [HAPPY_EYEBALLS] cleared",
                "Established connection",
            },
            lines);
    }

    [TestMethod]
    [DataRow("5", "1", "CONNECTTIMEOUT")]
    [DataRow("1", "5", "TIMEOUT")]
    public async Task Connect_UnderTraceConfigTimerWithMaxTimeAndAConnectTimeout_SetsBothAndTheNearestGivesTheMultiTimeout(
        string maxTime, string connectTimeout, string nearest)
    {
        // curl -s -v --trace-config timer -m 5 --connect-timeout 1, and -m 1 --connect-timeout 5 (BL-1258 Notes).
        List<string> lines = await ConnectAsync("-v", "--trace-config", "timer", "-m", maxTime, "--connect-timeout", connectTimeout);

        CollectionAssert.AreEqual(
            new[]
            {
                $"[TIMER] [TIMEOUT] set for {maxTime}000000us",
                $"[TIMER] [CONNECTTIMEOUT] set for {connectTimeout}000000us",
                "  Trying 127.0.0.1:47110...",
                $"[TIMER] [{nearest}] gives multi timeout in 1000ms",
                "[TIMER] [HAPPY_EYEBALLS] cleared",
                "Established connection",
            },
            lines);
    }

    [TestMethod]
    public async Task Connect_UnderTraceConfigTimerWithMaxTimeZero_WritesNoTimeoutLine()
    {
        List<string> lines = await ConnectAsync("-v", "--trace-config", "timer", "-m", "0");

        Assert.IsFalse(lines.Any(line => line.StartsWith("[TIMER] [TIMEOUT]", StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("-v", "--trace-config", "timer")]
    [DataRow("-v", "--trace-config", "network")]
    [DataRow("-v", "--trace-config", "timer", "--connect-timeout", "0")]
    public async Task Connect_WithoutAConnectTimeout_WritesTheDefaultConnectTimeoutsLine(params string[] arguments)
    {
        // curl 8.24.0 sets its default 300-second connect timeout's timer too (BL-7366 Notes).
        List<string> lines = await ConnectAsync(arguments);

        CollectionAssert.Contains(lines, "[TIMER] [CONNECTTIMEOUT] set for 300000000us");
    }

    [TestMethod]
    [DataRow("-v")]
    [DataRow("-vvv")]
    [DataRow("-v", "--trace-config", "happy-eyeballs,tcp,dns,setup")]
    [DataRow("-v", "--trace-config", "timer,-timer")]
    [DataRow("-v", "--trace-config", "all,-all")]
    public async Task Connect_WithoutTheTimerComponent_WritesNoTimerLine(params string[] arguments)
    {
        List<string> lines = await ConnectAsync(arguments);

        Assert.IsFalse(lines.Any(line => line.StartsWith("[TIMER]", StringComparison.Ordinal)));
    }

    private static string[] WithoutConnectAttemptLines(List<string> lines) =>
        [.. lines.Where(line => !line.StartsWith("[HAPPY-EYEBALLS]", StringComparison.Ordinal) && !line.StartsWith("[TCP]", StringComparison.Ordinal) && !line.StartsWith("[TIMER]", StringComparison.Ordinal))];

    private async Task<List<string>> ConnectAsync(params string[] arguments)
    {
        Diagnostics.Arrange("arguments", string.Join(' ', arguments.Append("http://127.0.0.1:47110/")));
        CommandLineOptions options = Parse(arguments);
        TcpConnector connector = EngineComposition.CreateTcpConnector(
            EasyOptionsFromCommandLine.ToolOptionsOf(options), EasyOptionsFromCommandLine.TraceComponentsOf(options), EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.HttpOf(options), EasyOptionsFromCommandLine.ProxyOf(options), EasyOptionsFromCommandLine.AuthenticationOf(options),
            new SystemDnsResolver(),
            new ScriptedTcpDialer(new ScriptedConnector([])),
            new PassThroughTlsProvider(),
            // A clock that does not move, so no -m or --connect-timeout of these cases can pass on a busy computer (BL-7380).
            new TimerManualTimeProvider(),
            HttpProxyTunnelOptions.Default);
        LineRecordingEvents events = new();

        ConnectResult result;
        using (Diagnostics.Phase("connect"))
        {
            result = await connector.ConnectAsync(new ConnectTarget("127.0.0.1", 47110, false) { Events = events }, CancellationToken.None);
        }

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Act("info lines", string.Join(" | ", events.Lines));

        Diagnostics.Assert("result.Connection is not null", true, result.Connection is not null);
        Assert.IsNotNull(result.Connection);
        return events.Lines;
    }

    private static CommandLineOptions Parse(params string[] arguments)
    {
        CommandLineParseResult parsed = CommandLineParser.Parse([.. arguments, "http://127.0.0.1:47110/"], _ => true);
        Assert.IsTrue(parsed.IsAccepted);
        return parsed.Options;
    }

    /// <summary>Records the info lines and, in their place, <c>Established connection</c>; drops the rest.</summary>
    private sealed class LineRecordingEvents : ITransferEvents
    {
        public List<string> Lines { get; } = [];

        public void ReportInfo(string text) => Lines.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Lines.Add("Established connection");

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
