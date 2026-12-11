using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-416: curl 8.23.0 ignores a <c>+</c> continuation while a custom <c>-X</c> request is set, so the request
/// completes and <c>LOGOUT</c> is sent; without a custom request a continuation is still exit 8.
/// </summary>
[TestClass]
public sealed class FitnessStd416Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(string replies, string? customCommand)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies));
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(
            new TransferContext
            {
                Url = CurlUrl.Parse("imap://127.0.0.1:18416/"),
                Output = Stream.Null,
                Mail = customCommand is null ? null : new MailRequestOptions { CustomCommand = customCommand },
            });
        return (StampedTimings.Without(result), Encoding.Latin1.GetString(connection.Sent));
    }

    [TestMethod]
    public async Task ExecuteAsync_CustomCommandAnsweredWithAContinuation_IgnoresItAndSendsLogout()
    {
        (TransferResult result, string sent) = await RunAsync(Opening + "+ more please\r\nA002 OK done\r\n", "FOO");

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.EndsWith("A003 LOGOUT\r\n", sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ListAnsweredWithAContinuation_StillFailsWithExit8()
    {
        (TransferResult result, _) = await RunAsync(Opening + "+ more please\r\n", null);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
    }
}
