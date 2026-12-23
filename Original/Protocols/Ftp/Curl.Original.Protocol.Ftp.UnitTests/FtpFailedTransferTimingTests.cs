using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-6099: an <c>ftp://</c> transfer that fails or is cancelled before its data transfer
/// reports <c>%{time_pretransfer}</c>, <c>%{time_posttransfer}</c> and <c>%{time_starttransfer}</c>
/// equal to <c>%{time_total}</c>; one that fails later keeps the times it had reached.
/// </summary>
/// <remarks>
/// Measured on 2026-11-28 with curl 8.22.0 (Schannel) against <c>Record-CurlExchange.ps1 -Ftp</c>:
/// a refused <c>PASS</c> (67), greeting (8), <c>CWD</c> (9), <c>TYPE</c> (17), <c>EPSV</c> and
/// <c>PASV</c> (13), <c>RETR</c> (78), <c>LIST</c> (19), <c>STOR</c> (25), <c>-Q</c> command (21),
/// <c>--max-filesize</c> (63), and <c>-m 1</c> on a stalled greeting, <c>USER</c> or <c>RETR</c>
/// (28) all write three times equal to the total. A refused post-transfer quote (21) and
/// <c>-m 1</c> on a held data connection write <c>%{time_pretransfer}</c> below
/// <c>%{time_starttransfer}</c> below <c>%{time_total}</c>.
/// <para>
/// BL-6125, measured on 2026-11-29 the same way: a download whose data connection never returned a
/// byte or an end of data (<c>RETR</c> answered <c>150</c> and nothing served, ending in 56 or under
/// <c>-m 1</c> in 28; a data connection held open empty under <c>-m 1</c>) writes
/// <c>%{time_starttransfer}</c> 0.000000. One whose data connection ended with no byte (18, after
/// <c>226</c> or <c>426</c>) writes it below <c>%{time_total}</c>. A file <c>SIZE</c> announces as
/// 0 bytes is the same: curl waits for its data connection to send or end, and downloads nothing.
/// </para>
/// </remarks>
[TestClass]
public sealed class FtpFailedTransferTimingTests
{
    private const string CancelledReportDataKey = "Curl.Engine.TransferReport";

    private const string Login = "220 Ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string UpToType = Login + "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n";

    private const string UpToRetr = UpToType + "213 10\r\n150 Opening data connection\r\n";

    private const string UpToEmptyRetr = UpToType + "213 0\r\n150 Opening data connection (0 bytes)\r\n";

