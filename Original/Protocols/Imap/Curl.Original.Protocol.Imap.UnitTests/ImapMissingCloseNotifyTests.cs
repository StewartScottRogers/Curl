using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// A server that drops an <c>imaps</c> connection without <c>close_notify</c> ends the transfer with exit 56 and the TLS
/// library's own text wherever it drops it, as curl 8.24.0 does (measured, BL-7344).
/// </summary>
[TestClass]
public sealed class ImapMissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    [TestMethod]
    [DataRow("", "", DisplayName = "before the greeting")]
    [DataRow("* OK mock\r\n", "", DisplayName = "after the greeting")]
    [DataRow("* OK mock\r\n* CAPABILITY IMAP4rev1\r\nA001 OK\r\nA002 OK\r\n* 1 FETCH (BODY[] {50}\r\nhello", "hello", DisplayName = "inside the literal")]
    public async Task ExecuteAsync_ServerDropsTheTlsConnection_ExitsRecvErrorWithTheTlsText(string replies, string written)
    {
        var output = new MemoryStream();
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)])
        {
            FailReadsWhenExhausted = true,
            ReadFailure = new MissingCloseNotifyException(MissingCloseNotify),
        };

        ImapRun run = await ImapRun.ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("imaps://127.0.0.1/INBOX;MAILINDEX=1"), Output = output }, connection);

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(MissingCloseNotify, run.Result.ErrorMessage);
        Assert.AreEqual(written, Encoding.Latin1.GetString(output.ToArray()));
    }
}
