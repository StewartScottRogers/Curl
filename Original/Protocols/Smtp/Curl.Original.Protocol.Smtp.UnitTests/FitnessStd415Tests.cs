using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-415: once the connect phase is over, a reply line holding a NUL byte is exit 8 and curl 8.23.0 still sends
/// <c>QUIT</c>; a NUL byte in the greeting or <c>EHLO</c> reply sends nothing.
/// </summary>
[TestClass]
public sealed class FitnessStd415Tests
{
    private const string Opening = "220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string replies, bool upload, string? customCommand = null)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection, null)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("smtp://127.0.0.1:18415/h"),
                Output = Stream.Null,
                Upload = upload ? new MemoryStream("x\r\n"u8.ToArray()) : null,
                Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"], CustomCommand = customCommand },
            });
        return (StampedTimings.Without(result), Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_MailFromReplyHoldsANulByte_FailsWithExit8AfterQuit()
    {
        (TransferResult result, string sent) = await RunAsync(Opening + "250 o\0k\r\n", upload: true);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("NUL byte in server response line", result.ErrorMessage);
        Assert.EndsWith("MAIL FROM:<a@b>\r\nQUIT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EndOfDataReplyHoldsANulByte_FailsWithExit8AfterQuit()
    {
        (TransferResult result, string sent) = await RunAsync(Opening + "250 OK\r\n250 OK\r\n354 go\r\n250 o\0k\r\n", upload: true);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.EndsWith("\r\n.\r\nQUIT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomCommandReplyHoldsANulByte_FailsWithExit8AfterQuit()
    {
        (TransferResult result, string sent) = await RunAsync(Opening + "250 a\0b\r\n", upload: false, customCommand: "FOO");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.EndsWith("FOO c@d\r\nQUIT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingHoldsANulByte_SendsNoQuit()
    {
        (TransferResult result, string sent) = await RunAsync("220 mo\0ck\r\n", upload: true);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, sent);
    }
}
