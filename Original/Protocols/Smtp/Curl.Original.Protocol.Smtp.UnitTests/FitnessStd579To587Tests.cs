using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// STD-579, STD-581, STD-582, STD-584 and STD-587 (BL-7056), each measured with curl 8.24.0 and
/// <c>Record-CurlExchange.ps1 -Script</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd579To587Tests
{
    private const string Opening = "220 mock\r\n250-mock\r\n250 AUTH PLAIN LOGIN\r\n";

    private const string UpToData = Opening + "250 OK\r\n250 OK\r\n354 go\r\n";

    /// <summary>Gets or sets the running test's context, which MSTest sets.</summary>
    public TestContext TestContext { get; set; } = null!;

    private static TransferContext Mail(
        TimeProvider? clock = null,
        TimeSpan? connectTimeout = null,
        TransportSecurityLevel sslLevel = TransportSecurityLevel.None,
        CancellationToken maxTime = default,
        Stream? upload = null,
        TimeSpan? serverTimeout = null) => new()
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18579/h"),
            Output = Stream.Null,
            Upload = upload ?? new MemoryStream("x\r\n"u8.ToArray()),
            Mail = new MailRequestOptions { From = "a@b", Recipients = ["c@d"] },
            TimeProvider = clock ?? TimeProvider.System,
            ConnectTimeout = connectTimeout,
            FtpServerResponseTimeout = serverTimeout ?? TimeSpan.FromSeconds(60),
            SslLevel = sslLevel,
            CancellationToken = maxTime,
        };

    private Task<SmtpRun> RunAsync(TransferContext context, ScriptedConnection connection) =>
        SmtpRun.ExecuteAsync(TestDiagnostics.For(TestContext), context, connection);

    private static ScriptedConnection Replying(string replies, bool hangs = false) =>
        new(Encoding.Latin1.GetBytes(replies)) { HangsWhenExhausted = hangs };

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutBeforeTheGreeting_SaysServerResponseTimeout()
    {
        HandAdvancedClock clock = new();
        TransferContext context = Mail(clock, connectTimeout: TimeSpan.FromMilliseconds(50));

        SmtpRun run = await RunAsync(context, new ScriptedConnection() { HangsWhenExhausted = true, WhenItHangs = () => clock.Advance(TimeSpan.FromMilliseconds(50)) });

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.AreEqual("server response timeout", run.Result.ErrorMessage);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
        Assert.DoesNotContain("QUIT", run.Sent);
    }

    [TestMethod]
    [DataRow(Opening + "250 OK\r\n250 OK\r\n354 go\r\n", "", 354, DisplayName = "clean close at end of data")]
    [DataRow(Opening, "", 0, DisplayName = "close at MAIL")]
    [DataRow("220 mock\r\n", "250-loc", 0, DisplayName = "part of EHLO's reply")]
    [DataRow(Opening + "250 OK\r\n", "25", 0, DisplayName = "part of RCPT's reply")]
    [DataRow(UpToData, "25", 0, DisplayName = "part of the end-of-data reply")]
    public async Task ExecuteAsync_ServerCloses_ReportsCurlsResponseCode(string whole, string part, int expected)
    {
        var connection = new ScriptedConnection(part.Length == 0 ? [Encoding.Latin1.GetBytes(whole)] : [Encoding.Latin1.GetBytes(whole), Encoding.Latin1.GetBytes(part)]);

        SmtpRun run = await RunAsync(Mail(), connection);

        Assert.AreEqual(CurlExitCode.RecvError, run.Result.ExitCode);
        Assert.AreEqual(expected, run.Result.Report?.ResponseCode);
    }

    [TestMethod]
    [DataRow(Opening, "250 a\0b\r\n", CurlExitCode.WeirdServerReply)]
    [DataRow(Opening, null, CurlExitCode.TooLarge)]
    [DataRow(Opening + "250 OK\r\n", null, CurlExitCode.TooLarge)]
    [DataRow(Opening + "250 OK\r\n250 OK\r\n", null, CurlExitCode.TooLarge)]
    [DataRow(UpToData, null, CurlExitCode.TooLarge)]
    public async Task ExecuteAsync_UnreadableReply_ReportsZeroAndSaysQuit(string whole, string? bad, CurlExitCode expected)
    {
        var connection = Replying(whole + (bad ?? "250 " + new string('x', 70000) + "\r\n"));

        SmtpRun run = await RunAsync(Mail(), connection);

        Assert.AreEqual(expected, run.Result.ExitCode);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
        Assert.IsTrue(run.Sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), run.Sent);
    }

    [TestMethod]
    [DataRow(Opening)]
    [DataRow(Opening + "250 OK\r\n")]
    [DataRow(UpToData)]
    public async Task ExecuteAsync_ServerResponseTimeout_SaysQuit(string replies)
    {
        SmtpRun run = await RunAsync(Mail(new ServerResponseExpiredClock()), Replying(replies, hangs: true));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.IsTrue(run.Sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_HelpNeverAnswered_SaysQuit()
    {
        var context = new TransferContext { Url = CurlUrl.Parse("smtp://127.0.0.1:18579/h"), Output = Stream.Null, TimeProvider = new ServerResponseExpiredClock() };

        SmtpRun run = await RunAsync(context, Replying(Opening, hangs: true));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, run.Result.ExitCode);
        Assert.AreEqual(0, run.Result.Report?.ResponseCode);
        Assert.IsTrue(run.Sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), run.Sent);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("25")]
    [DataRow("junk\r\n")]
    public async Task ExecuteAsync_MaxTimeAtEndOfData_SaysQuit(string part)
    {
        using var maxTime = new CancellationTokenSource();
        var connection = new ScriptedConnection(part.Length == 0 ? [Encoding.Latin1.GetBytes(UpToData)] : [Encoding.Latin1.GetBytes(UpToData), Encoding.Latin1.GetBytes(part)])
        {
            HangsWhenExhausted = true,
            WhenItHangs = maxTime.Cancel,
        };

        SmtpRun run = await RunAsync(Mail(maxTime: maxTime.Token), connection);

        Assert.AreEqual("Timeout was reached", run.Result.ErrorMessage);
        Assert.AreEqual(part.Length == 0 ? 354 : 0, run.Result.Report?.ResponseCode);
        Assert.IsTrue(run.Sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), run.Sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutInTheStartTlsHandshake_Reports220()
    {
        HandAdvancedClock clock = new();
        TransferContext context = Mail(clock, connectTimeout: TimeSpan.FromMilliseconds(50), sslLevel: TransportSecurityLevel.Required);
        var handler = new SmtpProtocolHandler(
            new QueuedConnector(ConnectResult.Connected(Replying("220 mock\r\n250-mock\r\n250 STARTTLS\r\n220 go\r\n"))),
            new StalledTlsProvider(() => clock.Advance(TimeSpan.FromMilliseconds(50))));

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.AreEqual(220, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeInTheStartTlsHandshake_Reports220()
    {
        using var maxTime = new CancellationTokenSource();
        TransferContext context = Mail(sslLevel: TransportSecurityLevel.Required, maxTime: maxTime.Token);
        var handler = new SmtpProtocolHandler(
            new QueuedConnector(ConnectResult.Connected(Replying("220 mock\r\n250-mock\r\n250 STARTTLS\r\n220 go\r\n"))), new StalledTlsProvider(maxTime.Cancel));

        var cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        Assert.AreEqual(220, ((TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!).ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeWhileUploading_ReportsTheBytesSentAsTheRequestSize()
    {
        using var maxTime = new CancellationTokenSource();
        TransferContext context = Mail(maxTime: maxTime.Token, upload: new StalledUpload(70000, maxTime.Cancel));
        var handler = new SmtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(Replying(UpToData))), new QueuedTlsProvider());

        var cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        var report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.IsGreaterThan(0, report.UploadSize);
        Assert.AreEqual(report.UploadSize, report.RequestSize);
    }

    [TestMethod]
    public void ResponseReadingFailedWithErrno_OnLinux_IsElevenAsCurl8240()
    {
        Assert.AreEqual("response reading failed (errno: 11)", SmtpSessionMessages.ResponseReadingFailedWithErrno(isWindows: false, isMacOs: false));
    }

    private sealed class StalledTlsProvider(Action whenItStalls) : ITlsProvider
    {
        public async ValueTask<ConnectResult> AuthenticateAsClientAsync(
            IConnection plaintext, string targetHost, CancellationToken cancellationToken)
        {
            whenItStalls();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return ConnectResult.Connected(plaintext);
        }
    }

    /// <summary>Gives its first <paramref name="length" /> bytes, then says it stalls and waits until it is cancelled.</summary>
    private sealed class StalledUpload(int length, Action whenItStalls) : MemoryStream(Encoding.Latin1.GetBytes(new string('a', length)))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position < base.Length)
            {
                return await base.ReadAsync(buffer, cancellationToken);
            }

            whenItStalls();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }

        public override long Length => base.Length + 1;
    }

    [TestMethod]
    public async Task ExecuteAsync_QuitReplyOutlastsTheServerResponseTimeout_StillSucceeds()
    {
        ScriptedConnection connection = Replying(UpToData + "250 OK\r\n", hangs: true);
        ExpiresAfterQuitClock clock = new(() => Encoding.Latin1.GetString(connection.Sent).EndsWith("QUIT\r\n", StringComparison.Ordinal));
        TransferContext context = Mail(clock, serverTimeout: TimeSpan.FromMilliseconds(50));

        SmtpRun run = await RunAsync(context, connection);

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode, run.Result.ErrorMessage);
        Assert.IsTrue(run.Sent.EndsWith("QUIT\r\n", StringComparison.Ordinal), run.Sent);
    }
}
