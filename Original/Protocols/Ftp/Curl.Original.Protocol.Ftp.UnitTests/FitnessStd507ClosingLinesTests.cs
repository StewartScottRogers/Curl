using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-507: the <c>-v</c> lines curl 8.24.0 ends an FTP transfer with when no data is transferred or the transfer
/// fails, measured with <c>curlimages/curl:8.24.0</c> <c>-sv -u test:test</c> against <c>curlreview/vsftpd:1</c> (a
/// 26-byte <c>az.txt</c> and a <c>sub/</c> folder): <c>-I</c> on a directory, <c>-C 26</c> and <c>-r 26-</c> on a
/// finished file, <c>-Q PWD -I</c>, <c>-r abc</c>, <c>--ftp-pret</c> and <c>-Q "-DELE nosuch"</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd507ClosingLinesTests
{
    private const string LoggedIn = "220 ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string Passive = "229 Entering Extended Passive Mode (|||21106|)\r\n";

    private const string SizedAsComplete = "200 Switching to Binary mode.\r\n213 26\r\n";

    private const string LeftIntact = "Connection #0 to host 127.0.0.1:2121 left intact";

    private const string AlreadyDownloaded = "File already completely downloaded";

    private const string RootRemembered = "Remembering we are in directory \"\"";

    [TestMethod]
    public async Task ExecuteAsync_HeadOfADirectory_EndsWithTheRememberedDirectoryThenLeftIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/sub/",
            LoggedIn + "250 Directory successfully changed.\r\n",
            adjust: context => MutableContext.Build(context, mutable => Arrange(mutable, events, noBody: true)));

        Assert.IsTrue(run.Result.IsSuccess);
        CollectionAssert.AreEqual(new[] { "Remembering we are in directory \"sub/\"", LeftIntact }, events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadOfTheRootWithAQuote_EndsWithTheQuoteThenTheRememberedDirectoryThenLeftIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/",
            LoggedIn + "257 \"/\" is current directory\r\n",
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events, noBody: true);
                mutable.QuoteCommands.Add("PWD");
            }));

        Assert.IsTrue(run.Result.IsSuccess);
        Assert.EndsWith("PWD\r\nPWD\r\n", run.Sent);
        CollectionAssert.AreEqual(new[] { RootRemembered, LeftIntact }, events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumeFromTheEndOfTheFile_EndsWithTheRememberedDirectoryThenLeftIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive + SizedAsComplete,
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.ResumeFrom = 26;
            }));

        Assert.IsTrue(run.Result.IsSuccess);
        CollectionAssert.AreEqual(new[] { AlreadyDownloaded, RootRemembered, LeftIntact }, events.Info.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_OpenRangeFromTheEndOfTheFile_EndsWithTheRememberedDirectoryThenLeftIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive + SizedAsComplete,
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.Range = ByteRange.FromOffset(26);
            }));

        Assert.IsTrue(run.Result.IsSuccess);
        CollectionAssert.AreEqual(new[] { AlreadyDownloaded, RootRemembered, LeftIntact }, events.Info.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_BoundedRangeFromTheEndOfTheFile_RemembersTheDirectoryBeforeAbortingAndLeavesTheConnectionIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive + SizedAsComplete + "225 No transfer to ABOR.\r\n",
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.Range = ByteRange.Bounded(26, 30);
            }));

        Assert.IsTrue(run.Result.IsSuccess);
        Assert.EndsWith("SIZE az.txt\r\nABOR\r\n", run.Sent);
        string[] lines = [.. events.Info];
        int already = Array.IndexOf(lines, AlreadyDownloaded);
        CollectionAssert.AreEqual(new[] { AlreadyDownloaded, RootRemembered }, lines[already..(already + 2)]);
        Assert.AreEqual(LeftIntact, lines[^1]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ARefusedPostTransferQuote_EchoesItThenLeavesTheConnectionIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive + SizedAsComplete + "150 Opening BINARY mode data connection for az.txt (26 bytes).\r\n226 Transfer complete.\r\n550 Delete operation failed.\r\n",
            "abcdefghijklmnopqrstuvwxyz",
            context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.QuoteCommands.Add("-DELE nosuch");
            }));

        Assert.AreEqual(CurlExitCode.QuoteError, run.Result.ExitCode);
        CollectionAssert.AreEqual(new[] { RootRemembered, "QUOT string not accepted: DELE nosuch", LeftIntact }, events.Info.TakeLast(3).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ARefusedQuoteAfterAnAlreadyCompleteDownload_EchoesItThenLeavesTheConnectionIntact()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive + SizedAsComplete + "550 Delete operation failed.\r\n",
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.ResumeFrom = 26;
                mutable.QuoteCommands.Add("-DELE nosuch");
            }));

        Assert.AreEqual(CurlExitCode.QuoteError, run.Result.ExitCode);
        CollectionAssert.AreEqual(new[] { "QUOT string not accepted: DELE nosuch", LeftIntact }, events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    [DataRow("abc")]
    [DataRow("7-3")]
    [DataRow("-0")]
    public async Task ExecuteAsync_RangeTextNamingNoRange_ShutsDownTheConnectionWithoutEchoingTheFailure(string rangeText)
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + Passive,
            "abcdefghijklmnopqrstuvwxyz",
            context => new TransferContext { Url = context.Url, Output = context.Output, RangeText = rangeText, Events = events });

        Assert.AreEqual(CurlExitCode.RangeError, run.Result.ExitCode);
        Assert.AreEqual("shutting down connection #0", events.Info[^1]);
        Assert.DoesNotContain(FtpTransferMessages.RangeNotDelivered, events.Info);
    }

    [TestMethod]
    public async Task ExecuteAsync_PretRefused_EchoesItThenShutsDownTheConnection()
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            "ftp://127.0.0.1:2121/az.txt",
            LoggedIn + "500 Unknown command.\r\n",
            adjust: context => MutableContext.Build(context, mutable =>
            {
                Arrange(mutable, events);
                mutable.FtpSendPret = true;
            }));

        Assert.AreEqual(CurlExitCode.FtpPretFailed, run.Result.ExitCode);
        CollectionAssert.AreEqual(new[] { "PRET command not accepted: 500", "shutting down connection #0" }, events.Info.TakeLast(2).ToArray());
    }

    private static void Arrange(MutableContext mutable, RecordingTransferEvents events, bool noBody = false)
    {
        mutable.Events = events;
        mutable.NoBody = noBody;
    }
}
