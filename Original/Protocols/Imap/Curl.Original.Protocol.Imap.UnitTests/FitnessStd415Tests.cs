using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-415: once the connect phase is over, a response line holding a NUL byte is exit 8 and curl 8.23.0 still sends
/// <c>LOGOUT</c>; a NUL byte in the greeting sends nothing.
/// </summary>
[TestClass]
public sealed class FitnessStd415Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string url, string replies, string? customCommand = null)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies));
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse(url),
                Output = Stream.Null,
                Mail = customCommand is null ? null : new MailRequestOptions { CustomCommand = customCommand },
            });
        return (StampedTimings.Without(result), Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomCommandAnswerHoldsANulByte_FailsWithExit8AfterLogout()
    {
        (TransferResult result, string sent) = await RunAsync("imap://127.0.0.1:18415/", Opening + "* FOO a\0b\r\n", "FOO");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("NUL byte in server response line", result.ErrorMessage);
        Assert.EndsWith("A003 LOGOUT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_SelectAnswerHoldsANulByte_FailsWithExit8AfterLogout()
    {
        (TransferResult result, string sent) = await RunAsync("imap://127.0.0.1:18415/INBOX/;UID=1", Opening + "* 1 EXI\0STS\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.EndsWith("LOGOUT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingHoldsANulByte_SendsNoLogout()
    {
        (TransferResult result, string sent) = await RunAsync("imap://127.0.0.1:18415/", "* OK hel\0lo\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(string.Empty, sent);
    }
}
