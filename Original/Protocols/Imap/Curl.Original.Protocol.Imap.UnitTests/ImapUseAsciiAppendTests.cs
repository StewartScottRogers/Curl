using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins what <c>-B</c> does to an IMAP upload. Measured with curl 8.24.0 on Linux (BL-7709):
/// a non-empty upload under <c>-B</c> logs in, sends no <c>APPEND</c> and exits 25 with
/// <c>Cannot APPEND with unknown input file size</c>, with or without a mailbox in the URL; an
/// empty one is appended; with <c>--crlf</c> as well the message is the <c>--crlf</c> one. On
/// Windows <c>-B</c> changes nothing.
/// </summary>
[TestClass]
public sealed class ImapUseAsciiAppendTests
{
    private const string Replies = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n"
        + "* BYE Logging out\r\nA002 OK LOGOUT completed\r\n";

    private const string UnknownSize = "Cannot APPEND with unknown input file size";

    [TestMethod]
    [DataRow("INBOX", false, UnknownSize, DisplayName = "-B -T up.txt to a mailbox")]
    [DataRow("", false, UnknownSize, DisplayName = "-B -T up.txt without a mailbox")]
    [DataRow("INBOX", true, "Cannot APPEND with CRLF conversion making size unknown", DisplayName = "--crlf -B")]
    public async Task ExecuteAsync_UploadWithUseAsciiOffWindows_FailsWithExit25BeforeAppend(string mailbox, bool crlf, string message)
    {
        (TransferResult result, string sent) = await UploadAsync(mailbox, "a\n"u8.ToArray(), crlf, convertsAsciiUploads: true, Replies);

        Assert.AreEqual(CurlExitCode.UploadFailed, result.ExitCode);
        Assert.AreEqual(message, result.ErrorMessage);
        Assert.AreEqual("A001 CAPABILITY\r\nA002 LOGOUT\r\n", sent);
    }

    [TestMethod]
    [DataRow("", true, DisplayName = "An empty upload off Windows")]
    [DataRow("a\n", false, DisplayName = "An upload on Windows")]
    public async Task ExecuteAsync_UploadWithUseAsciiThatNeedsNoConversion_SendsAppend(string message, bool convertsAsciiUploads)
    {
        const string Accepting = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n+ go\r\nA002 OK appended\r\n"
            + "* BYE Logging out\r\nA003 OK LOGOUT completed\r\n";

        (TransferResult result, string sent) = await UploadAsync("INBOX", Encoding.ASCII.GetBytes(message), false, convertsAsciiUploads, Accepting);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.Contains($"A002 APPEND INBOX {{{message.Length}}}\r\n{message}\r\n", sent);
    }

    private static async Task<(TransferResult Result, string Sent)> UploadAsync(string mailbox, byte[] message, bool crlf, bool convertsAsciiUploads, string replies)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies));
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider([]))
        {
            ConvertsAsciiUploads = convertsAsciiUploads,
        };

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18143/" + mailbox),
            Output = new MemoryStream(),
            Upload = new MemoryStream(message),
            UseAscii = true,
            ConvertLineEndings = crlf,
        });

        return (result, Encoding.Latin1.GetString(connection.Sent));
    }
}
