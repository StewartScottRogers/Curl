using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// BL-6803 (curl 8.24.0, upstream <c>imap: fail on multiple literals in custom FETCH response [121]</c>):
/// a FETCH answered with a second literal exits 8 with <c>Multiple literals in FETCH response, only the
/// first can be downloaded</c>, whether the second literal's line was already read with the first or
/// arrives later; the first literal is already written.
/// </summary>
[TestClass]
public sealed class MultipleLiteralsFetchTests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private const string SelectReply = "* 1 EXISTS\r\nA002 OK [READ-WRITE] SELECT completed\r\n";

    private const string LogoutReply = "* BYE\r\nA004 OK LOGOUT completed\r\n";

    private const string CustomCommand = "FETCH 1 (BODY[1] BODY[2])";

    private const string Message = "Multiple literals in FETCH response, only the first can be downloaded";

    private const string SentUntilLogout = "A001 CAPABILITY\r\nA002 SELECT INBOX\r\nA003 FETCH 1 (BODY[1] BODY[2])\r\nA004 LOGOUT\r\n";

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchSecondLiteralInTheSameRead_FailsWithExit8AfterTheFirstLiteral()
    {
        (TransferResult result, string sent, string output) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\nabc BODY[2] {3}\r\ndef)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("* 1 FETCH (BODY[1] {3}\r\nabc", output);
        Assert.AreEqual(SentUntilLogout, sent);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchLiteralWholeThenSecondLiteralInALaterRead_Succeeds()
    {
        // curl sets up no download when the literal came whole with its line, so it never looks at the later read.
        (TransferResult result, string sent, string output) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\nabc",
            " BODY[2] {3}\r\n",
            "def)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("* 1 FETCH (BODY[1] {3}\r\nabc", output);
        Assert.AreEqual(SentUntilLogout, sent);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchLiteralSplitThenSecondLiteralLine_FailsWithExit8AfterTheFirstLiteral()
    {
        (TransferResult result, string sent, string output) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\na",
            "bc BODY[2] {3}\r\n",
            "def)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("* 1 FETCH (BODY[1] {3}\r\nabc", output);
        Assert.AreEqual(SentUntilLogout, sent);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchWithOneLiteral_Succeeds()
    {
        (TransferResult result, string sent, string output) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\nabc)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("* 1 FETCH (BODY[1] {3}\r\nabc", output);
        Assert.AreEqual(SentUntilLogout, sent);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchBraceInsideQuotesAfterTheLiteral_IsNotASecondLiteral()
    {
        (TransferResult result, _, _) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\na",
            "bc ENVELOPE \"a{b\")\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchCompletionNotOk_FailsWithExit8AndTheGenericText()
    {
        (TransferResult result, string sent, _) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\na",
            "bc)\r\nA003 NO failed\r\n" + LogoutReply);

        Assert.AreEqual(SentUntilLogout, sent);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Weird server reply", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchContinuationAfterTheLiteral_IsSkipped()
    {
        (TransferResult result, _, _) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\na",
            "bc)\r\n+ go on\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomFetchEndsBeforeItsCompletion_FailsWithReceiveError()
    {
        (TransferResult result, _, _) = await CustomFetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\na",
            "bc)\r\n");

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_FetchSecondLiteralInTheSameRead_FailsWithExit8()
    {
        (TransferResult result, string sent, string output) = await FetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[1] {3}\r\nabc BODY[2] {3}\r\ndef)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("abc", output);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 SELECT INBOX\r\nA003 FETCH 1 BODY[]\r\nA004 LOGOUT\r\n", sent);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_FetchSecondLiteralInALaterRead_FailsWithExit8()
    {
        (TransferResult result, _, string output) = await FetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[] {3}\r\nabc",
            " BODY[2] {3}\r\n",
            "def)\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("abc", output);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Message, result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_FetchUntaggedLinesAfterTheLiteral_AreSkipped()
    {
        (TransferResult result, _, string output) = await FetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[] {3}\r\nabc)\r\n* 2 FETCH (FLAGS ({x}))\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual("abc", output);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_FetchContinuationAfterTheLiteral_FailsWithExit8()
    {
        (TransferResult result, _, _) = await FetchAsync(
            Opening + SelectReply + "* 1 FETCH (BODY[] {3}\r\nabc)\r\n+ go on\r\nA003 OK done\r\n" + LogoutReply);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Unexpected continuation response", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListSecondLiteralInTheSameRead_FailsWithExit8()
    {
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/"),
            Output = output,
            Progress = new RecordingTransferProgress(),
        };

        ImapRun run = await ImapRun.ExecuteAsync(
            context,
            new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + "* LIST () \"/\" {3}\r\nabc {3}\r\ndef\r\nA002 OK done\r\n" + "* BYE\r\nA003 OK LOGOUT completed\r\n")));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, run.Result.ExitCode);
        Assert.AreEqual(Message, run.Result.ErrorMessage);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 LIST \"\" *\r\nA003 LOGOUT\r\n", run.Sent);
    }

    private static Task<(TransferResult Result, string Sent, string Output)> CustomFetchAsync(params string[] serverReads) =>
        RunAsync("imap://127.0.0.1:18143/INBOX/;MAILINDEX=1", CustomCommand, serverReads);

    private static Task<(TransferResult Result, string Sent, string Output)> FetchAsync(params string[] serverReads) =>
        RunAsync("imap://127.0.0.1:18143/INBOX/;MAILINDEX=1", null, serverReads);

    private static async Task<(TransferResult Result, string Sent, string Output)> RunAsync(string url, string? customCommand, string[] serverReads)
    {
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Mail = customCommand is null ? null : new MailRequestOptions { CustomCommand = customCommand },
            Progress = new RecordingTransferProgress(),
        };

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection([.. serverReads.Select(Encoding.Latin1.GetBytes)]));

        return (run.Result, run.Sent, Encoding.Latin1.GetString(output.ToArray()));
    }
}
