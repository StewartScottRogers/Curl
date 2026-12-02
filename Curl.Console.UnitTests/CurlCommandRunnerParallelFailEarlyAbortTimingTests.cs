using System.Collections.Concurrent;
using System.Net;
using System.Security.Authentication;

using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins which running transfers the <c>-Z --fail-early</c> abort reaches (BL-6167, ADR-1517). Measured on curl
/// 8.22.0 (Schannel): one in its TCP connect, TLS handshake or SOCKS handshake ends by itself with its own
/// result, one waiting for a response or a proxy's <c>CONNECT</c> reply is aborted with 42, and one that connects
/// after the abort is aborted as soon as it has connected.
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerParallelFailEarlyAbortTimingTests
{
    private const string Template = "n=%{urlnum} e=%{exitcode}\\n";

    private static readonly ConnectionOpenedEvent Opened = new()
    {
        HostName = "b",
        RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 80),
        LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
        ConnectionNumber = 1,
    };

    private readonly TextWaitingStream standardOutput = new();

    private readonly TextWaitingStream standardError = new();

    private readonly ManualTimerTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task RunAsync_TransferStillConnectingAtTheAbort_ReportsItsOwnFailure()
    {
        ScriptedHandler http = new(events => events.ReportInfo("  Trying 127.0.0.2:80..."));
        Task<int> run = RunAsync(http);
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");

        http.Of("/1").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");
        clock.Advance(1000);
        bool isCancelled = http.Of("/2").Token.IsCancellationRequested;
        http.Of("/2").Ending.SetResult(Refused);
        int exitCode = await run;

        Diagnostics.Assert("connecting transfer cancelled", false, isCancelled);
        Diagnostics.Diff("stdout", "n=0 e=7\nn=1 e=7\n", Output);
        Assert.IsFalse(isCancelled);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("n=0 e=7\nn=1 e=7\n", Output);
    }

    [TestMethod]
    public async Task RunAsync_ConnectingTransferBesideAnAbortedOne_CarriesOnToItsOwnFailure()
    {
        ScriptedHandler http = new(events => events.ReportInfo("  Trying 127.0.0.2:80..."));
        Task<int> run = RunAsync(http, "http://c/3");
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");
        await http.WhenStartedAsync("/3");

        http.Of("/1").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");
        clock.Advance(1000);
        await standardOutput.WhenEndsWithAsync("n=2 e=42\n");
        bool isCancelled = http.Of("/2").Token.IsCancellationRequested;
        http.Of("/2").Ending.SetResult(Refused);
        int exitCode = await run;

        Diagnostics.Diff("stdout", "n=0 e=7\nn=2 e=42\nn=1 e=7\n", Output);
        Assert.IsFalse(isCancelled);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("n=0 e=7\nn=2 e=42\nn=1 e=7\n", Output);
    }

    [TestMethod]
    public async Task RunAsync_SeveralAbortedBesideAConnectingOne_AreReportedInCommandLineOrderBeforeItEnds()
    {
        ScriptedHandler http = new(events => events.ReportInfo("  Trying 127.0.0.2:80..."));
        Task<int> run = RunAsync(http, "http://c/3", "http://d/4", "http://e/5");
        foreach (string path in (string[])["/1", "/2", "/3", "/4", "/5"])
        {
            await http.WhenStartedAsync(path);
        }

        http.Of("/3").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=2 e=7\n");
        clock.Advance(1000);
        await standardOutput.WhenEndsWithAsync("n=4 e=42\n");
        http.Of("/2").Ending.SetResult(Refused);
        int exitCode = await run;

        const string Expected = "n=2 e=7\nn=0 e=42\nn=3 e=42\nn=4 e=42\nn=1 e=7\n";
        Diagnostics.Diff("stdout", Expected, Output);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(Expected, Output);
    }

    [TestMethod]
    public async Task RunAsync_TransferNeverAddedBesideAnAbortedOne_IsReportedAfterIt()
    {
        ScriptedHandler http = new(_ => { });
        Task<int> run = RunAsync(http, "--parallel-max", "2", "http://c/3");
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");

        http.Of("/2").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=1 e=7\n");
        clock.Advance(1000);
        int exitCode = await run;

        const string Expected = "n=1 e=7\nn=0 e=42\nn=2 e=7\n";
        Diagnostics.Diff("stdout", Expected, Output);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual(Expected, Output);
    }

    [TestMethod]
    public async Task RunAsync_TransferConnectingAfterTheAbort_IsAbortedOnceConnected()
    {
        ScriptedHandler http = new(events => events.ReportInfo("  Trying 127.0.0.2:80..."));
        Task<int> run = RunAsync(http);
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");

        http.Of("/1").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");
        clock.Advance(1000);
        http.Of("/2").Events!.ReportConnectionOpened(Opened);
        int exitCode = await run;

        Diagnostics.Diff("stdout", "n=0 e=7\nn=1 e=42\n", Output);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("n=0 e=7\nn=1 e=42\n", Output);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunAsync_ConnectedTransferAwaitingAReply_IsAbortedAfterTheDelay(bool throughAProxyConnect)
    {
        ScriptedHandler http = new(events =>
        {
            events.ReportInfo("  Trying 127.0.0.1:80...");
            if (throughAProxyConnect)
            {
                events.ReportRequestHeader("CONNECT b:80 HTTP/1.1\r\n\r\n"u8);
            }
            else
            {
                events.ReportConnectionOpened(Opened);
            }
        });
        Task<int> run = RunAsync(http);
        await http.WhenStartedAsync("/1");
        await http.WhenStartedAsync("/2");

        http.Of("/1").Ending.SetResult(Refused);
        await standardOutput.WhenEndsWithAsync("n=0 e=7\n");
        clock.Advance(1000);
        int exitCode = await run;

        Diagnostics.Diff("stdout", "n=0 e=7\nn=1 e=42\n", Output);
        Assert.AreEqual(7, exitCode);
        Assert.AreEqual("n=0 e=7\nn=1 e=42\n", Output);
    }

    [TestMethod]
    [DataRow("opened")]
    [DataRow("reused")]
    [DataRow("request")]
    [DataRow("sent")]
    [DataRow("received")]
    public void NoteConnected_FromAConnectionRequestOrData_LetsTheRunsAbortThrough(string reported)
    {
        using CancellationTokenSource runAbort = new();
        ParallelTransferAbort abort = new(CancellationToken.None, runAbort.Token, NewState());
        ConnectWatchingTransferEvents events = new(new RecordingEvents(), abort);
        events.ReportInfo("  Trying 127.0.0.1:80...");
        runAbort.Cancel();
        bool cancelledWhileConnecting = abort.Token.IsCancellationRequested;

        switch (reported)
        {
            case "opened":
                events.ReportConnectionOpened(Opened);
                break;
            case "reused":
                events.ReportConnectionReused(null!);
                break;
            case "request":
                events.ReportRequestHeader("GET"u8);
                break;
            case "sent":
                events.ReportDataSent("a"u8);
                break;
            default:
                events.ReportDataReceived("a"u8);
                break;
        }

        Diagnostics.Assert("cancelled while connecting", false, cancelledWhileConnecting);
        Diagnostics.Assert("cancelled once connected", true, abort.Token.IsCancellationRequested);
        Assert.IsFalse(cancelledWhileConnecting);
        Assert.IsFalse(abort.IsConnecting);
        Assert.IsTrue(abort.Token.IsCancellationRequested);
    }

    [TestMethod]
    public void ConnectWatchingEvents_EveryReport_IsPassedOnAndOnlyATryingLineStartsConnecting()
    {
        using CancellationTokenSource runAbort = new();
        ParallelTransferAbort abort = new(CancellationToken.None, runAbort.Token, NewState());
        RecordingEvents inner = new();
        ConnectWatchingTransferEvents events = new(inner, abort);

        events.ReportInfo("Host b:80 was resolved.");
        events.ReportWarning("w");
        events.ReportResponseHeader("a"u8);
        events.ReportTlsHandshake(new TlsHandshakeEvent { ProtocolVersion = SslProtocols.Tls13, CipherSuite = null, NegotiatedApplicationProtocol = null, OfferedApplicationProtocols = [], ServerCertificate = null, CertificateVerified = false });
        events.ReportTlsData("a"u8, sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(0, isProxy: false);
        events.ReportTlsEarlyData(1);
        events.ReportConnectionOpened(Opened);
        events.ReportConnectionReused(null!);
        events.ReportRequestHeader("a"u8);
        events.ReportDataSent("a"u8);
        events.ReportDataReceived("a"u8);

        Diagnostics.Assert("reports passed on", 14, inner.Reports.Count);
        Assert.HasCount(14, inner.Reports);
        Assert.IsFalse(abort.IsConnecting);
        Assert.IsFalse(abort.Token.IsCancellationRequested);
    }

    private static TransferResult Refused => TransferResult.Failure(CurlExitCode.CouldntConnect, "refused");

    private string Output => standardOutput.Text;

    /// <summary>Runs transfers to different hosts under <c>-Z --fail-early</c> through <paramref name="handler" />.</summary>
    private Task<int> RunAsync(IProtocolHandler handler, params string[] moreUrls)
    {
        InMemoryFileSystem fileSystem = new();
        string[] arguments = ["-Z", "--fail-early", "-s", "-w", Template, "http://a/1", "http://b/2", .. moreUrls];
        Diagnostics.Arrange("arguments", string.Join(' ', arguments));
        return new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([handler])),
                fileSystem,
                fileSystem,
                standardOutput,
                standardError,
                new MemoryStream(),
                runsOnWindows: false,
                timeProvider: clock)
            .RunAsync(arguments)
            .WaitAsync(TimeSpan.FromSeconds(30));
    }

    /// <summary>One held transfer: what it reports to, its token, and the result the test ends it with.</summary>
    private sealed class ScriptedTransfer
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<TransferResult> Ending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ITransferEvents? Events { get; set; }

        public CancellationToken Token { get; set; }
    }

    /// <summary>
    /// Holds each transfer until the test ends it or its token is cancelled; <paramref name="reportSecond" />
    /// makes the second transfer's reports before it is held.
    /// </summary>
    private sealed class ScriptedHandler(Action<ITransferEvents> reportSecond) : IProtocolHandler
    {
        private readonly ConcurrentDictionary<string, ScriptedTransfer> transfers = new();

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ScriptedTransfer Of(string path) => transfers.GetOrAdd(path, _ => new ScriptedTransfer());

        public Task WhenStartedAsync(string path) => Of(path).Started.Task.WaitAsync(TimeSpan.FromSeconds(30));

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            ScriptedTransfer transfer = Of(context.Url.AbsolutePath);
            transfer.Events = context.Events;
            transfer.Token = context.CancellationToken;
            if (context.Url.AbsolutePath == "/2")
            {
                reportSecond(context.Events);
            }

            transfer.Started.TrySetResult();
            return await transfer.Ending.Task.WaitAsync(context.CancellationToken);
        }
    }

    private sealed class RecordingEvents : ITransferEvents
    {
        public List<string> Reports { get; } = [];

        public void ReportInfo(string text) => Reports.Add("info");

        public void ReportWarning(string text) => Reports.Add("warning");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Reports.Add("opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Reports.Add("reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Reports.Add("handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Reports.Add("tls data");

        public void ReportTlsMessage(TlsMessageEvent message) => Reports.Add("tls message");

        public void ReportTlsTrust(TlsTrustEvent trust) => Reports.Add("trust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Reports.Add("verify");

        public void ReportTlsEarlyData(long bytes) => Reports.Add("early data");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Reports.Add("request");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Reports.Add("response");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Reports.Add("sent");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Reports.Add("received");
    }

    private static RunningTransferState NewState()
    {
        StandardOutputFailureDeferringStream standardOutput = new(new MemoryStream());
        return new RunningTransferState(0, Array.Empty<Curl.Cli.CommandLineOptions>(), CancellationToken.None, standardOutput, standardOutput);
    }
}
