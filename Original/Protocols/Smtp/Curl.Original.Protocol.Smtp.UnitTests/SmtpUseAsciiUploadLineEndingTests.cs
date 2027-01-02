using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins what <c>-B</c> does to an SMTP upload. Measured with curl 8.24.0 on Linux (BL-7709):
/// <c>-B --mail-from a@b --mail-rcpt c@d -T up.txt</c> sends each bare line feed as CRLF. On
/// Windows curl sends the file as it is.
/// </summary>
[TestClass]
public sealed class SmtpUseAsciiUploadLineEndingTests
{
    private const string Replies = "220 h\r\n250 h\r\n250 OK\r\n250 OK\r\n354 go\r\n250 OK\r\n221 Bye\r\n";

    [TestMethod]
    [DataRow(true, "one\r\ntwo\r\nthree\r\n.\r\n", DisplayName = "-B off Windows converts")]
    [DataRow(false, "one\ntwo\r\nthree\n\r\n.\r\n", DisplayName = "-B on Windows does not")]
    public async Task ExecuteAsync_UploadWithUseAscii_ConvertsLineEndingsWhereCurlDoes(bool convertsAsciiUploads, string sentMessage)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(Replies));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider([]))
        {
            ConvertsAsciiUploads = convertsAsciiUploads,
        };

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/dom"),
            Output = Stream.Null,
            Upload = new MemoryStream("one\ntwo\r\nthree\n"u8.ToArray()),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
            UseAscii = true,
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.Contains("DATA\r\n" + sentMessage + "QUIT\r\n", Encoding.Latin1.GetString(connection.Sent));
    }
}
