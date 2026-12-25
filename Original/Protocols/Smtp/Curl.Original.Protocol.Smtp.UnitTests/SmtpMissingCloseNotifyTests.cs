using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// A server that drops an <c>smtps</c> connection without <c>close_notify</c> ends the transfer with exit 56 and the TLS
/// library's own text wherever it drops it, as curl 8.24.0 does (measured, BL-7344).
/// </summary>
[TestClass]
public sealed class SmtpMissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    [TestMethod]
    [DataRow("", DisplayName = "before the greeting")]
    [DataRow("220 mock\r\n", DisplayName = "after the greeting")]
    [DataRow("220 mock\r\n250 mock\r\n250 OK\r\n250 OK\r\n354 go\r\n", DisplayName = "after DATA is accepted")]
    public async Task ExecuteAsync_ServerDropsTheTlsConnection_ExitsRecvErrorWithTheTlsText(string replies)
    {
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)])
        {
            FailReadsWhenExhausted = true,
            ReadFailure = new MissingCloseNotifyException(MissingCloseNotify),
        };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtps://127.0.0.1/h"),
            Output = Stream.Null,
            Upload = new MemoryStream("x\r\n"u8.ToArray()),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
        };

        SmtpRun run = await SmtpRun.ExecuteAsync(context, connection);

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(MissingCloseNotify, run.Result.ErrorMessage);
    }
}
