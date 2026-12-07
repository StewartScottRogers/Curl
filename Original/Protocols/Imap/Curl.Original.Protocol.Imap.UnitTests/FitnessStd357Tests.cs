using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-357 (BL-6512): a listing whose second or later written line announces a literal. curl 8.23.0
/// (measured 2026-12-07 with the Schannel build, the listing answered in one write, in two writes and
/// with the literal's bytes in a later write) copies the literal, counts the earlier line's bytes
/// against the literal's size, ends with exit 18 <c>transfer closed with -N bytes remaining to read</c>
/// and sends no <c>LOGOUT</c>; with the literal on the first listed line it exits 0 after <c>LOGOUT</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd357Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private const string InboxLine = "* LIST (\\HasNoChildren) \"/\" INBOX\r\n";

    private const string LiteralLine = "* LIST () \"/\" {7}\r\nwe\"ird\r\n";

    private const string FirstLiteralWritten = "* LIST () \"/\" {7}\r\nwe\"ird\r";

    private const string LastLine = "* LIST () \"/\" \"a b\"\r\n";

    [TestMethod]
    public async Task ExecuteAsync_LiteralOnTheSecondListedLine_FailsWithExit18AndNoLogout()
    {
        (TransferResult result, string sent, string output) = await ListAsync(InboxLine + LiteralLine + LastLine + "A002 OK done\r\n");

        Assert.AreEqual(InboxLine + FirstLiteralWritten, output);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 LIST \"\" *\r\n", sent);
        Assert.AreEqual(
            TransferResult.Failure(CurlExitCode.PartialFile, "transfer closed with -35 bytes remaining to read", 61),
            result);
    }

    [TestMethod]
    public async Task ExecuteAsync_LiteralOnTheFirstListedLine_SucceedsAfterLogout()
    {
        (TransferResult result, string sent, string output) = await ListAsync(LiteralLine + InboxLine + "A002 OK done\r\n");

        Assert.AreEqual(FirstLiteralWritten, output);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 LIST \"\" *\r\nA003 LOGOUT\r\n", sent);
        Assert.AreEqual(TransferResult.Success(output.Length), result);
    }

    private static async Task<(TransferResult Result, string Sent, string Output)> ListAsync(string listReply)
    {
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/"),
            Output = output,
            Progress = new RecordingTransferProgress(),
        };

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + listReply)));

        return (run.Result, run.Sent, Encoding.Latin1.GetString(output.ToArray()));
    }
}
