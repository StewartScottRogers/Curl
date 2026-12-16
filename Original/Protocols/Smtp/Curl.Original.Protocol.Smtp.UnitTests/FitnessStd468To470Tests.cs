using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-468, STD-469 and STD-470 (BL-6714): <c>-m</c> passing while the end-of-data reply is awaited is curl's
/// <c>server response timeout</c> with the 354 kept as the response code; <c>-m</c> passing at any other wait, and
/// a NUL byte in the EHLO reply, keep the last reply's code; a failed SASL exchange (exit 94) keeps the 334 and writes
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
        limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var connection = new ScriptedConnection(Encoding.Latin1.GetBytes(replies)) { HangsWhenExhausted = true };
        return SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), MailContext(limit.Token), connection);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeLimitPassesWhileTheEndOfDataReplyIsAwaited_ExitsServerResponseTimeoutKeepingThe354()
    {
        SmtpRun run = await RunStalledAsync(Opening + "250 OK\r\n354 go ahead\r\n", out CancellationTokenSource limit);
        using (limit)
        {
            Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
            Assert.AreEqual("server response timeout", run.Result.ErrorMessage);
            Assert.AreEqual(354, run.Result.Report?.ResponseCode);
            Assert.DoesNotContain("QUIT", run.Sent);
        }
    }

    [TestMethod]
    [DataRow("220 mock\r\n", 220, DisplayName = "EHLO")]
    [DataRow(Opening, 250, DisplayName = "MAIL")]
    [DataRow(Opening + "250 OK\r\n", 250, DisplayName = "RCPT")]
    public async Task ExecuteAsync_TimeLimitPassesWhileAReplyIsAwaited_CarriesTheLastReplyCodeOnTheCancellation(string replies, int expectedCode)
    {
        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await RunStalledAsync(replies, out _));

        var report = (TransferReport)cancelled.Data[ReportDataKey]!;
        Assert.AreEqual(expectedCode, report.ResponseCode);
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
