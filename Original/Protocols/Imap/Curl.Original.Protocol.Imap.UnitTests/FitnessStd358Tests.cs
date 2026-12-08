using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-358 (BL-6513): a <c>UID FETCH</c> body cut by <c>--max-filesize</c>. curl 8.23.0 (measured
/// 2026-12-07 against a loopback stand-in) writes the allowed bytes, exits 63 and sends <c>LOGOUT</c>
/// before closing, as it does for a listing, even when the whole response arrived in one write.
/// </summary>
[TestClass]
public sealed class FitnessStd358Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private const string SelectReply = "* 1 EXISTS\r\nA002 OK [READ-WRITE] SELECT completed\r\n";

    private const string FetchReply = "* 1 FETCH (UID 1 BODY[] {12}\r\nSubject: one)\r\nA003 OK done\r\n";

    private const string LogoutReply = "* BYE\r\nA004 OK LOGOUT completed\r\n";

    [TestMethod]
    public async Task ExecuteAsync_UidFetchPastMaxFileSize_SendsLogoutAndKeepsExit63()
    {
        (TransferResult result, string sent, string output) = await FetchAsync(Opening + SelectReply + FetchReply + LogoutReply);

        Assert.AreEqual("Subje", output);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 SELECT INBOX\r\nA003 UID FETCH 1 BODY[]\r\nA004 LOGOUT\r\n", sent);
        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
    }

    private static async Task<(TransferResult Result, string Sent, string Output)> FetchAsync(string serverBytes)
    {
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/INBOX/;UID=1"),
            Output = output,
            MaxFileSize = 5,
            Progress = new RecordingTransferProgress(),
        };

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(serverBytes)));

        return (run.Result, run.Sent, Encoding.Latin1.GetString(output.ToArray()));
    }
}
