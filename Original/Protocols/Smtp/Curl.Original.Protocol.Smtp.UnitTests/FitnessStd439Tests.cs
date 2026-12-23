using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-439: a server that stops answering the SMTP control connection ends the transfer after the server response
/// timeout with exit 28 and <c>server response timeout</c> (<c>Timeout was reached</c> while the end-of-data reply is
/// awaited, STD-515), with response code 0 (354 once <c>DATA</c> was accepted, STD-514), and sends <c>QUIT</c> once the session is open (STD-587), as
/// curl 8.24.0's pingpong timeout does.
/// </summary>
[TestClass]
public sealed class FitnessStd439Tests
{
    private const string Opening = "220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n250 OK\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private async Task<SmtpRun> RunAsync(string replies)
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies)) { HangsWhenExhausted = true };
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18439/h"),
            Output = Stream.Null,
            Upload = new MemoryStream("x\r\n"u8.ToArray()),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
            TimeProvider = new ServerResponseExpiredClock(),
        };
        return await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_RcptNeverAnswered_ExitsOperationTimedOutWithResponseCodeZero()
    {
        SmtpRun run = await RunAsync(Opening);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.AreEqual("server response timeout", run.Result.ErrorMessage);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
        Assert.Contains("QUIT", run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EndOfDataNeverAnswered_ExitsOperationTimedOutTimeoutWasReachedKeepingTheDataCode()
    {
        SmtpRun run = await RunAsync(Opening + "250 OK\r\n354 go ahead\r\n");

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.AreEqual("Timeout was reached", run.Result.ErrorMessage);
        Assert.AreEqual(354, run.Result.Report?.ResponseCode);
        Assert.Contains("QUIT", run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_EhloNeverAnswered_ExitsOperationTimedOutWithResponseCodeZero()
    {
        SmtpRun run = await RunAsync("220 mock\r\n");

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
    }
}
