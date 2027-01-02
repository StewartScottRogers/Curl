using System.Net;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins <see cref="MultiStateTraceEvents" />: curl 8.24.0's <c>[MULTI]</c> lines of a plain HTTP transfer, each
/// group beside the line or event curl writes it next to, whichever other components are traced, with every
/// event passed on unchanged (measured, BL-1188 and BL-7366 Notes).
/// </summary>
[TestClass]
public sealed class MultiStateTraceEventsTests
{
    private static readonly ConnectionOpenedEvent Opened = new()
    {
        HostName = "127.0.0.1",
        RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 47821),
        LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 64916),
        ConnectionNumber = 0,
    };

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void StartLines_AreCurlsLinesUpToConnect()
    {
        Diagnostics.Arrange("source", "MultiStateTraceEvents.StartLines");
        string[] actual = [.. MultiStateTraceEvents.StartLines(runsOnWindows: true, tracesRead: false, [])];
        Diagnostics.Act("start line count", actual.Length);

        string[] expected =
            [
                "[MULTI] [INIT] added to multi, mid=1, running=1, total=2",
                "[MULTI] [INIT] pollset[], timeouts=0, paused 0/0 (r/w)",
                "[MULTI] [INIT] multi_wait(fds=0, timeout=0) tinternal=0",
                "[MULTI] [INIT] -> [SETUP]",
                "[MULTI] [SETUP] [PGRS-STARTOP] set",
                "[MULTI] [SETUP] [PGRS-STARTSINGLE] set",
                "[MULTI] [SETUP] -> [CONNECT]",
            ];
        Diagnostics.Assert("start lines", string.Join(" | ", expected), string.Join(" | ", actual));
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void StartLines_OnLinuxTracingReadAndTimer_WaitOnOneDescriptorAndPutTheResetsAndTheTimersAsCurlDoes()
    {
        // curl 8.24.0 on Linux, -s -v --trace-config multi,timer,read (measured, BL-7366 Notes).
        string[] actual = [.. MultiStateTraceEvents.StartLines(runsOnWindows: false, tracesRead: true, ["[TIMER] [CONNECTTIMEOUT] set for 300000000us"])];
        Diagnostics.Act("start line count", actual.Length);

        string[] expected =
            [
                "[MULTI] [INIT] added to multi, mid=1, running=1, total=2",
                "[MULTI] [INIT] pollset[], timeouts=0, paused 0/0 (r/w)",
                "[MULTI] [INIT] multi_wait(fds=1, timeout=0) tinternal=0",
                "[READ] client_reset, clear readers",
                "[MULTI] [INIT] -> [SETUP]",
                "[MULTI] [SETUP] [PGRS-STARTOP] set",
                "[MULTI] [SETUP] [PGRS-STARTSINGLE] set",
                "[TIMER] [CONNECTTIMEOUT] set for 300000000us",
                "[MULTI] [SETUP] -> [CONNECT]",
                "[READ] client_reset, clear readers",
            ];
        Diagnostics.Assert("start lines", string.Join(" | ", expected), string.Join(" | ", actual));
        CollectionAssert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DataRow("h2", false, "[HTTPS-CONNECT][SETUP][HTTP/2][SSL]", "[HTTP/2][SSL]")]
    [DataRow("http/1.1", false, "[HTTPS-CONNECT][SETUP][SSL]", "[SSL]")]
    [DataRow(null, true, "[SETUP][HTTP/2]", "[HTTP/2]")]
    public void ATlsOrPriorKnowledgeConnection_NamesItsFilterChain(string? protocol, bool priorKnowledge, string connected, string reduced)
    {
        // curl 8.24.0 on Linux, https with and without h2, and --http2-prior-knowledge (measured, BL-7366 Notes).
        CallRecordingEvents inner = new();
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0, runsOnWindows: false, usesHttp2PriorKnowledge: priorKnowledge);
        events.ReportInfo("[TCP] connected on fd=5");
        if (!priorKnowledge)
        {
            events.ReportTlsHandshake(new TlsHandshakeEvent
            {
                ProtocolVersion = System.Security.Authentication.SslProtocols.Tls13,
                CipherSuite = default,
                NegotiatedApplicationProtocol = protocol,
                OfferedApplicationProtocols = [],
                ServerCertificate = null,
                CertificateVerified = false,
            });
        }

        events.ReportConnectionOpened(Opened);
        events.ReportRequestHeader("GET / HTTP/1.1\r\n"u8);
        Diagnostics.Act("recorded calls", string.Join(" | ", inner.Calls));

        CollectionAssert.Contains(inner.Calls, $"Info [MULTI] [CONNECTING] connected [CHAIN][DNS]{connected}[HAPPY-EYEBALLS][TCP]<fd=5>");
        CollectionAssert.Contains(inner.Calls, $"Info [MULTI] [CONNECTING] reduced to [CHAIN]{reduced}[TCP]<fd=5>");
        Assert.AreEqual(priorKnowledge || protocol == "h2", inner.Calls.Contains("Info [MULTI] [PROTOCONNECT] multi changed, check CONNECT_PEND queue"));
        Assert.AreEqual(!priorKnowledge, inner.Calls.Any(call => call.Contains("[PGRS-APPCONNECT]", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheMeasuredPlainTransferUnderMultiAlone_WritesCurlsLinesInCurlsOrder()
    {
        // curl 8.21.0, -s -v --trace-config multi, a 200 with Content-Length: 2 and "hi" (measured 2026-10-02, BL-1188 Notes). 8.24.0
        // writes no using HTTP/1.x line (BL-6907), so the request ends the connect groups.
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MicrosecondClock clock = new();
        MultiStateTraceEvents events = new(inner, clock, () => 0);

        clock.Microseconds = 59;
        events.ReportInfo("  Trying 127.0.0.1:47821...");
        clock.Microseconds = 633;
        events.ReportConnectionOpened(Opened);
        events.ReportRequestHeader("GET / HTTP/1.1\r\n"u8);
        clock.Microseconds = 732;
        events.ReportInfo("Request completely sent off");
        clock.Microseconds = 30768;
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportResponseHeader("Content-Length: 2\r\n"u8);
        events.ReportDataReceived("hi"u8);
        events.ReportInfo("Connection #0 to host 127.0.0.1:47821 left intact");

        Diagnostics.Act("recorded call count", inner.Calls.Count);

        string[] expected =
            [
                "Info [MULTI] [CONNECT] transfer credentials: -",
                "Info [MULTI] [CONNECT] [PGRS-POSTQUEUE] set",
                "Info [MULTI] [CONNECT] [CPOOL] added connection 0. The cache now contains 1 members",
                "Info [MULTI] [CONNECT] Curl_conn_setup() -> 0",
                "Info [MULTI] [CONNECT] -> [CONNECTING]",
                "Info [MULTI] [CONNECTING] [PGRS-NAMELOOKUP] added 59us",
                "Info   Trying 127.0.0.1:47821...",
                "Info [MULTI] [CONNECTING] pollset[fd=3 OUT], timeouts=0",
                "Info [MULTI] [CONNECTING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "Info [MULTI] [CONNECTING] [PGRS-CONNECT] added 633us",
                "Opened",
                "Info [MULTI] [CONNECTING] connected [CHAIN][DNS][SETUP][HAPPY-EYEBALLS][TCP]<fd=3>",
                "Info [MULTI] [CONNECTING] reduced to [CHAIN][TCP]<fd=3>",
                "Info [MULTI] [CONNECTING] -> [PROTOCONNECT]",
                "Info [MULTI] [PROTOCONNECT] -> [DO]",
                "Info [MULTI] [DO] xfer_setup: want_recv=1, want_send=1",
                "RequestHeader 16",
                "Info Request completely sent off",
                "Info [MULTI] [DO] -> [DID]",
                "Info [MULTI] [DID] [PGRS-PRETRANSFER] added 732us",
                "Info [MULTI] [DID] [PGRS-POSTRANSFER] added 732us",
                "Info [MULTI] [DID] -> [PERFORMING]",
                "Info [MULTI] [PERFORMING] pollset[fd=3 IN], timeouts=0",
                "Info [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "ResponseHeader 17",
                "Info [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 30768us",
                "ResponseHeader 19",
                "DataReceived 2",
                "Info [MULTI] [PERFORMING] -> [DONE]",
                "Info [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0",
                "Info [MULTI] [DONE] multi_done_locked, in use=0",
                "Info Connection #0 to host 127.0.0.1:47821 left intact",
                "Info [MULTI] [DONE] -> [COMPLETED]",
                "Info [MULTI] [COMPLETED] [TIMEOUT] all cleared",
                "Info [MULTI] [COMPLETED] -> [MSGSENT]",
                "Info [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void TheMeasuredPlainTransferUnderAll_PutsEachGroupWhereCurlPutsItAmongTheOtherComponents()
    {
        // curl 8.21.0, -s -v --trace-config all, the same exchange (measured 2026-10-02, BL-1188 Notes); the
        // [TCP] send and recv lines Curl does not write are left out.
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);

        foreach (string line in (string[])
        [
            "[DNS] [A+AAAA] created DNS filter for 127.0.0.1:47823, transport=3", "[DNS] added",
            "[DNS] [A+AAAA] cf_dns_start host 127.0.0.1:47823", "[SETUP] happy eyeballing to origin 127.0.0.1:47823",
            "[HAPPY-EYEBALLS] init ip ballers for transport 3", "  Trying 127.0.0.1:47823...",
            "[HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks", "[TCP] connected on fd=436",
        ])
        {
            events.ReportInfo(line);
        }

        events.ReportConnectionOpened(Opened);
        events.ReportInfo("[DNS] destroy");
        events.ReportInfo("[TCP] send(len=79) -> 0, 79");
        events.ReportInfo("Request completely sent off");
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportInfo("[WRITE] [OUT] done");
        events.ReportInfo("[READ] client_reset, clear readers");
        events.ReportInfo("Connection #0 to host 127.0.0.1:47823 left intact");

        Diagnostics.Act("recorded call count", inner.Calls.Count);

        string[] expected =
            [
                "Info [MULTI] [CONNECT] transfer credentials: -",
                "Info [MULTI] [CONNECT] [PGRS-POSTQUEUE] set",
                "Info [MULTI] [CONNECT] [CPOOL] added connection 0. The cache now contains 1 members",
                "Info [DNS] [A+AAAA] created DNS filter for 127.0.0.1:47823, transport=3",
                "Info [DNS] added",
                "Info [MULTI] [CONNECT] Curl_conn_setup() -> 0",
                "Info [MULTI] [CONNECT] -> [CONNECTING]",
                "Info [DNS] [A+AAAA] cf_dns_start host 127.0.0.1:47823",
                "Info [MULTI] [CONNECTING] [PGRS-NAMELOOKUP] added 0us",
                "Info [SETUP] happy eyeballing to origin 127.0.0.1:47823",
                "Info [HAPPY-EYEBALLS] init ip ballers for transport 3",
                "Info   Trying 127.0.0.1:47823...",
                "Info [HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks",
                "Info [MULTI] [CONNECTING] pollset[fd=436 OUT], timeouts=0",
                "Info [MULTI] [CONNECTING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "Info [TCP] connected on fd=436",
                "Info [MULTI] [CONNECTING] [PGRS-CONNECT] added 0us",
                "Opened",
                "Info [MULTI] [CONNECTING] connected [CHAIN][DNS][SETUP][HAPPY-EYEBALLS][TCP]<fd=436>",
                "Info [DNS] destroy",
                "Info [MULTI] [CONNECTING] reduced to [CHAIN][TCP]<fd=436>",
                "Info [MULTI] [CONNECTING] -> [PROTOCONNECT]",
                "Info [MULTI] [PROTOCONNECT] -> [DO]",
                "Info [MULTI] [DO] xfer_setup: want_recv=1, want_send=1",
                "Info [TCP] send(len=79) -> 0, 79",
                "Info Request completely sent off",
                "Info [MULTI] [DO] -> [DID]",
                "Info [MULTI] [DID] [PGRS-PRETRANSFER] added 0us",
                "Info [MULTI] [DID] [PGRS-POSTRANSFER] added 0us",
                "Info [MULTI] [DID] -> [PERFORMING]",
                "Info [MULTI] [PERFORMING] pollset[fd=436 IN], timeouts=0",
                "Info [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "ResponseHeader 17",
                "Info [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 0us",
                "Info [MULTI] [PERFORMING] -> [DONE]",
                "Info [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0",
                "Info [WRITE] [OUT] done",
                "Info [READ] client_reset, clear readers",
                "Info [MULTI] [DONE] multi_done_locked, in use=0",
                "Info Connection #0 to host 127.0.0.1:47823 left intact",
                "Info [MULTI] [DONE] -> [COMPLETED]",
                "Info [MULTI] [COMPLETED] [TIMEOUT] all cleared",
                "Info [MULTI] [COMPLETED] -> [MSGSENT]",
                "Info [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void TheConnectsWaitUnderAConnectTimeout_PutsThePollSetBeforeTheTimersAndTheWaitAfterThem()
    {
        // curl 8.24.0 on Windows, -sS -v --trace-config network --connect-timeout 5 (measured, BL-7710).
        CallRecordingEvents inner = new();
        MultiStateTraceEvents events = new(inner, TimeProvider.System, () => 0, new Curl.Engine.TransferTimers(null, TimeSpan.FromSeconds(5)), runsOnWindows: true);
        events.ReportInfo("  Trying 127.0.0.1:47823...");
        inner.Calls.Clear();

        events.ReportInfo("[TCP] cf_socket_open() -> 0, fd=440");
        events.ReportInfo("[HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks");
        events.ReportInfo("[TIMER] [CONNECTTIMEOUT] expires in 5000000us");
        events.ReportInfo("[TIMER] [CONNECTTIMEOUT] gives multi timeout in 5000ms");
        events.ReportInfo("[HAPPY-EYEBALLS] attempt [CHAIN]...[!TCP]<fd=440>");

        string[] expected =
            [
                "Info [TCP] cf_socket_open() -> 0, fd=440",
                "Info [HAPPY-EYEBALLS] adjust_pollset -> 0, 1 socks",
                "Info [MULTI] [CONNECTING] pollset[fd=440 OUT], timeouts=1",
                "Info [TIMER] [CONNECTTIMEOUT] expires in 5000000us",
                "Info [TIMER] [CONNECTTIMEOUT] gives multi timeout in 5000ms",
                "Info [MULTI] [CONNECTING] multi_wait(fds=1, timeout=1000) tinternal=5000",
                "Info [HAPPY-EYEBALLS] attempt [CHAIN]...[!TCP]<fd=440>",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void TheMeasuredReusedConnection_WritesCurlsLinesAndNoConnectGroupAndTakesNoConnectionNumber()
    {
        // curl 8.21.0, -s -v --trace-config multi, the second of two URLs on one kept-alive connection
        // (measured 2026-10-02, BL-1212 Notes).
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MicrosecondClock clock = new();
        int connectionNumbersTaken = 0;
        MultiStateTraceEvents events = new(inner, clock, () => connectionNumbersTaken++);

        events.ReportConnectionReused(null!);
        events.ReportRequestHeader("GET /b HTTP/1.1\r\n"u8);
        clock.Microseconds = 229;
        events.ReportInfo("Request completely sent off");
        clock.Microseconds = 4002;
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportInfo("Connection #0 to host 127.0.0.1:18712 left intact");

        Diagnostics.Act("connection numbers taken", connectionNumbersTaken);
        Diagnostics.Act("recorded call count", inner.Calls.Count);

        Diagnostics.Assert("connection numbers taken", 0, connectionNumbersTaken);
        Assert.AreEqual(0, connectionNumbersTaken);
        string[] expected =
            [
                "Info [MULTI] [CONNECT] transfer credentials: -",
                "Info [MULTI] [CONNECT] [PGRS-POSTQUEUE] set",
                "Reused",
                "Info [MULTI] [CONNECT] -> [CONNECTING]",
                "Info [MULTI] [CONNECTING] -> [PROTOCONNECT]",
                "Info [MULTI] [PROTOCONNECT] -> [DO]",
                "Info [MULTI] [DO] xfer_setup: want_recv=1, want_send=1",
                "RequestHeader 17",
                "Info Request completely sent off",
                "Info [MULTI] [DO] -> [DID]",
                "Info [MULTI] [DID] [PGRS-PRETRANSFER] added 229us",
                "Info [MULTI] [DID] [PGRS-POSTRANSFER] added 229us",
                "Info [MULTI] [DID] -> [PERFORMING]",
                "Info [MULTI] [PERFORMING] pollset[fd=3 IN], timeouts=0",
                "Info [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "ResponseHeader 17",
                "Info [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 4002us",
                "Info [MULTI] [PERFORMING] -> [DONE]",
                "Info [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0",
                "Info [MULTI] [DONE] multi_done_locked, in use=0",
                "Info Connection #0 to host 127.0.0.1:18712 left intact",
                "Info [MULTI] [DONE] -> [COMPLETED]",
                "Info [MULTI] [COMPLETED] [TIMEOUT] all cleared",
                "Info [MULTI] [COMPLETED] -> [MSGSENT]",
                "Info [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void TheMeasuredRefusedConnect_WritesCurlsFailedConnectAndClosingLinesInCurlsOrder()
    {
        // curl 8.21.0, -s -v --trace-config multi, http://127.0.0.1:1/, exit 7 (measured 2026-10-02, BL-1212
        // Notes); curl polls once per second of the connect, Curl once (ADR-0391).
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MicrosecondClock clock = new();
        MultiStateTraceEvents events = new(inner, clock, () => 4);

        clock.Microseconds = 69;
        events.ReportInfo("  Trying 127.0.0.1:1...");
        events.ReportInfo("connect to 127.0.0.1 port 1 from 0.0.0.0 port 0 failed: Connection refused");
        clock.Microseconds = 2024209;
        events.ReportInfo("Failed to connect to 127.0.0.1:1 after 2024 ms: Could not connect to server");
        events.ReportInfo("closing connection #4");

        Diagnostics.Act("recorded call count", inner.Calls.Count);

        string[] expected =
            [
                "Info [MULTI] [CONNECT] transfer credentials: -",
                "Info [MULTI] [CONNECT] [PGRS-POSTQUEUE] set",
                "Info [MULTI] [CONNECT] [CPOOL] added connection 4. The cache now contains 1 members",
                "Info [MULTI] [CONNECT] Curl_conn_setup() -> 0",
                "Info [MULTI] [CONNECT] -> [CONNECTING]",
                "Info [MULTI] [CONNECTING] [PGRS-NAMELOOKUP] added 69us",
                "Info   Trying 127.0.0.1:1...",
                "Info [MULTI] [CONNECTING] pollset[fd=3 OUT], timeouts=0",
                "Info [MULTI] [CONNECTING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "Info [MULTI] [CONNECTING] Curl_multi_will_close fd=3",
                "Info connect to 127.0.0.1 port 1 from 0.0.0.0 port 0 failed: Connection refused",
                "Info Failed to connect to 127.0.0.1:1 after 2024 ms: Could not connect to server",
                "Info [MULTI] [CONNECTING] failed to connect [CHAIN][!DNS][!SETUP][!HAPPY-EYEBALLS]",
                "Info [MULTI] [CONNECTING] connect failed -> 7",
                "Info [MULTI] [CONNECTING] multi_done: status: 7 prem: 1 done: 0",
                "Info [MULTI] [CONNECTING] multi_done_locked, in use=0",
                "Info [MULTI] [CONNECTING] multi_done, terminating conn #4 to 127.0.0.1:1, forbid=0, close=0, premature=1, conn_multiplex=0",
                "Info closing connection #4",
                "Info [MULTI] [CONNECTING] -> [COMPLETED]",
                "Info [MULTI] [COMPLETED] [TIMEOUT] all cleared",
                "Info [MULTI] [COMPLETED] -> [MSGSENT]",
                "Info [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void AFailedAddressBeforeOneThatConnects_WritesItsCloseAndTheConnectedLinesAfter()
    {
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);
        events.ReportInfo("connect to ::1 port 80 from :: port 0 failed: Connection refused");
        inner.Calls.Clear();

        events.ReportInfo("connect to 127.0.0.2 port 80 from 0.0.0.0 port 0 failed: Connection refused");
        events.ReportConnectionOpened(Opened);

        Diagnostics.Act("recorded call count", inner.Calls.Count);

        string[] expected =
            [
                "Info [MULTI] [CONNECTING] Curl_multi_will_close fd=3",
                "Info connect to 127.0.0.2 port 80 from 0.0.0.0 port 0 failed: Connection refused",
                "Info [MULTI] [CONNECTING] [PGRS-CONNECT] added 0us",
                "Opened",
                "Info [MULTI] [CONNECTING] connected [CHAIN][DNS][SETUP][HAPPY-EYEBALLS][TCP]<fd=3>",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    public void ASecondFailedToConnectLine_WritesNoFailedConnectLinesAgain()
    {
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);
        events.ReportInfo("Failed to connect to h:1 after 1 ms: Could not connect to server");
        inner.Calls.Clear();

        events.ReportInfo("Failed to connect to h:1 after 1 ms: Could not connect to server");

        Diagnostics.Act("recorded calls", string.Join(" | ", inner.Calls));

        Diagnostics.Assert("recorded calls", "Info Failed to connect to h:1 after 1 ms: Could not connect to server", string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(new[] { "Info Failed to connect to h:1 after 1 ms: Could not connect to server" }, inner.Calls);
    }

    [TestMethod]
    public void AShuttingDownLine_EndsTheTransferAsLeftIntactDoes()
    {
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);
        events.ReportInfo("Request completely sent off");
        inner.Calls.Clear();

        events.ReportInfo("shutting down connection #0");

        Diagnostics.Act("recorded call count", inner.Calls.Count);

        string[] expected =
            [
                "Info [MULTI] [PERFORMING] pollset[fd=3 IN], timeouts=0",
                "Info [MULTI] [PERFORMING] multi_wait(fds=3, timeout=1000) tinternal=-1",
                "Info [MULTI] [PERFORMING] [PGRS-STARTTRANSFER] added 0us",
                "Info [MULTI] [PERFORMING] -> [DONE]",
                "Info [MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0",
                "Info [MULTI] [DONE] multi_done_locked, in use=0",
                "Info [MULTI] [DONE] multi_done, terminating conn #0 to , forbid=0, close=1, premature=0, conn_multiplex=0",
                "Info shutting down connection #0",
                "Info [MULTI] [DONE] -> [COMPLETED]",
                "Info [MULTI] [COMPLETED] [TIMEOUT] all cleared",
                "Info [MULTI] [COMPLETED] -> [MSGSENT]",
                "Info [MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
            ];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    [DataRow("Connection #0 to host h:80 was closed")]
    [DataRow("A line no group is tied to")]
    public void ALineNoGroupIsTiedTo_IsPassedOnAlone(string line)
    {
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);

        Diagnostics.Arrange("line", line);

        events.ReportInfo(line);
        Diagnostics.Act("recorded calls", string.Join(" | ", inner.Calls));

        Diagnostics.Assert("recorded calls", $"Info {line}", string.Join(" | ", inner.Calls));
        CollectionAssert.AreEqual(new[] { $"Info {line}" }, inner.Calls);
    }

    [TestMethod]
    public void TheEventsNoGroupIsTiedTo_ArePassedOnUnchanged()
    {
        CallRecordingEvents inner = new();
        Diagnostics.Arrange("events", "recording inner events, microsecond clock");
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);

        events.ReportTlsHandshake(null!);
        events.ReportTlsData([1], sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(18, isProxy: false);
        events.ReportTlsEarlyData(-7);
        events.ReportDataSent([4, 5]);
        Diagnostics.Act("recorded call count", inner.Calls.Count);
        string[] expected = ["Handshake", "TlsData 1 True", "TlsMessage", "TlsTrust", "VerifyResult 18 False", "EarlyData -7", "DataSent 2"];
        Diagnostics.Assert("recorded calls", string.Join(" | ", expected), string.Join(" | ", inner.Calls));

        CollectionAssert.AreEqual(expected, inner.Calls);
    }

    [TestMethod]
    [DataRow("[HTTP/2] [1] OPENED stream for http://127.0.0.1:18463/x", DisplayName = "HTTP/2")]
    [DataRow("[HTTP/3] [0] OPENED stream for https://127.0.0.1:18463/x", DisplayName = "HTTP/3")]
    public void TheFirstStreamsOpenedLine_ComesAfterTheDoLines(string opened)
    {
        // curl 8.24.0 --http2-prior-knowledge --trace-config multi writes its [DO] lines before the OPENED line (BL-7335).
        CallRecordingEvents inner = new();
        MultiStateTraceEvents events = new(inner, new MicrosecondClock(), () => 0);
        events.ReportConnectionOpened(Opened);
        Diagnostics.Arrange("stream line", opened);

        events.ReportInfo(opened);

        int stream = inner.Calls.IndexOf("Info " + opened);
        Diagnostics.Act("call before the stream line", inner.Calls[stream - 1]);
        Assert.AreEqual("Info [MULTI] [DO] xfer_setup: want_recv=1, want_send=1", inner.Calls[stream - 1]);
        CollectionAssert.Contains(inner.Calls.Take(stream).ToList(), "Info [MULTI] [PROTOCONNECT] -> [DO]");
    }

    /// <summary>A clock that counts in microseconds and stands still until a test moves it.</summary>
    private sealed class MicrosecondClock : TimeProvider
    {
        public long Microseconds { get; set; }

        public override long TimestampFrequency => 1_000_000;

        public override long GetTimestamp() => Microseconds;
    }

    /// <summary>Records each event it is given as one line naming it and its payload's length.</summary>
    private sealed class CallRecordingEvents : ITransferEvents
    {
        public List<string> Calls { get; } = [];

        public void ReportInfo(string text) => Calls.Add($"Info {text}");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Calls.Add("Opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Calls.Add("Reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Calls.Add("Handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Calls.Add($"TlsData {bytes.Length} {sent}");

        public void ReportTlsMessage(TlsMessageEvent message) => Calls.Add("TlsMessage");

        public void ReportTlsTrust(TlsTrustEvent trust) => Calls.Add("TlsTrust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Calls.Add($"VerifyResult {verifyResult} {isProxy}");

        public void ReportTlsEarlyData(long bytes) => Calls.Add($"EarlyData {bytes}");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"RequestHeader {bytes.Length}");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"ResponseHeader {bytes.Length}");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Calls.Add($"DataSent {bytes.Length}");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Calls.Add($"DataReceived {bytes.Length}");
    }
}
