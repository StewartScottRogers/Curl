using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins when the progress meter and the <c>-#</c> bar of a transfer through an HTTP proxy's CONNECT
/// tunnel are drawn: the meter's header and zero row straight after the CONNECT request, before the
/// proxy's reply and even when it never answers, and under <c>-#</c> one spinner frame for a reply 100 ms
/// or more later, then a newline after the error line, as curl 8.21.0 draws them for <c>https</c> and
/// <c>imaps</c> alike (measured on Windows, BL-6139).
/// </summary>
[TestClass]
public sealed class CurlCommandRunnerTunnelMeterTimingTests
{
    private const string Meter =
        "  % Total    % Received % Xferd  Average Speed  Time    Time    Time   Current\n"
        + "                                 Dload  Upload  Total   Spent   Left   Speed\n"
        + "\r  0      0   0      0   0      0      0      0                              0";

    private const string Request = "CONNECT example.invalid:443 HTTP/1.1\r\n\r\n";

    private const string Reply = "HTTP/1.1 407 Auth\r\n";

    private const string Refused = "CONNECT tunnel failed, response 407";

    private const string TimedOut = "Connection timed out after 1000 milliseconds";

    private static readonly string Spinner = "\r#=#=#" + new string(' ', 74);

    private readonly ManualTimerTimeProvider clock = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("https://example.invalid/")]
    [DataRow("imaps://example.invalid/")]
    public async Task RunAsync_RefusedConnectUnderVerbose_WritesTheMeterBetweenTheRequestAndTheReply(string url)
    {
        string standardError = await RunAsync(context => RefuseAfter(context, 0), "-v", "-o", "/dev/null", url);

        // Each head line ends CR LF, which the verbose output's text mode makes CR CR LF, as curl's does.
        AssertStandardError($"> CONNECT example.invalid:443 HTTP/1.1\r\n> \r\n{Meter}< HTTP/1.1 407 Auth\r\ncurl: (7) {Refused}\n", standardError);
    }

    [TestMethod]
    [DataRow("https://example.invalid/")]
    [DataRow("imaps://example.invalid/")]
    public async Task RunAsync_UnansweredConnect_WritesTheMeterThenTheError(string url)
    {
        string standardError = await RunAsync(
            context =>
            {
                context.Events.ReportRequestHeader(Encoding.ASCII.GetBytes(Request));

                return TransferResult.Failure(CurlExitCode.OperationTimedOut, TimedOut);
            },
            "-o",
            "/dev/null",
            url);

        AssertStandardError($"{Meter}curl: (28) {TimedOut}\n", standardError);
    }

    [TestMethod]
    [DataRow("https://example.invalid/")]
    [DataRow("imaps://example.invalid/")]
    public async Task RunAsync_ConnectRefusedLaterUnderProgressBar_WritesTheSpinnerThenTheErrorAndANewline(string url)
    {
        string standardError = await RunAsync(context => RefuseAfter(context, 300), "-#", "-o", "/dev/null", url);

        AssertStandardError($"{Spinner}curl: (7) {Refused}\n\n", standardError);
    }

    [TestMethod]
    public async Task RunAsync_ConnectRefusedAtOnceUnderProgressBar_WritesTheErrorAndANewline()
    {
        string standardError = await RunAsync(context => RefuseAfter(context, 0), "-#", "-o", "/dev/null", "https://example.invalid/");

        AssertStandardError($"curl: (7) {Refused}\n\n", standardError);
    }

    [TestMethod]
    public async Task RunAsync_TunnelOpensAndTheTransferSucceeds_WritesTheMeterOnce()
    {
        string standardError = await RunAsync(
            context =>
            {
                context.Events.ReportRequestHeader(Encoding.ASCII.GetBytes(Request));
                context.Events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
                context.Progress.ReportTransferStarted();
                context.Events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);

                return TransferResult.Success(0);
            },
            "-o",
            "/dev/null",
            "https://example.invalid/");

        AssertStandardError($"{Meter}\n", standardError);
    }

    [TestMethod]
    public async Task RunAsync_RequestThatIsNoConnectFailsBeforeStarting_WritesNoMeter()
    {
        string standardError = await RunAsync(
            context =>
            {
                context.Events.ReportRequestHeader("GET / HTTP/1.1\r\n\r\n"u8);
                context.Events.ReportResponseHeader(Encoding.ASCII.GetBytes(Reply));

                return TransferResult.Failure(CurlExitCode.RecvError, "Recv failure");
            },
            "-o",
            "/dev/null",
            "https://example.invalid/");

        AssertStandardError("curl: (56) Recv failure\n", standardError);
    }

    [TestMethod]
    public void EveryOtherEvent_IsPassedOnToTheInnerEvents()
    {
        RecordingEvents inner = new();
        ProxyConnectProgressTransferEvents events = new(inner, null!);

        events.ReportInfo("info");
        events.ReportWarning("warning");
        events.ReportConnectionOpened(null!);
        events.ReportConnectionReused(null!);
        events.ReportTlsHandshake(null!);
        events.ReportTlsData([], sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(0, isProxy: true);
        events.ReportTlsEarlyData(1);
        events.ReportDataSent([]);
        events.ReportDataReceived([]);

        const string Expected = "info warning opened reused handshake tlsdata message trust verify early sent received";
        Diagnostics.Assert("events passed on", Expected, string.Join(' ', inner.Names));
        Assert.AreEqual(Expected, string.Join(' ', inner.Names));
    }

    private TransferResult RefuseAfter(ITransferContext context, long milliseconds)
    {
        context.Events.ReportRequestHeader(Encoding.ASCII.GetBytes(Request));
        clock.Advance(milliseconds);
        context.Events.ReportResponseHeader(Encoding.ASCII.GetBytes(Reply));

        return TransferResult.Failure(CurlExitCode.CouldntConnect, Refused) with
        {
            Report = new TransferReport { ProxyConnectResponseCode = 407 },
        };
    }

    private void AssertStandardError(string expected, string actual)
    {
        Diagnostics.Diff("stderr", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    private async Task<string> RunAsync(Func<ITransferContext, TransferResult> transfer, params string[] arguments)
    {
        using MemoryStream standardError = new();
        InMemoryFileSystem fileSystem = new();
        Diagnostics.ArrangeCommandLine(arguments);

        await new CurlCommandRunner(
                _ => new TransferDispatch(new ProtocolDispatcher([new ScriptedHandler(transfer)])),
                fileSystem,
                fileSystem,
                new MemoryStream(),
                standardError,
                new MemoryStream(),
                runsOnWindows: true,
                writesProgressMeter: true,
                timeProvider: clock)
            .RunAsync(arguments);

        return Encoding.Latin1.GetString(standardError.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private sealed class ScriptedHandler(Func<ITransferContext, TransferResult> transfer) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => ["https", "imaps"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(transfer(context));
    }

    private sealed class RecordingEvents : ITransferEvents
    {
        public List<string> Names { get; } = [];

        public void ReportInfo(string text) => Names.Add("info");

        public void ReportWarning(string text) => Names.Add("warning");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Names.Add("opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Names.Add("reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Names.Add("handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Names.Add("tlsdata");

        public void ReportTlsMessage(TlsMessageEvent message) => Names.Add("message");

        public void ReportTlsTrust(TlsTrustEvent trust) => Names.Add("trust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Names.Add("verify");

        public void ReportTlsEarlyData(long bytes) => Names.Add("early");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Names.Add("request");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Names.Add("response");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Names.Add("sent");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Names.Add("received");
    }
}
