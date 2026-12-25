using System.Net;
using System.Text;

using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-544 (BL-7017), measured against curl 8.24.0: <c>--connect-timeout</c> limits the making of an FTP data
/// connection, active (exit 12) and passive (exit 28). The clock is a <see cref="SteppingTimeProvider" />.
/// </summary>
[TestClass]
public sealed class FitnessStd544Tests
{
    private const string LoggedIn = "220 Ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n";

    private const string Opened = "213 5\r\n150 Opening\r\n";

    private readonly SteppingTimeProvider clock = new();

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    public async Task ExecuteAsync_ServerNeverConnectsBack_FailsWith12AfterTheConnectTimeoutFromTheEprtReply()
    {
        Task<TransferResult> run = StartActiveAsync(TimeSpan.FromSeconds(1));
        await clock.TimerArmedAt(TimeSpan.FromSeconds(1));

        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.FtpAcceptTimeout, result.ExitCode);
        Assert.AreEqual("Accept timeout occurred while waiting server connect", result.ErrorMessage);
        CollectionAssert.Contains(events.Info, "Received only partial file: 0 bytes");
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutRunsOutWithNoReplyToRetr_FailsWith12WithoutWaitingForTheReply()
    {
        Task<TransferResult> run = StartActiveAsync(TimeSpan.FromSeconds(1), answersRetr: false);
        await clock.TimerArmedAt(TimeSpan.FromSeconds(1));

        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.FtpAcceptTimeout, result.ExitCode);
        Assert.AreEqual(0, result.Report!.ResponseCode);
        CollectionAssert.AreEqual(
            new[]
            {
                "Accept timeout occurred while waiting server connect", "Remembering we are in directory \"\"", "FTP response timeout",
                "control connection looks dead", "shutting down connection #0",
            },
            events.Info.SkipWhile(line => line != "Accept timeout occurred while waiting server connect").ToArray());
    }

    [TestMethod]
    [DataRow(false, DisplayName = "PASV")]
    [DataRow(true, DisplayName = "EPSV, with no PASV tried afterwards")]
    public async Task ExecuteAsync_PassiveDataConnectionNeverOpens_FailsWith28AtTheConnectTimeout(bool epsv)
    {
        string passive = epsv ? "229 Entering Extended Passive Mode (|||1793|)\r\n" : "227 Entering Passive Mode (127,0,0,1,7,1)\r\n";
        var control = ScriptedConnection.FromReplies(LoggedIn + passive);
        var connector = new HangingDataConnector(control);
        Task<TransferResult> run = StartAsync(connector, TimeSpan.FromSeconds(1), disableEpsv: !epsv);
        Assert.AreSame(connector.DataDialStarted, await Task.WhenAny(connector.DataDialStarted, run), run.IsCompleted ? run.Result.ErrorMessage : null);

        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timeout after 1000 ms", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Connection timeout after 1000 ms", "Failed to connect to 127.0.0.1:21 via 127.0.0.1:1793 after 1000 ms: Timeout was reached", "shutting down connection #0" },
            events.Info.SkipWhile(line => line != "Connection timeout after 1000 ms").ToArray());
        Assert.DoesNotContain("PASV\r\nPASV", Encoding.Latin1.GetString(control.Sent));
        Assert.AreEqual(!epsv, Encoding.Latin1.GetString(control.Sent).Contains("PASV", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ExecuteAsync_PassiveDataConnectionTimesOutLateInTheOperation_CountsTheMillisecondsFromItsStart()
    {
        var connector = new HangingDataConnector(ScriptedConnection.FromReplies(LoggedIn + "229 ok (|||1793|)\r\n"));
        clock.Advance(TimeSpan.FromSeconds(5));
        Task<TransferResult> run = StartAsync(connector, TimeSpan.FromSeconds(1), operationStarted: 0);
        Assert.AreSame(connector.DataDialStarted, await Task.WhenAny(connector.DataDialStarted, run), run.IsCompleted ? run.Result.ErrorMessage : null);

        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await run.WaitAsync(TimeSpan.FromSeconds(30));

        Assert.AreEqual("Connection timeout after 6000 ms", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledWhileTheDataConnectionIsMade_IsNotReportedAsAConnectTimeout()
    {
        using var cancellation = new CancellationTokenSource();
        var connector = new HangingDataConnector(ScriptedConnection.FromReplies(LoggedIn + "229 ok (|||1793|)\r\n"));
        Task<TransferResult> run = StartAsync(connector, TimeSpan.FromSeconds(1), cancellationToken: cancellation.Token);
        Assert.AreSame(connector.DataDialStarted, await Task.WhenAny(connector.DataDialStarted, run), run.IsCompleted ? run.Result.ErrorMessage : null);

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await run);
    }

    private Task<TransferResult> StartActiveAsync(TimeSpan connectTimeout, bool answersRetr = true)
    {
        var control = new StallingConnection(Encoding.Latin1.GetBytes(LoggedIn + "200 EPRT ok\r\n200 Type set\r\n" + (answersRetr ? Opened : "213 5\r\n")));
        var listener = new QueuedListener(ListenResult.Listening(new ScriptedPendingConnection(new IPEndPoint(IPAddress.Loopback, 52273), null)));
        return StartAsync(new QueuedConnector(ConnectResult.Connected(control)), connectTimeout, ftpPort: "127.0.0.1", listener: listener);
    }

    private Task<TransferResult> StartAsync(
        IConnector connector,
        TimeSpan connectTimeout,
        bool disableEpsv = false,
        string? ftpPort = null,
        QueuedListener? listener = null,
        CancellationToken cancellationToken = default,
        long? operationStarted = null)
    {
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1/a.txt"),
            Output = new MemoryStream(),
            Events = events,
            ConnectTimeout = connectTimeout,
            TimeProvider = clock,
            FtpDisableEpsv = disableEpsv,
            FtpPort = ftpPort,
            CancellationToken = cancellationToken,
            OperationStarted = operationStarted,
        };
        return new FtpProtocolHandler(connector, listener ?? new QueuedListener(), new QueuedTlsProvider()).ExecuteAsync(context).AsTask();
    }

    /// <summary>Answers the control connect at once and leaves the data connect waiting for its token.</summary>
    private sealed class HangingDataConnector(IConnection control) : IConnector
    {
        private readonly TaskCompletionSource dataDialStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int dials;

        public Task DataDialStarted => dataDialStarted.Task;

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref dials) == 1)
            {
                return ConnectResult.Connected(control);
            }

            dataDialStarted.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
