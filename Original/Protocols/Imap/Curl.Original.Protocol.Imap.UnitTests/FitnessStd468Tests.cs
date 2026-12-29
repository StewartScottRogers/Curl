using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-468 (BL-6714): <c>-m</c> passing while the IMAP <c>APPEND</c>'s completion is awaited is curl's
/// <c>Timeout was reached</c> (curl 8.24.0, STD-515), exit 28, not the transfer's own <c>Operation timed out</c>, and
/// sends <c>LOGOUT</c> (STD-587).
/// </summary>
[TestClass]
public sealed class FitnessStd468Tests
{
    [TestMethod]
    public async Task ExecuteAsync_TimeLimitPassesWhileTheAppendCompletionIsAwaited_ExitsServerResponseTimeout()
    {
        const string Replies = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n+ Ready for literal data\r\n";
        var connection = new ScriptedConnection([Encoding.Latin1.GetBytes(Replies)]) { HangsWhenExhausted = true };
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        using var limit = new CancellationTokenSource();
        connection.WhenItHangs = limit.Cancel;

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18468/INBOX"),
            Output = Stream.Null,
            Upload = new MemoryStream("x\r\n"u8.ToArray()),
            CancellationToken = limit.Token,
        });

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        Assert.Contains("LOGOUT", Encoding.Latin1.GetString(connection.Sent));
    }
}
