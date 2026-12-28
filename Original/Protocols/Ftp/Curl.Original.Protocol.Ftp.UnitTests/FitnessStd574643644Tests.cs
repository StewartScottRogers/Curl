using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>STD-574, STD-643 and STD-644 (BL-7494), each measured with curl 8.24.0 against a scripted server.</summary>
[TestClass]
public sealed class FitnessStd574643644Tests
{
    private const string Url = "ftp://127.0.0.1:52137/f";

    private const string LoggedIn = "220 ready\r\n331 pass\r\n230 in\r\n257 \"/\"\r\n";

    [TestMethod]
    [DataRow("220 ready\r\n", DisplayName = "junk at USER")]
    [DataRow("220 ready\r\n331 pass\r\n", DisplayName = "junk at PASS")]
    [DataRow("220 ready\r\n331 pass\r\n230 in\r\n", DisplayName = "junk at PWD")]
    [DataRow(LoggedIn + "229 go (|||1|)\r\n", DisplayName = "junk at TYPE")]
    public async Task ExecuteAsync_CommandWithoutAWholeReply_LeavesResponseCodeZero(string replies)
    {
        FtpRun run = await FtpRun.ExecuteAsync(Url, replies + "junk\r\n");

        Assert.AreEqual(0, run.Report!.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_Os400AnswersSiteNamefmtWith200_SendsNoSecondPwd()
    {
        FtpRun run = await FtpRun.ExecuteAsync(Url, "220 ready\r\n331 pass\r\n230 in\r\n257 \"QSYS\"\r\n215 OS/400 is the remote\r\n200 ok\r\n");

        StringAssert.Contains(run.Sent, "SITE NAMEFMT 1\r\nEPSV\r\n");
    }

    // curl looks for the six numbers from every character, so 999 gives 99 and port 257.
    [TestMethod]
    [DataRow("999,0,0,1,1,1", 257)]
    [DataRow("256,0,0,1,4,1", 1025)]
    [DataRow("1234,0,0,1,0,21", 21)]
    public async Task ExecuteAsync_PasvNumberOver255_DialsThePortTheLaterDigitsGive(string numbers, int port)
    {
        FtpRun run = await FtpRun.ExecuteAsync(Url, LoggedIn + "500 no\r\n" + $"227 Entering ({numbers})\r\n");

        Assert.AreEqual(port, run.Connector.Targets[1].Port);
    }

    [TestMethod]
    [DataRow("220 ready\r\n421 bye\r\n", "", "We got a 421 - timeout", "closing connection #0", DisplayName = "421 to USER")]
    [DataRow("220 ready\r\n331 pass\r\n332 account\r\n", "", "ACCT requested but none available", "closing connection #0", DisplayName = "332 without an account")]
    [DataRow("220 ready\r\n331 pass\r\n332 account\r\n200 ok\r\n", "z", "ACCT rejected by server: 200", "closing connection #0", DisplayName = "ACCT refused")]
    [DataRow(LoggedIn + "229 go (|||1|)\r\n200 ok\r\n421 bye\r\n", "", "We got a 421 - timeout", "shutting down connection #0", DisplayName = "421 to SIZE")]
    public async Task ExecuteAsync_RefusedLoginOr421_EndsWithCurlsTwoLines(string replies, string account, string failure, string end)
    {
        var events = new RecordingTransferEvents();

        await FtpRun.ExecuteAsync(Url, replies, adjust: context => new TransferContext
        {
            Url = context.Url,
            Output = context.Output,
            Events = events,
            FtpAccount = account.Length == 0 ? null : account,
        });

        CollectionAssert.AreEqual(new[] { failure, end }, events.Info.TakeLast(2).ToArray(), string.Join('|', events.Info));
    }

    [TestMethod]
    [DataRow("213 100\r\n", DisplayName = "short")]
    [DataRow("213 2\r\n", DisplayName = "long")]
    public async Task ExecuteAsync_DownloadOfAnotherSizeThanAnnounced_NamesNoRememberedDirectory(string size)
    {
        var events = new RecordingTransferEvents();

        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            LoggedIn + "229 go (|||1|)\r\n200 ok\r\n" + size + "150 opening\r\n226 done\r\n",
            "abcde",
            context => new TransferContext { Url = context.Url, Output = context.Output, Events = events });

        Assert.AreEqual(CurlExitCode.PartialFile, run.Result.ExitCode);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("Remembering", StringComparison.Ordinal)), string.Join('|', events.Info));
    }
}
