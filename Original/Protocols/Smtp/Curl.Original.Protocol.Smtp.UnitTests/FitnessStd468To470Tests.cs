using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-468, STD-469 and STD-470 (BL-6714): <c>-m</c> passing while the end-of-data reply is awaited is curl 8.24.0's
/// <c>Timeout was reached</c> (STD-515) with the 354 kept as the response code; <c>-m</c> passing at any other wait
/// reports response code 0 (STD-514); a NUL byte in the EHLO reply keeps the last reply's code; a failed SASL exchange (exit 94) keeps the 334 and writes
/// no <c>-v</c> line of its message.
/// </summary>
[TestClass]
public sealed class FitnessStd468To470Tests
{
    private const string Opening = "220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n250 OK\r\n";

    private const string ReportDataKey = "Curl.Engine.TransferReport";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private static TransferContext MailContext(CancellationToken limit, ITransferEvents? events = null, NetworkCredential? credentials = null) => new()
    {
        Url = CurlUrl.Parse("smtp://127.0.0.1:18468/h"),
        Output = Stream.Null,
        Upload = new MemoryStream("x\r\n"u8.ToArray()),
        Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
        CancellationToken = limit,
        Events = events ?? new RecordingTransferEvents(),
        Credentials = credentials,
    };

    private Task<SmtpRun> RunStalledAsync(string replies, out CancellationTokenSource limit)
    {
        CancellationTokenSource maxTime = limit = new CancellationTokenSource();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies)) { HangsWhenExhausted = true, WhenItHangs = maxTime.Cancel };
        return SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), MailContext(limit.Token), connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeLimitPassesWhileTheEndOfDataReplyIsAwaited_ExitsTimeoutWasReachedKeepingThe354()
    {
        SmtpRun run = await RunStalledAsync(Opening + "250 OK\r\n354 go ahead\r\n", out CancellationTokenSource limit);
        using (limit)
        {
            Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
            Assert.AreEqual("Timeout was reached", run.Result.ErrorMessage);
            Assert.AreEqual(354, run.Result.Report?.ResponseCode);
            Assert.Contains("QUIT", run.Sent);
        }
    }

    [TestMethod]
    [DataRow("220 mock\r\n", DisplayName = "EHLO")]
    [DataRow("220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n", DisplayName = "MAIL")]
    [DataRow(Opening, DisplayName = "RCPT")]
    [DataRow(Opening + "250 OK\r\n", DisplayName = "DATA")]
    public async Task ExecuteAsync_TimeLimitPassesWhileAReplyIsAwaited_CarriesResponseCodeZeroOnTheCancellation(string replies)
    {
        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await RunStalledAsync(replies, out _));

        var report = (TransferReport)cancelled.Data[ReportDataKey]!;
        Assert.AreEqual(0, report.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeLimitPassesWhileAnAuthReplyIsAwaited_CarriesResponseCodeZeroOnTheCancellation()
    {
        using var limit = new CancellationTokenSource();
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("220 mock\r\n250-mock\r\n250 AUTH PLAIN\r\n")) { HangsWhenExhausted = true, WhenItHangs = limit.Cancel };
        TransferContext context = MailContext(limit.Token, credentials: new NetworkCredential("u", "p"));

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, connection));

        Assert.AreEqual(0, ((TransferReport)cancelled.Data[ReportDataKey]!).ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_EhloReplyHoldsANulByte_KeepsTheGreetingCodeAsTheResponseCode()
    {
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("220 hi\r\n250-mo\0ck\r\n250 OK\r\n"));

        SmtpRun run = await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), MailContext(CancellationToken.None), connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, run.Result.ExitCode);
        Assert.AreEqual(220, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_NtlmExchangeFailsWithAuthError_KeepsThe334AndWritesNoLineOfItsMessage()
    {
        var events = new RecordingTransferEvents();
        TransferContext context = MailContext(CancellationToken.None, events, new NetworkCredential("user", "pencil"));
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes("220 mock\r\n250-mock\r\n250 AUTH PLAIN\r\n334 \r\n"));

        SmtpRun run = await SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, connection, new RejectingSaslAuthenticator("PLAIN"));

        Assert.AreEqual(CurlExitCode.AuthError, run.Result.ExitCode);
        Assert.AreEqual(334, run.Result.Report?.ResponseCode);
        Assert.DoesNotContain("* An authentication function returned an error", events.Transcript);
    }
}
