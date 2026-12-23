using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-583, STD-585 and STD-586 (BL-7057), measured with curl 8.24.0 and <c>Record-CurlExchange.ps1 -Imap</c>: the URL's login
/// options are percent-decoded, an empty path parameter is ignored, and <c>--crlf</c> uploads an empty file.
/// </summary>
[TestClass]
public sealed class FitnessStd583To586Tests
{
    private const string Greeting = "* OK ready\r\n";

    [TestMethod]
    [DataRow("AUTH=%2A")]
    [DataRow("AUTH=%50LAIN")]
    public async Task ExecuteAsync_PercentEncodedUrlLoginOptions_AreDecoded(string options)
    {
        var context = new TransferContext { Url = CurlUrl.Parse("imap://u;" + options + ":p@127.0.0.1:18143/"), Output = Stream.Null };

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(Greeting)));

        Assert.AreNotEqual(CurlExitCode.UrlMalformat, run.Result.ExitCode);
        StringAssert.StartsWith(run.Sent, "A001 CAPABILITY\r\n");
    }

    [TestMethod]
    [DataRow("/INBOX/;UID=")]
    [DataRow("/INBOX/;MAILINDEX=")]
    [DataRow("/INBOX/;SECTION=")]
    [DataRow("/INBOX/;PARTIAL=")]
    [DataRow("/INBOX/;UIDVALIDITY=")]
    [DataRow("/INBOX/;BOGUS=")]
    [DataRow("/INBOX/;UID=;MAILINDEX=")]
    public void Parse_EmptyParameterValue_IsIgnored(string path)
    {
        ImapUrlPath? read = ImapUrlPath.Parse(path);

        Assert.AreEqual(new ImapUrlPath("INBOX", null, null, null, null, null), read);
    }

    [TestMethod]
    public void Parse_EmptyValueBeforeAnotherParameter_KeepsOnlyThatParameter()
    {
        ImapUrlPath? read = ImapUrlPath.Parse("/INBOX/;UID=;UID=1");

        Assert.AreEqual(new ImapUrlPath("INBOX", null, "1", null, null, null), read);
    }

    [TestMethod]
    public async Task ExecuteAsync_CrlfUploadOfAnEmptyFile_AppendsNothing()
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/INBOX"),
            Output = new MemoryStream(),
            Upload = new MemoryStream(),
            Mail = new MailRequestOptions { UploadFlags = ["seen"] },
            ConvertLineEndings = true,
        };
        const string replies = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n+ go\r\nA002 OK APPEND completed\r\n"
            + "* BYE Logging out\r\nA003 OK LOGOUT completed\r\n";

        ImapRun run = await ImapRun.ExecuteAsync(context, new ScriptedConnection(Encoding.Latin1.GetBytes(replies)));

        Assert.AreEqual("A001 CAPABILITY\r\nA002 APPEND INBOX (\\Seen) {0}\r\n\r\nA003 LOGOUT\r\n", run.Sent);
        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
    }
}
