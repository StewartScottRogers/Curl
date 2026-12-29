using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-543 (BL-7016), measured against curl 8.24.0: a whole file is read to the end of its data and fails with 18 when
/// that is another size than announced, while a resumed or ranged download stops at the size it asked for.
/// </summary>
[TestClass]
public sealed class FitnessStd543Tests
{
    private const string Url = "ftp://127.0.0.1:47162/f";

    private const string Data = "abcdefghijklmnopqrstuvwxyz";

    private const string UpToType =
        "220 Ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
        + "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n";

    private const string Completed = "226 Done\r\n221 Bye\r\n";

    [TestMethod]
    [DataRow("213 21", -5L, DisplayName = "the file grew")]
    [DataRow("213 -4", -22L, DisplayName = "a negative size")]
    [DataRow("213 26 5", -21L, DisplayName = "two numbers")]
    [DataRow("213 40", 14L, DisplayName = "the file shrank")]
    public async Task ExecuteAsync_WholeFileOfAnotherSize_WritesItAllAndFailsWith18(string sizeReply, long remaining)
    {
        FtpRun run = await FtpRun.ExecuteAsync(Url, UpToType + sizeReply + "\r\n150 Opening\r\n" + Completed, Data);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.PartialFile, $"transfer closed with {remaining} bytes remaining to read", Data.Length), run.Result);
        Assert.AreEqual(Data, run.OutputText);
        Assert.DoesNotContain("QUIT", run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_SizeFromTheOpeningReply_WritesItAllAndFailsWith18()
    {
        FtpRun run = await FtpRun.ExecuteAsync(Url, UpToType + "500 no\r\n150 Opening (0 bytes)\r\n" + Completed, Data);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.PartialFile, "transfer closed with -26 bytes remaining to read", Data.Length), run.Result);
        Assert.AreEqual(Data, run.OutputText);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumedDownload_StopsAtTheSizeItAskedFor()
    {
        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            UpToType + "213 10\r\n350 Restarting\r\n150 Opening\r\n" + Completed,
            Data,
            context => new TransferContext { Url = context.Url, Output = context.Output, ResumeFrom = 3 });

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual(Data[..7], run.OutputText);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumedDownloadAnnouncedEmpty_TakesNoData()
    {
        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            UpToType.Replace("200 Type set\r\n", "200 Type set\r\n500 no\r\n", StringComparison.Ordinal) + "350 Restarting\r\n150 Opening (0 bytes)\r\n" + Completed,
            Data,
            context => new TransferContext { Url = context.Url, Output = context.Output, ResumeFrom = 3 });

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual(string.Empty, run.OutputText);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResumedDownloadAnnouncedEmptyWhoseDataReadFails_FailsWith56()
    {
        string replies = UpToType.Replace("200 Type set\r\n", "200 Type set\r\n500 no\r\n", StringComparison.Ordinal) + "350 Restarting\r\n150 Opening (0 bytes)\r\n" + Completed;

        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            ScriptedConnection.FromReplies(replies),
            new ScriptedConnection { FailReadsWhenExhausted = true },
            context => new TransferContext { Url = context.Url, Output = context.Output, ResumeFrom = 3 });

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
    }
}
