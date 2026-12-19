using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// STD-508: <c>-m</c> expiring while an FTPS data connection's TLS handshake has not finished is the data connect
/// phase running out, so the transfer ends with exit 28, <c>connect timeout</c>, <c>-v</c> lines <c>connect
/// timeout</c> and <c>shutting down connection #0</c> (curl 8.24.0, <c>Curl_timeleft</c> takes the nearer of
/// <c>-m</c> and the connect timeout while connecting). The clocks are fake, so no second is real.
/// </summary>
[TestClass]
public sealed class FitnessStd508MaxTimeDataConnectTests
{
    private const string LogInAndProtect =
        "331 Password required\r\n230 Logged in\r\n200 PBSZ=0\r\n200 Protection level set to P\r\n" +
        "257 \"/\" is current directory\r\n229 Entering Extended Passive Mode (|||64396|)\r\n200 Type set\r\n213 5\r\n";

    private readonly SteppingTimeProvider clock = new();

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassesDuringTheDataHandshake_EndsWithTheConnectTimeout()
    {
        var events = new RecordingTransferEvents();
        var tls = new StallingDataTlsProvider();
        Task<TransferResult> run = StartAsync(tls, clock, events, TimeSpan.FromSeconds(3), connectTimeout: null, CancellationToken.None);
        await tls.DataHandshakeStarted;

        clock.Advance(TimeSpan.FromMilliseconds(2999));
        Assert.IsFalse(run.IsCompleted);
        clock.Advance(TimeSpan.FromMilliseconds(1));

        TransferResult result = await run;
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("connect timeout", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { "connect timeout", "shutting down connection #0" }, events.Info.TakeLast(2).ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimeoutNearerThanMaxTime_EndsAtTheConnectTimeout()
    {
        var events = new RecordingTransferEvents();
        var tls = new StallingDataTlsProvider();
        Task<TransferResult> run = StartAsync(tls, clock, events, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(2), CancellationToken.None);
        await tls.DataHandshakeStarted;

        clock.Advance(TimeSpan.FromSeconds(2));

        TransferResult result = await run;
        Assert.AreEqual("connect timeout", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeCancelsTheTransferBeforeTheDataLimitsTimerFires_EndsWithTheConnectTimeout()
    {
        var events = new RecordingTransferEvents();
        var tls = new StallingDataTlsProvider();
        var silentClock = new SilentTimersTimeProvider();
        using var watchdog = new CancellationTokenSource();
        Task<TransferResult> run = StartAsync(tls, silentClock, events, TimeSpan.FromSeconds(3), connectTimeout: null, watchdog.Token);
        await tls.DataHandshakeStarted;

        silentClock.Advance(TimeSpan.FromSeconds(3));
        await watchdog.CancelAsync();

        TransferResult result = await run;
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("connect timeout", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferCancelledBeforeMaxTime_IsNotReportedAsAConnectTimeout()
    {
        var tls = new StallingDataTlsProvider();
        using var cancellation = new CancellationTokenSource();
        Task<TransferResult> run = StartAsync(tls, clock, new RecordingTransferEvents(), TimeSpan.FromSeconds(3), connectTimeout: null, cancellation.Token);
        await tls.DataHandshakeStarted;

        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await run);
    }

    [TestMethod]
    public async Task ExecuteAsync_OperationStartedEarlier_CountsMaxTimeFromThere()
    {
        var tls = new StallingDataTlsProvider();
        long operationStarted = clock.GetTimestamp();
        clock.Advance(TimeSpan.FromSeconds(2));
        Task<TransferResult> run = StartAsync(tls, clock, new RecordingTransferEvents(), TimeSpan.FromSeconds(3), connectTimeout: null, CancellationToken.None, operationStarted);
        await tls.DataHandshakeStarted;

        clock.Advance(TimeSpan.FromSeconds(1));

        TransferResult result = await run;
        Assert.AreEqual("connect timeout", result.ErrorMessage);
    }

    private static Task<TransferResult> StartAsync(
        StallingDataTlsProvider tls,
        TimeProvider timeProvider,
        RecordingTransferEvents events,
        TimeSpan maxTime,
        TimeSpan? connectTimeout,
        CancellationToken cancellationToken,
        long? operationStarted = null)
    {
        var plaintextControl = ScriptedConnection.FromReplies("220 ready\r\n234 Proceed\r\n");
        var securedControl = new ScriptedConnection(
            Encoding.Latin1.GetBytes(LogInAndProtect),
            Encoding.Latin1.GetBytes("150 Opening BINARY mode data connection\r\n"));
        tls.SecuredControl = securedControl;
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("ftp://127.0.0.1/a.txt"),
            Output = new MemoryStream(),
            SslLevel = TransportSecurityLevel.Required,
            ConnectTimeout = connectTimeout,
            MaxTime = maxTime,
            OperationStarted = operationStarted,
            TimeProvider = timeProvider,
            CancellationToken = cancellationToken,
            Events = events,
        };
        var handler = new FtpProtocolHandler(new QueuedConnector(ConnectResult.Connected(plaintextControl), ConnectResult.Connected(new ScriptedConnection())), new QueuedListener(), tls);
        return handler.ExecuteAsync(context).AsTask();
    }

    /// <summary>A clock that moves only when told and fires no timer, so a watchdog's cancellation can come first.</summary>
    private sealed class SilentTimersTimeProvider : TimeProvider
    {
        private long ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => ticks;

        public void Advance(TimeSpan by) => ticks += by.Ticks;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) => new SilentTimer();

        private sealed class SilentTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    /// <summary>A TLS provider that secures the control connection at once and leaves the data connection's handshake waiting.</summary>
    private sealed class StallingDataTlsProvider : ITlsProvider
    {
        private readonly TaskCompletionSource dataHandshakeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int handshakes;

        public IConnection SecuredControl { get; set; } = null!;

        public Task DataHandshakeStarted => dataHandshakeStarted.Task;

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientResumingSessionOfAsync(IConnection plaintext, IConnection sessionSource, string targetHost, ITransferEvents events, CancellationToken cancellationToken) =>
            AnswerAsync(cancellationToken);

        private async ValueTask<ConnectResult> AnswerAsync(CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref handshakes) == 1)
            {
                return ConnectResult.Connected(SecuredControl);
            }

            dataHandshakeStarted.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("An infinite delay ended without being cancelled.");
        }
    }
}
