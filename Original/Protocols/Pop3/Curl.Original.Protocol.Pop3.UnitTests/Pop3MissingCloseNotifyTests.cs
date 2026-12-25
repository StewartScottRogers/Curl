using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// A server that drops a <c>pop3s</c> connection without <c>close_notify</c> ends the transfer with exit 56 and the TLS
/// library's own text wherever it drops it, as curl 8.24.0 does (measured, BL-7344).
/// </summary>
[TestClass]
public sealed class Pop3MissingCloseNotifyTests
{
    private const string MissingCloseNotify = "Unexpected TLS EOF (missing close_notify)";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow("", DisplayName = "before the greeting")]
    [DataRow("+OK mock\r\n", DisplayName = "after the greeting")]
    [DataRow("+OK mock\r\n-ERR no CAPA\r\n+OK message follows\r\nhello\r\n", DisplayName = "inside the message")]
    public async Task ExecuteAsync_ServerDropsTheTlsConnection_ExitsRecvErrorWithTheTlsText(string replies)
    {
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)])
        {
            FailReadsWhenExhausted = true,
            ReadFailure = new MissingCloseNotifyException(MissingCloseNotify),
        };

        Pop3Run run = await Pop3Run.ExecuteAsync(TestDiagnostics.For(TestContext), "pop3s://127.0.0.1/1", connection);

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(MissingCloseNotify, run.Result.ErrorMessage);
    }
}
