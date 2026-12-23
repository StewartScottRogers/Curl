using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins a command reply the output refuses, as when <c>-o</c> names a file that cannot be created
/// (STD-547): measured on curl 8.24.0 with <c>Record-CurlExchange.ps1 -Smtp</c> and
/// <c>-sS -v --mail-rcpt x --mail-rcpt y -o no/dir/f</c>: exit 23, <c>%{size_download}</c> 0,
/// <c>%{response_code}</c> 250, <c>{ [35 bytes data]</c>, <c>* closing connection #0</c>, no
/// further <c>VRFY</c> and no <c>QUIT</c>.
/// </summary>
[TestClass]
public sealed class SmtpProtocolHandlerOutputFailureTests
{
    private const string Opening = "220 localhost ESMTP\r\n250 localhost\r\n";

    private const string Verified = "250 Recorder <recorder@localhost>\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Verified, DisplayName = "final line")]
    [DataRow("250-Recorder <recorder@localhost>\r\n250 ok\r\n", DisplayName = "continuation line")]
    public async Task ExecuteAsync_OutputRefusesAReply_FailsWithExit23AndSendsNothingMore(string reply)
    {
        var events = new RecordingTransferEvents();
        using var output = new FailingOutputStream(new IOException("Could not create the output file."));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18112/h"),
            Output = output,
            Events = events,
            Mail = new MailRequestOptions { Recipients = ["x", "y"] },
        };

        SmtpRun run = await SmtpRun.ExecuteAsync(Diagnostics, context, new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + reply + "221 Bye\r\n")));

        string message = "Failure writing output to destination, passed 35 returned 0";
        Diagnostics.AssertValues("exit code", CurlExitCode.WriteError, run.Result.ExitCode);
        Assert.AreEqual(CurlExitCode.WriteError, run.Result.ExitCode);
        Assert.AreEqual(message, run.Result.ErrorMessage);
        Assert.AreEqual(0, run.Result.BytesTransferred);
        Assert.AreEqual(250, run.Result.Report!.ResponseCode);
        CollectionAssert.AreEqual((string[])["{ 35"], events.Transcript.Where(line => line.StartsWith('{')).ToArray());
        CollectionAssert.AreEqual((string[])["* " + message, "* closing connection #0"], events.Transcript.TakeLast(2).ToArray());
        Assert.EndsWith("VRFY x\r\n", run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_OutputTakesPartOfAReply_NamesWhatItAccepted()
    {
        using var output = new FailingOutputStream(new OutputWriteFailedException(3, "The reader has gone."));
        var context = new TransferContext { Url = CurlUrl.Parse("smtp://127.0.0.1:18112/h"), Output = output };

        SmtpRun run = await SmtpRun.ExecuteAsync(Diagnostics, context, new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + Verified)));

        Diagnostics.AssertValues("error message", "Failure writing output to destination, passed 35 returned 3", run.Result.ErrorMessage);
        Assert.AreEqual("Failure writing output to destination, passed 35 returned 3", run.Result.ErrorMessage);
    }
}
