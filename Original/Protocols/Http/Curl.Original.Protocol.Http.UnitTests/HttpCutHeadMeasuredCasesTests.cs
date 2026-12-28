using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what is kept of reply heads cut by the close or by <c>-m</c>, and in which order <c>-v</c> shows it, as curl
/// 8.24.0 does (measured on Windows and Linux, BL-7443, BL-7444, BL-7447). <c>-v</c> lines are those after the first
/// status line, without the connection's closing line, joined with <c>|</c>.
/// </summary>
[TestClass]
public sealed class HttpCutHeadMeasuredCasesTests
{
    private const string Ok = "HTTP/1.1 200 OK\r\n";

    private const string Interim = "HTTP/1.1 103 E\r\n";

    private const string Overflow = "Content-Length: 99999999999999999999\r\n";

    private const string TimedOut = "* Operation timed out after 1000 milliseconds with 0 bytes received";

    private const string Invalid = "* Invalid response header";

    [TestMethod]
    [DataRow(Ok + Overflow, CurlExitCode.Ok, Ok + Overflow, 1, "< " + Overflow)]
    [DataRow(Ok + "A: 1\r\r", CurlExitCode.Ok, Ok + "A: 1\r\r", 1, "< A: 1\r\r")]
    [DataRow(Ok + ": x\r", CurlExitCode.Ok, Ok + ": x\r", 1, "< : x\r")]
    [DataRow(Ok + "Content-Length: 5\r", CurlExitCode.Ok, Ok + "Content-Length: 5\r", 1, "< Content-Length: 5\r")]
    [DataRow(Ok + "Location: /a\r\nLocation: /b\r", CurlExitCode.Ok, Ok + "Location: /a\r\nLocation: /b\r", 2, "< Location: /a\r\n|< Location: /b\r")]
    [DataRow(Ok + "A: 1\r\n x\r", CurlExitCode.Ok, Ok + "A: 1 x\r", 1, "< A: 1 x\r")]
    [DataRow(Ok + "A: 1\r\n \r", CurlExitCode.Ok, Ok + "A: 1 \r", 1, "< A: 1 \r")]
    [DataRow(Ok + "bad\r", CurlExitCode.Ok, Ok, 0, "< bad\r|" + Invalid)]
    [DataRow(Ok + "A: 1\r\nbad\r", CurlExitCode.Ok, Ok + "A: 1\r\n", 1, "< A: 1\r\n|< bad\r|" + Invalid)]
    [DataRow(Interim + "A: 1\r", CurlExitCode.GotNothing, Interim + "A: 1\r", 1, "< A: 1\r|* Empty reply from server")]
    public async Task ExecuteAsync_HeadCutByTheClose_KeepsWhatCurlKeeps(string reply, CurlExitCode exitCode, string written, int headers, string shown)
    {
        MemoryStream headerOutput = new();
        RecordingTransferEvents events = new();

        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(reply), 65536), headerOutput, events, null).AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(headers, exitCode == CurlExitCode.GotNothing ? result.Report!.InformationalHeaderCount : result.Report!.ResponseHeadersStored);
        Assert.AreEqual(shown, Shown(events));
    }

    [TestMethod]
    [DataRow(Ok + "Location: /a\r\nLocation: /b\r\n", Ok + "Location: /a\r\nLocation: /b\r\n", 2, "< Location: /a\r\n|" + TimedOut + "|< Location: /b\r\n")]
    [DataRow(Ok + "A: 1\r\n", Ok + "A: 1\r\n", 1, TimedOut + "|< A: 1\r\n")]
    [DataRow(Interim + "A: 1\r\n", Interim + "A: 1\r\n", 1, TimedOut + "|< A: 1\r\n")]
    [DataRow(Ok + "A: 1\r\nB: 2\r\n", Ok + "A: 1\r\nB: 2\r\n", 2, "< A: 1\r\n|" + TimedOut + "|< B: 2\r\n")]
    [DataRow(Ok + Overflow, Ok + Overflow, 1, TimedOut + "|< " + Overflow)]
    [DataRow(Ok + "A: 1\r\n ", Ok, 0, TimedOut + "|< A: 1")]
    [DataRow(Ok + "A: 1\r\nB: 2\r", Ok + "A: 1\r\nB: 2\r", 2, "< A: 1\r\n|" + TimedOut + "|< B: 2\r")]
    [DataRow(Ok + "A: 1\r", Ok + "A: 1\r", 1, TimedOut + "|< A: 1\r")]
    [DataRow(Ok + "A: 1\r\r", Ok + "A: 1\r\r", 1, TimedOut + "|< A: 1\r\r")]
    [DataRow(Ok + "A: 1\r\n \r", Ok + "A: 1 \r", 1, TimedOut + "|< A: 1 \r")]
    [DataRow(Interim + "A: 1\r", Interim + "A: 1\r", 1, TimedOut + "|< A: 1\r")]
    [DataRow(Ok + "bad\r", Ok, 0, TimedOut + "|< bad\r|" + Invalid)]
    public async Task ExecuteAsync_HeadCutByMaxTime_ShowsWhatNoByteShowedWholeAfterTheTimeoutMessage(string reply, string written, int headers, string shown)
    {
        FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);
        StalledConnection connection = new(Encoding.Latin1.GetBytes(reply), 65536);
        RecordingTransferEvents events = new();
        MemoryStream headerOutput = new();
        Task<TransferResult> transfer = RunAsync(connection, headerOutput, events, time).AsTask();
        await connection.Stalled.WaitAsync(TimeSpan.FromSeconds(30));
        time.Advance(TimeSpan.FromMilliseconds(1000));

        TransferResult result = await transfer.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(written, Encoding.Latin1.GetString(headerOutput.ToArray()));
        Assert.AreEqual(written.Length, result.Report!.HeaderSize);
        Assert.AreEqual(headers, result.Report.ResponseHeadersStored);
        Assert.AreEqual(shown, Shown(events));
    }

    [TestMethod]
    [DataRow("\r")]
    [DataRow("\r\r")]
    public async Task ExecuteAsync_LineEndingBegunAfterAnInterimHead_CountsNoHeader(string refused)
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Encoding.Latin1.GetBytes(Interim + "A: 1\r\n\r\n" + refused), 65536), new MemoryStream(), new RecordingTransferEvents(), null)
            .AsTask().WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0, result.Report!.InformationalHeaderCount);
    }

    private static string Shown(RecordingTransferEvents events) =>
        string.Join('|', events.Events.SkipWhile(line => !line.StartsWith("< HTTP/", StringComparison.Ordinal))
            .Skip(1)
            .Where(line => !line.Contains("onnection #", StringComparison.Ordinal)));

    private static ValueTask<TransferResult> RunAsync(IConnection connection, Stream headerOutput, RecordingTransferEvents events, FakeTimeProvider? time) =>
        new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27443/"),
                Output = new MemoryStream(),
                HeaderOutput = headerOutput,
                Events = events,
                TimeProvider = time ?? TimeProvider.System,
                MaxTime = time is null ? null : TimeSpan.FromSeconds(1),
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            });
}
