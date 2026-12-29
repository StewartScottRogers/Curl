using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// STD-579, STD-580, STD-581, STD-584 and STD-587 (BL-7056), each measured with curl 8.24.0 and
/// <c>Record-CurlExchange.ps1 -Script</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd579To587Tests
{
    private const string Opening = "* OK ready\r\n* CAPABILITY IMAP4rev1\r\nA001 OK CAPABILITY completed\r\n";

    private const string UpToFetch = Opening + "* 2 EXISTS\r\nA002 OK selected\r\n* 1 FETCH (BODY[] {3}\r\nabc";

    private static async Task<(TransferResult Result, string Sent)> RunAsync(TransferContext context, string replies, bool hangs = true, Action? whenItHangs = null)
    {
        var connection = new ScriptedConnection(replies.Length == 0 ? [] : [Encoding.Latin1.GetBytes(replies)]) { HangsWhenExhausted = hangs, WhenItHangs = whenItHangs };
        var handler = new ImapProtocolHandler(new QueuedConnector(ConnectResult.Connected(connection)), new QueuedTlsProvider());
        TransferResult result = await handler.ExecuteAsync(context);
        return (result, Encoding.Latin1.GetString(connection.Sent));
    }

    private static TransferContext For(
        string path, TimeProvider? clock = null, TimeSpan? connectTimeout = null, CancellationToken maxTime = default, Stream? upload = null) => new()
        {
            Url = CurlUrl.Parse("imap://127.0.0.1:18579/" + path),
            Output = new MemoryStream(),
            TimeProvider = clock ?? TimeProvider.System,
            ConnectTimeout = connectTimeout,
            CancellationToken = maxTime,
            Upload = upload,
        };

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutBeforeTheGreeting_SaysServerResponseTimeout()
    {
        HandAdvancedClock clock = new();
        TransferContext context = For(string.Empty, clock, connectTimeout: TimeSpan.FromMilliseconds(50));

        var (result, sent) = await RunAsync(context, string.Empty, whenItHangs: () => clock.Advance(TimeSpan.FromMilliseconds(50)));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("server response timeout", result.ErrorMessage);
        Assert.DoesNotContain("LOGOUT", sent);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(")\r\nB999 OK\r\n")]
    public async Task ExecuteAsync_FetchCompletionNeverArrives_SaysTimeoutWasReachedKeepingTheSizeAndLogsOut(string rest)
    {
        var (result, sent) = await RunAsync(For("INBOX/;MAILINDEX=1", new ServerResponseExpiredClock()), UpToFetch + rest);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        Assert.AreEqual(3, result.BytesTransferred);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeAtTheFetchCompletion_SaysTimeoutWasReachedAndLogsOut()
    {
        using var maxTime = new CancellationTokenSource();

        var (result, sent) = await RunAsync(For("INBOX/;MAILINDEX=1", maxTime: maxTime.Token), UpToFetch, whenItHangs: maxTime.Cancel);

        Assert.AreEqual("Timeout was reached", result.ErrorMessage);
        Assert.AreEqual(3, result.BytesTransferred);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    [DataRow(true, CurlExitCode.OperationTimedOut)]
    [DataRow(false, CurlExitCode.RecvError)]
    public async Task ExecuteAsync_AppendCompletionNeverArrives_ReportsTheMessageSize(bool hangs, CurlExitCode expected)
    {
        TransferContext context = For("INBOX", new ServerResponseExpiredClock(), upload: new MemoryStream("x\r\n"u8.ToArray()));

        var (result, _) = await RunAsync(context, Opening + "+ go\r\n", hangs);

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(3, result.Report?.UploadSize);
        Assert.AreEqual(3, result.Report?.RequestSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeWhileAppending_ReportsTheBytesSent()
    {
        using var maxTime = new CancellationTokenSource();
        TransferContext context = For("INBOX", maxTime: maxTime.Token, upload: new StalledUpload(maxTime.Cancel));

        var cancelled = await Assert.ThrowsAsync<OperationCanceledException>(async () => await RunAsync(context, Opening + "+ go\r\n"));

        var report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        Assert.AreEqual(3, report.UploadSize);
        Assert.AreEqual(3, report.RequestSize);
    }

    [TestMethod]
    [DataRow(Opening, "")]
    [DataRow(Opening + "* 2 EXISTS\r\nA002 OK selected\r\n", "INBOX/;MAILINDEX=1")]
    public async Task ExecuteAsync_ServerResponseTimeoutAfterLogin_LogsOut(string replies, string path)
    {
        var (result, sent) = await RunAsync(For(path, new ServerResponseExpiredClock()), replies);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    [DataRow("INBOX/;MAILINDEX=1", "")]
    [DataRow("INBOX/;MAILINDEX=1", "A002 OK selected\r\n")]
    public async Task ExecuteAsync_ResponseLineTooLargeAfterLogin_LogsOut(string path, string before)
    {
        var (result, sent) = await RunAsync(For(path), Opening + before + "* " + new string('x', 70000) + "\r\n", hangs: false);

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode);
        Assert.IsTrue(sent.EndsWith("LOGOUT\r\n", StringComparison.Ordinal), sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ResponseLineTooLargeAtTheGreeting_SaysNothing()
    {
        var (result, sent) = await RunAsync(For(string.Empty), "* OK " + new string('x', 70000) + "\r\n", hangs: false);

        Assert.AreEqual(CurlExitCode.TooLarge, result.ExitCode);
        Assert.DoesNotContain("LOGOUT", sent);
    }

    [TestMethod]
    public void ResponseReadingFailedWithErrno_OnLinux_IsElevenAsCurl8240()
    {
        Assert.AreEqual("response reading failed (errno: 11)", ImapSessionMessages.ResponseReadingFailedWithErrno(isWindows: false, isMacOs: false));
    }

    private sealed class StalledUpload : MemoryStream
    {
        private readonly Action whenItStalls;

        public StalledUpload(Action whenItStalls)
            : base("x\r\n"u8.ToArray()) => this.whenItStalls = whenItStalls;

        public override long Length => base.Length + 1;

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
    }
}
