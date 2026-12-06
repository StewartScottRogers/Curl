using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins <c>%{response_code}</c> when the server closes after the end-of-data mark without
/// answering the message (BL-6232, fitness finding STD-272). Measured with curl 8.23.0 against a
/// loopback server that answers <c>DATA</c> with <c>354</c>, reads up to the lone dot and closes:
/// <c>curl -sS --mail-from a@b --mail-rcpt c@d -T mail.txt smtp://127.0.0.1:port/c -w "[%{response_code} %{exitcode}]"</c>
/// prints <c>[354 56]</c>, stderr <c>curl: (56) response reading failed (errno: 0)</c> on Windows (errno 115 on Linux, BL-6456); curl keeps the
/// <c>354</c> of <c>DATA</c> as the response code.
/// </summary>
[TestClass]
public sealed class SmtpResponseCodeAfterDataEndTests
{
    private const string Replies =
        "220 localhost ESMTP\r\n250-localhost\r\n250 8BITMIME\r\n250 OK\r\n250 OK\r\n354 go\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterEndOfData_ReportsTheDataReplyCodeWithExit56()
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/c"),
            Output = Stream.Null,
            Upload = new MemoryStream(Encoding.Latin1.GetBytes("hello\r\n")),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
            Progress = new RecordingProgress(),
        };

        SmtpRun run = await SmtpRun.ExecuteAsync(Diagnostics, context, new ScriptedConnection(Encoding.Latin1.GetBytes(Replies)));

        Diagnostics.AssertValues("exit code", CurlExitCode.RecvError, run.Result.ExitCode);
        Diagnostics.AssertValues("error message", SmtpSessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
        Diagnostics.AssertValues("response code", 354, run.Result.Report?.ResponseCode);
        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(SmtpSessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
        Assert.AreEqual(354, run.Result.Report!.ResponseCode);
    }
}
