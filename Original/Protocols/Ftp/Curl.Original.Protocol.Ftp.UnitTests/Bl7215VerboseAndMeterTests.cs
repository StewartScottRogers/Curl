using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// BL-7215: the <c>-v</c> lines and progress reports of a range, a size limit and a failed TLS upgrade, as curl
/// 8.24.0 wrote them (measured on Windows with <c>Record-CurlExchange.ps1 -Ftp</c> and a 26-byte file whose size
/// the server does not tell).
/// </summary>
[TestClass]
public sealed class Bl7215VerboseAndMeterTests
{
    private const string Url = "ftp://127.0.0.1:2121/az.txt";

    private const string LoggedIn = "220 ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string Passive = "229 Entering Extended Passive Mode (|||21106|)\r\n";

    private const string Unsized = Passive + "200 Type set\r\n500 Unknown command\r\n";

    private const string Transferred = "150 Opening\r\n226 Transfer complete\r\n";

    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz";

    private const string Closing = "* closing connection #0";

    [TestMethod]
    public async Task ExecuteAsync_RangeOfAFileOfUnknownSize_ReportsTheWholeReadThenTheExcess()
    {
        OrderRecorder order = new();

        FtpRun run = await RunAsync(LoggedIn + Unsized + Transferred, Alphabet, order, mutable => mutable.Range = ByteRange.Bounded(0, 4));

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual("abcde", run.OutputText);
        string[] lines = [.. order.Events.Transcript];
        int data = Array.IndexOf(lines, "<= " + Alphabet);
        Assert.IsGreaterThanOrEqualTo(0, data);
        Assert.AreEqual("* Excess found writing body: excess = 21, size = -1, maxdownload = 5, bytecount = 5", lines[data + 1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeOfTheWholeFile_ReportsNoExcess()
    {
        OrderRecorder order = new();

        FtpRun run = await RunAsync(LoggedIn + Unsized + Transferred, Alphabet, order, mutable => mutable.Range = ByteRange.Bounded(0, 25));

        Assert.AreEqual(Alphabet, run.OutputText);
        Assert.IsFalse(order.Events.Info.Exists(line => line.StartsWith("Excess found", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxFileSizeOfAFileOfUnknownSize_ReportsTheMessageThenClosing()
    {
        OrderRecorder order = new();

        FtpRun run = await RunAsync(LoggedIn + Unsized + Transferred, Alphabet, order, mutable => mutable.MaxFileSize = 5);

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, run.Result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "* Exceeded the maximum allowed file size (5) with 5 bytes", OrderRecorder.Done, Closing },
            order.Events.Transcript.TakeLast(3).ToArray());
    }

    [TestMethod]
    [DataRow(TransportSecurityLevel.Try, DisplayName = "--ssl")]
    [DataRow(TransportSecurityLevel.Required, DisplayName = "--ssl-reqd")]
    public async Task ExecuteAsync_ControlHandshakeFails_ReportsClosing(TransportSecurityLevel level)
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunTlsAsync("220 ready\r\n234 go\r\n", events, level, ConnectResult.Failed(CurlExitCode.SslConnectError, "TLS connect error"));

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(Closing, events.Transcript[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_RequiredTlsRefused_ReportsClosing()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunTlsAsync("220 ready\r\n500 no\r\n" + ScriptedConnection.NextRead + "500 no\r\n", events, TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.UseSslFailed, result.ExitCode);
        Assert.AreEqual(Closing, events.Transcript[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyPipelinedBehindAuth_ReportsClosing()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await RunTlsAsync("220 ready\r\n" + ScriptedConnection.NextRead + "234 go\r\n234 more\r\n", events, TransportSecurityLevel.Required);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Closing, events.Transcript[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_Download_ResetsTheCountersOnceBetweenTheFirstTransferCommandAndItsReply()
    {
        OrderRecorder order = new();

        await RunAsync(LoggedIn + Unsized + Transferred, Alphabet, order, _ => { });

        AssertResetBefore(order, "< 229 ");
    }

    [TestMethod]
    public async Task ExecuteAsync_QuoteBeforeTheTransfer_ResetsTheCountersBeforeTheQuotesReply()
    {
        OrderRecorder order = new();

        await RunAsync(LoggedIn + "250 fine\r\n" + Unsized + Transferred, Alphabet, order, mutable => mutable.QuoteCommands.Add("NOOP"));

        AssertResetBefore(order, "< 250 fine");
    }

    [TestMethod]
    public async Task ExecuteAsync_Upload_ResetsTheCountersOnceBeforeTheFirstTransferReply()
    {
        OrderRecorder order = new();

        await RunAsync(LoggedIn + Passive + "200 Type set\r\n" + Transferred, string.Empty, order, mutable => mutable.Upload = new MemoryStream([1, 2, 3]));

        AssertResetBefore(order, "< 229 ");
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadOfTheRoot_ResetsTheCountersAsTheTransferEndsThenReportsItDone()
    {
        OrderRecorder order = new();

        await RunAsync(LoggedIn, string.Empty, order, mutable => mutable.NoBody = true, "ftp://127.0.0.1:2121/");

        CollectionAssert.AreEqual(
            new[] { OrderRecorder.Reset, OrderRecorder.Done, "* Connection #0 to host 127.0.0.1:2121 left intact" },
            order.Events.Transcript.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyDownload_ReportsZeroBytesDownloaded()
    {
        OrderRecorder order = new();

        await RunAsync(LoggedIn + Unsized + Transferred, string.Empty, order, _ => { });

        CollectionAssert.AreEqual(new[] { 0L }, order.Downloaded);
    }

    private static void AssertResetBefore(OrderRecorder order, string replyStart)
    {
        List<string> lines = order.Events.Transcript;
        Assert.AreEqual(1, lines.Count(line => line == OrderRecorder.Reset));
        int reset = lines.IndexOf(OrderRecorder.Reset);
        Assert.StartsWith(replyStart, lines[reset + 1]);
    }

    private static Task<FtpRun> RunAsync(string replies, string data, OrderRecorder order, Action<MutableContext> adjust, string url = Url) =>
        FtpRun.ExecuteAsync(url, replies, data, context => MutableContext.Build(context, mutable =>
        {
            mutable.Events = order.Events;
            mutable.Progress = order;
            adjust(mutable);
        }));

    private static async Task<TransferResult> RunTlsAsync(string replies, RecordingTransferEvents events, TransportSecurityLevel level, params ConnectResult[] handshakes)
    {
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() },
            mutable =>
            {
                mutable.Events = events;
                mutable.SslLevel = level;
            });
        QueuedConnector connector = new(ConnectResult.Connected(ScriptedConnection.FromReplies(replies)));
        return await new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider(handshakes)).ExecuteAsync(context);
    }

    /// <summary>Records the counters reset and the done report among the events, in the order they came.</summary>
    private sealed class OrderRecorder : ITransferProgress
    {
        public const string Reset = "(counters reset)";

        public const string Done = "(done)";

        public RecordingTransferEvents Events { get; } = new();

        public List<long> Downloaded { get; } = [];

        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => Downloaded.Add(bytesSoFar);

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }

        public void ReportCountersReset() => Events.Transcript.Add(Reset);

        public void ReportTransferDone() => Events.Transcript.Add(Done);
    }
}
