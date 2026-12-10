using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-388 (BL-6580, ADR-1588): <c>-T</c> together with <c>-X</c> (<c>-X FOO</c>, <c>-X APPEND</c>).
/// curl 8.18 to 8.23.0 send <c>APPEND</c>, ignore the server's <c>+</c> because a custom request is
/// set, and time out (exit 28, nothing uploaded). Curl deliberately answers the <c>+</c> and stores
/// the message, as it does without <c>-X</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd388Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private const string Message = "Subject: hi\r\n\r\nbody\r\n";

    [TestMethod]
    [DataRow("FOO")]
    [DataRow("APPEND")]
    public async Task ExecuteAsync_UploadWithCustomRequest_SendsTheMessageAndSucceeds(string customCommand)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/xbox"),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.Latin1.GetBytes(Message)),
            Mail = new MailRequestOptions { UploadFlags = ["seen"], CustomCommand = customCommand },
            Progress = new RecordingTransferProgress(),
        };
        string replies = Opening + "+ Ready\r\nA002 OK APPEND completed\r\n* BYE bye\r\nA003 OK LOGOUT completed\r\n";

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(replies)));

        string expected = "A001 CAPABILITY\r\nA002 APPEND xbox (" + (char)92 + "Seen) {" + Message.Length + "}\r\n" + Message + "\r\nA003 LOGOUT\r\n";
        Assert.AreEqual(expected, run.Sent);
        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual(Message.Length, run.Result.Report?.UploadSize ?? 0);
    }
}
