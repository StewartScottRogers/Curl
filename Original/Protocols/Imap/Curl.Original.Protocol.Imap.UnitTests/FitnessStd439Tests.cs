using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-439: a server that stops answering the IMAP control connection ends the transfer after the server response
/// timeout with exit 28 and <c>server response timeout</c>, and sends no <c>LOGOUT</c>, as curl's pingpong timeout does.
/// </summary>
[TestClass]
public sealed class FitnessStd439Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string replies, string url)
    {
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)]) { HangsWhenExhausted = true };
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null, TimeProvider = new ServerResponseExpiredClock() });
        return (StampedTimings.Without(result), Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_ListNeverAnswered_ExitsOperationTimedOutWithoutLogout()
    {
        (TransferResult result, string sent) = await RunAsync(Opening, "imap://127.0.0.1:18439/");

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.DoesNotContain("LOGOUT", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingNeverSent_ExitsOperationTimedOut()
    {
        (TransferResult result, _) = await RunAsync(string.Empty, "imap://127.0.0.1:18439/");

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }
}
