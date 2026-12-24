using System.Net.Sockets;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-414: a TCP reset on the SMTP control connection ends with exit 56 and <c>Recv failure: Connection was reset</c>
/// (<c>Connection reset by peer</c> off Windows) and keeps the last reply's code as the response code (220 after the
/// greeting), where a clean close still prints <c>response reading failed (errno: N)</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd414Tests
{
    private const string Url = "smtp://127.0.0.1:18414/h";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private static ScriptedConnection Reset(string greetingOnly, IOException? failure = null) => new(Encoding.Latin1.GetBytes(greetingOnly))
    {
        FailReadsWhenExhausted = true,
        ReadFailure = failure ?? new IOException("reset", new SocketException((int)SocketError.ConnectionReset)),
    };

    private static TransferContext MailContext() => new()
    {
        Url = CurlUrl.Parse(Url),
        Output = Stream.Null,
        Upload = new MemoryStream("x\r\n"u8.ToArray()),
        Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
    };

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ExecuteAsync_ResetOnEhloOnWindows_ExitsRecvErrorWithTheResetText()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset("220 mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", run.Result.ErrorMessage);
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Linux)]
    public async Task ExecuteAsync_ResetOnEhloOnLinux_ExitsRecvErrorWithTheResetText()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset("220 mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual("Recv failure: Connection reset by peer", run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetOnEhlo_KeepsTheGreetingsCodeAsTheResponseCode()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset("220 mock\r\n"));

        Assert.AreEqual(220, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetOnTheGreeting_HasNoResponseCode()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset(string.Empty));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetAfterDataIsAccepted_ExitsRecvErrorWithTheResetTextAndKeepsTheCode()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset("220 mock\r\n250 mock\r\n250 OK\r\n250 OK\r\n354 go\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        StringAssert.StartsWith(run.Result.ErrorMessage, "Recv failure: ");
        Assert.AreEqual(354, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetOnTheCommandOfASessionWithNoMessage_ExitsRecvErrorWithTheResetText()
    {
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = Stream.Null };

        SmtpRun run = await SmtpRun.ExecuteAsync(context, Reset("220 mock\r\n250 mock\r\n"));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        StringAssert.StartsWith(run.Result.ErrorMessage, "Recv failure: ");
    }

    [TestMethod]
    public async Task ExecuteAsync_ResetWithNoSocketError_KeepsTheResponseReadingFailedText()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), Reset("220 mock\r\n", new IOException("broken")));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(SmtpSessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_CleanCloseOnEhlo_KeepsTheResponseReadingFailedText()
    {
        SmtpRun run = await SmtpRun.ExecuteAsync(MailContext(), new ScriptedConnection(Encoding.Latin1.GetBytes("220 mock\r\n")));

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(SmtpSessionMessages.ResponseReadingFailed, run.Result.ErrorMessage);
    }
}