    [TestMethod]
    [DataRow("220 Ready\r\n331 Password required\r\n530 Login incorrect\r\n", CurlExitCode.LoginDenied)]
    [DataRow("500 No\r\n221 Bye\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow(UpToType + "213 10\r\n550 No such file\r\n221 Bye\r\n", CurlExitCode.RemoteFileNotFound)]
    public async Task ExecuteAsync_FailsBeforeTheDataTransfer_ReportsTheThreeTimesAtTheEnd(string replies, CurlExitCode exitCode)
    {
        var connector = new QueuedConnector(ConnectResult.Connected(ScriptedConnection.FromReplies(replies)), ConnectResult.Connected(new ScriptedConnection()));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextWith(_ => { }));

        Assert.AreEqual(exitCode, result.ExitCode);
        AssertTheThreeTimesAreTheTotal(result.Report!.Timings!);
    }

    [TestMethod]
    [DataRow("220-Welcome\r\n")]
    [DataRow("220 Ready\r\n")]
    [DataRow(UpToType + "213 10\r\n")]
    public async Task ExecuteAsync_CancelledBeforeTheDataTransfer_CarriesTheThreeTimesAtTheEnd(string replies)
    {
        var control = new StallingConnection(Encoding.Latin1.GetBytes(replies));

        TransferReport report = await ReportOfCancelledAsync(control, new ScriptedConnection(), control);

        AssertTheThreeTimesAreTheTotal(report.Timings!);
        Assert.AreEqual(0, report.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledPartWayThroughADownload_KeepsTheTimesItReached()
    {
        var data = new StallingConnection(Encoding.Latin1.GetBytes("012345"));

        TransferReport report = await ReportOfCancelledAsync(new StallingConnection(Encoding.Latin1.GetBytes(UpToRetr)), data, data);

        TransferTimings timings = report.Timings!;
        Assert.IsTrue(timings.RequestReady < timings.FirstByteReceived, "starttransfer after pretransfer");
        Assert.AreEqual(timings.RequestReady, timings.RequestSent);
        Assert.IsTrue(timings.FirstByteReceived < timings.Completed, "the total after starttransfer");
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileAnUploadsStorReplyIsAwaited_CarriesTheThreeTimesAtTheEnd()
    {
        var control = new StallingConnection(Encoding.Latin1.GetBytes(UpToType));

        TransferReport report = await ReportOfCancelledAsync(control, new ScriptedConnection(), control, new MemoryStream(Encoding.Latin1.GetBytes("12345678")));

        Assert.AreEqual(0, report.UploadSize);
        AssertTheThreeTimesAreTheTotal(report.Timings!);
    }

    [TestMethod]
    public async Task ExecuteAsync_PostTransferQuoteRefused_KeepsTheTimesItReached()
    {
        var control = ScriptedConnection.FromReplies(UpToRetr + "226 Transfer complete\r\n500 No\r\n221 Bye\r\n");
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes("0123456789"))));
        TransferContext context = ContextWith(mutable => mutable.QuoteCommands.Add("-NOOP"));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.QuoteError, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsTrue(timings.RequestReady < timings.FirstByteReceived, "starttransfer after pretransfer");
        Assert.IsTrue(timings.FirstByteReceived < timings.Completed, "the total after starttransfer");
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledBeforeAnyDataByte_ReportsNoStartTransfer()
    {
        var data = new StallingConnection([]);

        TransferReport report = await ReportOfCancelledAsync(new StallingConnection(Encoding.Latin1.GetBytes(UpToRetr)), data, data);

        AssertNoStartTransfer(report.Timings!);
    }

    [TestMethod]
    public async Task ExecuteAsync_FirstDataReadFails_ReportsNoStartTransfer()
    {
        var data = new ScriptedConnection { FailReadsWhenExhausted = true };
        var connector = new QueuedConnector(ConnectResult.Connected(ScriptedConnection.FromReplies(UpToRetr)), ConnectResult.Connected(data));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextWith(_ => { }));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        AssertNoStartTransfer(result.Report!.Timings!);
    }

    [TestMethod]
    [DataRow("226 Transfer complete\r\n221 Bye\r\n")]
    [DataRow("426 Aborted\r\n221 Bye\r\n")]
    public async Task ExecuteAsync_DataEndsBeforeAnyByte_ReportsStartTransferAtTheEndOfData(string lastReplies)
    {
        var control = ScriptedConnection.FromReplies(UpToRetr + lastReplies);
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection()));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextWith(_ => { }));

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsTrue(timings.RequestReady < timings.FirstByteReceived, "starttransfer after pretransfer");
        Assert.IsTrue(timings.FirstByteReceived < timings.Completed, "the total after starttransfer");
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileAnEmptyFilesDataIsAwaited_ReportsNoStartTransfer()
    {
        var data = new StallingConnection([]);

        TransferReport report = await ReportOfCancelledAsync(new StallingConnection(Encoding.Latin1.GetBytes(UpToEmptyRetr)), data, data);

        AssertNoStartTransfer(report.Timings!);
    }

    [TestMethod]
    public async Task ExecuteAsync_AnEmptyFilesDataReadFails_ReportsNoStartTransfer()
    {
        var data = new ScriptedConnection { FailReadsWhenExhausted = true };
        var connector = new QueuedConnector(ConnectResult.Connected(ScriptedConnection.FromReplies(UpToEmptyRetr)), ConnectResult.Connected(data));

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextWith(_ => { }));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        AssertNoStartTransfer(result.Report!.Timings!);
    }

    [TestMethod]
    [DataRow("226 Transfer complete\r\n221 Bye\r\n", CurlExitCode.Ok, "")]
    [DataRow("226 Transfer complete\r\n221 Bye\r\n", CurlExitCode.PartialFile, "hello")]
    [DataRow("426 Aborted\r\n221 Bye\r\n", CurlExitCode.PartialFile, "")]
    public async Task ExecuteAsync_AFileAnnouncedEmpty_WritesWhatArrivesAndReportsStartTransferWhenTheDataAnswered(string lastReplies, CurlExitCode exitCode, string sent)
    {
        var control = ScriptedConnection.FromReplies(UpToEmptyRetr + lastReplies);
        var data = new ScriptedConnection(Encoding.Latin1.GetBytes(sent));
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(data));
        var output = new MemoryStream();

        TransferResult result = await new FtpProtocolHandler(connector).ExecuteAsync(ContextWith(_ => { }, output));

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual(sent.Length, output.Length);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsTrue(timings.RequestReady < timings.FirstByteReceived, "starttransfer after pretransfer");
        Assert.IsTrue(timings.FirstByteReceived < timings.Completed, "the total after starttransfer");
    }

    private static void AssertNoStartTransfer(TransferTimings timings)
    {
        Assert.IsNull(timings.FirstByteReceived);
        Assert.IsTrue(timings.RequestReady < timings.Completed, "the total after pretransfer");
    }

    private static void AssertTheThreeTimesAreTheTotal(TransferTimings timings)
    {
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
        Assert.IsTrue(timings.Completed > timings.Started);
    }

    private static async Task<TransferReport> ReportOfCancelledAsync(IConnection control, IConnection data, StallingConnection stalling, Stream? upload = null)
    {
        using var limit = new CancellationTokenSource();
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(data));
        TransferContext context = ContextWith(mutable =>
        {
            mutable.CancellationToken = limit.Token;
            mutable.Upload = upload;
        });
        Task<TransferResult> run = new FtpProtocolHandler(connector).ExecuteAsync(context).AsTask();

        await stalling.Stalled;
        await limit.CancelAsync();

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(() => run);
        return (TransferReport)cancelled.Data[CancelledReportDataKey]!;
    }

    private static TransferContext ContextWith(Action<MutableContext> adjust, Stream? output = null) =>
        MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18321/f.txt"), Output = output ?? new MemoryStream() },
            mutable =>
            {
                mutable.TimeProvider = new TickingTimeProvider();
                adjust(mutable);
            });

    /// <summary>A clock that moves one tick further on every reading, so every recorded moment is distinct.</summary>
    private sealed class TickingTimeProvider : TimeProvider
    {
        private long now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Increment(ref now);
    }
}
