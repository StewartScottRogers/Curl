using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// An FTP download whose <c>SIZE</c> reply is known makes the download total available to a progress
/// callback before <c>RETR</c> is answered, as libcurl's <c>ftp_state_retr</c> does with
/// <c>Curl_pgrsSetDownloadSize</c> (BL-6430): the Surly recipe holds the reply to <c>RETR</c> and a
/// callback ticking during that hold must see the file's size, not 0.
/// </summary>
[TestClass]
public sealed class Bl6430SizeBeforeRetrieveProgressTests
{
    private const string LoggedInUpToSize =
        "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
        + "229 Entering Extended Passive Mode (|||63829|)\r\n200 Type set\r\n213 1000000\r\n";

    [TestMethod]
    public async Task ExecuteAsync_RetrieveReplyHeld_ReportsTheSizeBeforeAnyDataArrives()
    {
        using CancellationTokenSource cancellation = new();
        RecordingProgress progress = new();
        StallingConnection control = new(Encoding.Latin1.GetBytes(LoggedInUpToSize));
        QueuedConnector connector = new(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection()));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1:47904/f.bin"),
            Output = new MemoryStream(),
            Progress = progress,
            CancellationToken = cancellation.Token,
        };
        Task<TransferResult> run = new FtpProtocolHandler(connector).ExecuteAsync(context).AsTask();
        await control.Stalled;

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => run);
        CollectionAssert.AreEqual(new[] { 1000000L }, progress.SizesKnown);
        Assert.IsEmpty(progress.Downloaded);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListingDownload_ReportsNoSizeBeforeData()
    {
        RecordingProgress progress = new();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:47904/",
            "220 Recorder ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
            + "229 Entering Extended Passive Mode (|||63829|)\r\n200 Type set\r\n150 Opening\r\n226 Transfer complete\r\n221 Bye\r\n",
            "hello\r\n",
            context => new TransferContext { Url = context.Url, Output = context.Output, Progress = progress });

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.IsEmpty(progress.SizesKnown);
    }
}
