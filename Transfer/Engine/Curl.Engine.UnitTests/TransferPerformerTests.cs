using Curl.Api.Options.Behaviour;
using Curl.Cli;
using Curl.Console;
using Curl.Core;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="TransferPerformer" />, the redirect-following attempt split out of
/// <see cref="CurlCommandRunner" /> (ADR-0506, BL-2282): one attempt follows a redirect, ends with
/// exit 28 when its <c>-Y</c>/<c>-y</c> or <c>-m</c> watchdog cancels it, and numbers the run's
/// transfers and connections, on fake handlers and a <see cref="SteppingTimeProvider" /> so no
/// second is real.
/// </summary>
[TestClass]
public sealed partial class TransferPerformerTests
{
    private const string First = "http://127.0.0.1:18282/a";
    private const string Next = "http://127.0.0.1:18282/next";

    private readonly SteppingTimeProvider clock = new();

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_RedirectUnderFollow_FollowsToTheNextUrl()
    {
        ScriptedHandler handler = new(Redirect(302, Next), TransferResult.Success(6));
        EngineTransferState state = NewState();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, Http = new HttpRequestOptions { FollowRedirects = true } };

        TransferResult result = await TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());

        Assert.IsTrue(result.IsSuccess);
        CollectionAssert.AreEqual(new[] { First, Next }, handler.Urls);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_InjectedBodyAndHeaderStreams_EachReceivesOnlyItsBytes()
    {
        using MemoryStream body = new();
        using MemoryStream header = new();
        WritingHandler handler = new("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray(), "hello\n"u8.ToArray());
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = body, HeaderOutput = header };

        TransferResult result = await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy());

        Assert.IsTrue(result.IsSuccess);
        CollectionAssert.AreEqual("hello\n"u8.ToArray(), body.ToArray());
        CollectionAssert.AreEqual("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray(), header.ToArray());
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_StalledBelowSpeedLimit_Exits28TooSlow()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        LowSpeedWatchdog? watchdog = performer.StartLowSpeedWatchdog(state, new EasyTransferOptions { LowSpeedLimit = 100, LowSpeedTime = TimeSpan.FromSeconds(2) }, "http://h/", NoDiagnosticLog.Instance);
        StallingHandler handler = new();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(3));
        TransferResult result = await attempt;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Operation too slow. Less than 100 bytes/sec transferred the last 2 seconds", result.ErrorMessage);
        Assert.IsNull(state.AttemptLowSpeedWatchdog);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_PastMaxTime_Exits28TimedOut()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        performer.StartLowSpeedWatchdog(state, new EasyTransferOptions { LowSpeedLimit = 1, LowSpeedTime = TimeSpan.FromSeconds(100) }, "http://h/", NoDiagnosticLog.Instance);
        MaxTimeWatchdog? watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance);
        StallingHandler handler = new();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await attempt;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1000 milliseconds", result.ErrorMessage);
        Assert.IsNull(state.AttemptMaxTimeWatchdog);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_HandlerStuckWhateverItsToken_Exits28OnceTheEndingLimitPassed_BL7156()
    {
        EngineTransferState state = NewState();
        MaxTimeWatchdog watchdog = new(TimeSpan.FromSeconds(1), clock) { EndingClock = clock };
        state.AttemptMaxTimeWatchdog = watchdog;
        StallingHandler handler = new() { IgnoresCancellation = true };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog.Token };
        clock.Advance(TimeSpan.FromSeconds(1));

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        bool endedBeforeTheLimit = attempt.IsCompleted;
        clock.Advance(MaxTimeWatchdog.EndingLimit);
        TransferResult result = await attempt;

        Assert.IsFalse(endedBeforeTheLimit);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Connection timed out after 1000 milliseconds", result.ErrorMessage);
        Assert.HasCount(1, handler.Told);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_StalledBelowSpeedLimit_TellsTheHandlerOnceWithTheExit28Result()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        LowSpeedWatchdog? watchdog = performer.StartLowSpeedWatchdog(state, new EasyTransferOptions { LowSpeedLimit = 100, LowSpeedTime = TimeSpan.FromSeconds(2) }, "http://h/", NoDiagnosticLog.Instance);
        StallingHandler handler = new();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(3));
        await attempt;

        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_PastMaxTime_TellsTheHandlerOnceWithTheExit28Result()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        MaxTimeWatchdog? watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance);
        StallingHandler handler = new();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        await attempt;

        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_PastMaxTimeAfterConnecting_KeepsTheCancellationsReport_BL5491()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        MaxTimeWatchdog? watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance);
        TransferReport carried = new() { ConnectionCount = 1 };
        StallingHandler handler = new() { CarriedReport = carried };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await attempt;

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(1, result.Report!.ConnectionCount);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_PastMaxTimeAfterBytesCame_StampsStartTransfer_BL5843()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        MaxTimeWatchdog? watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance);
        TransferReport carried = new() { ConnectionCount = 1, Timings = new TransferTimings(1, null, 2, null, null, 9) };
        StallingHandler handler = new() { CarriedReport = carried, BytesToReport = 6 };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token, Progress = watchdog.WatchProgress(NoTransferProgress.Instance) };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await attempt;

        Assert.AreEqual(9, result.Report!.Timings!.FirstByteReceived);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_PastMaxTimeBeforeAnyByte_LeavesStartTransferUnset_BL5843()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        MaxTimeWatchdog? watchdog = performer.StartMaxTimeWatchdog(state, new EasyTransferOptions { Timeout = TimeSpan.FromSeconds(1) }, NoDiagnosticLog.Instance);
        TransferReport carried = new() { ConnectionCount = 1, Timings = new TransferTimings(1, null, 2, null, null, 9) };
        StallingHandler handler = new() { CarriedReport = carried };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = watchdog!.Token };

        Task<TransferResult> attempt = TransferPerformer.FollowWatchingSpeedAsync(state, Follower(handler), context, new RedirectPolicy());
        await handler.Stalled;
        clock.Advance(TimeSpan.FromSeconds(1));
        TransferResult result = await attempt;

        Assert.IsNull(result.Report!.Timings!.FirstByteReceived);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_CancelledWithoutWatchdog_Throws()
    {
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = cancelled.Token };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(new StallingHandler()), context, new RedirectPolicy()));
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_AbortTokenCancelled_TellsTheHandlerOnceWithTheAbortAndStillThrows_BL5170()
    {
        using CancellationTokenSource cancelled = new();
        await cancelled.CancelAsync();
        StallingHandler handler = new();
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null, CancellationToken = cancelled.Token };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.AbortedByCallback, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_HopThrows_TellsTheHandlerOnceAndRethrowsTheSameException_BL5170()
    {
        StallingHandler handler = new() { Failure = new InvalidOperationException("hop broke") };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.AreEqual("hop broke", thrown.Message);
        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.FailedInit, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_ReadAbortEscapesAsIOExceptionAndCallerAnswersAbort_TellsTheHandlerExit42_BL5173()
    {
        StallingHandler handler = new() { Failure = new IOException("operation aborted by callback") };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        await Assert.ThrowsAsync<IOException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(
                NewState(),
                Follower(handler),
                context,
                new RedirectPolicy(),
                exception => exception is IOException));

        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.AbortedByCallback, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_HopCancelledWhileTheTransfersTokenIsNot_IsNotToldExit42_BL5173()
    {
        StallingHandler handler = new() { Failure = new TaskCanceledException("internal timeout") };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        await Assert.ThrowsAsync<TaskCanceledException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.HasCount(1, handler.Told);
        Assert.AreEqual(CurlExitCode.FailedInit, handler.Told[0].ExitCode);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_HopThrows_RethrownExceptionKeepsTheHopsFrame_BL5172()
    {
        StallingHandler handler = new() { Failure = new InvalidOperationException("hop broke") };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.IsNotNull(thrown.StackTrace);
        Assert.Contains(nameof(StallingHandler.ExecuteAsync), thrown.StackTrace);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_NotificationThrowsAfterASuccessfulChain_HandlerToldOnce_BL5172()
    {
        StallingHandler handler = new() { Succeeds = true, NotificationFailure = new InvalidOperationException("told badly") };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.AreEqual("told badly", thrown.Message);
        Assert.HasCount(1, handler.Told);
    }

    [TestMethod]
    public async Task FollowWatchingSpeedAsync_NotificationThrowsWhileReportingAHopsException_TheHopsExceptionLeaves_BL5172()
    {
        StallingHandler handler = new()
        {
            Failure = new InvalidOperationException("hop broke"),
            NotificationFailure = new ArgumentException("told badly"),
        };
        TransferContext context = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        InvalidOperationException thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await TransferPerformer.FollowWatchingSpeedAsync(NewState(), Follower(handler), context, new RedirectPolicy()));

        Assert.AreEqual("hop broke", thrown.Message);
        Assert.HasCount(1, handler.Told);
    }

    [TestMethod]
    public void StartWatchdogs_NothingToWatch_KeepNone()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();

        Assert.IsNull(performer.StartLowSpeedWatchdog(state, new EasyTransferOptions(), "http://h/", NoDiagnosticLog.Instance));
        Assert.IsNull(performer.StartMaxTimeWatchdog(state, new EasyTransferOptions(), NoDiagnosticLog.Instance));
        Assert.IsNull(state.AttemptLowSpeedWatchdog);
        Assert.IsNull(state.AttemptMaxTimeWatchdog);
    }

    [TestMethod]
    public void RecordSerialAttemptStart_SerialRun_RecordsNowAndParallelRunLeavesIt()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        Assert.IsNull(performer.SerialTransferStart);

        performer.RecordSerialAttemptStart(runsInParallel: true);
        Assert.IsNull(performer.SerialTransferStart);

        clock.Advance(TimeSpan.FromSeconds(2));
        performer.RecordSerialAttemptStart(runsInParallel: false);
        Assert.AreEqual(clock.GetTimestamp(), performer.SerialTransferStart);
    }

    [TestMethod]
    public void GivenOrOnClock_GivenOrNot_UsesTheGivenOneElseAClockOfItsOwn()
    {
        TransferPerformer given = new(clock, EasyErrorText);

        TransferPerformer onClock = TransferPerformer.GivenOrOnClock(null, clock, EasyErrorText);
        clock.Advance(TimeSpan.FromSeconds(4));
        onClock.RecordSerialAttemptStart(runsInParallel: false);

        Assert.AreSame(given, TransferPerformer.GivenOrOnClock(given, null, EasyErrorText));
        Assert.AreEqual(clock.GetTimestamp(), onClock.SerialTransferStart);
        Assert.IsNotNull(TransferPerformer.GivenOrOnClock(null, null, EasyErrorText));
    }

    [TestMethod]
    public void TakeIds_CountFromZero()
    {
        TransferPerformer performer = new(clock, EasyErrorText);

        Assert.AreEqual(0, performer.NextTransferId);
        Assert.AreEqual(0, performer.TakeTransferId());
        Assert.AreEqual(1, performer.NextTransferId);
        Assert.AreEqual(0, performer.TakeConnectionId());
        Assert.AreEqual(1, performer.TakeConnectionId());
    }

    [TestMethod]
    public void TakeSubTransferConnectionId_NumbersTheRunningTransferFirst()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        long? transferId = null;
        performer.NumberRunningTransfer = () => transferId ??= performer.TakeConnectionId();

        long first = performer.TakeSubTransferConnectionId();
        long second = performer.TakeSubTransferConnectionId();

        Assert.AreEqual(0L, transferId);
        Assert.AreEqual(1, first);
        Assert.AreEqual(2, second);
    }

    [TestMethod]
    public void TakeSubTransferConnectionId_WithNoRunningTransferToNumber_TakesTheNextId()
    {
        TransferPerformer performer = new(clock, EasyErrorText);

        Assert.AreEqual(0, performer.TakeSubTransferConnectionId());
    }

    [TestMethod]
    public void TakeNextAttemptIds_AttemptWithoutConnection_TakesNewIds()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        performer.TakeTransferId();
        EngineTransferState state = NewState();

        performer.TakeNextAttemptIds(state, retriedUsedAConnection: true);

        Assert.AreEqual(0, state.RetriedConnectionId);
        Assert.IsNull(state.ConnectionId);
        Assert.AreEqual(1, state.RetryTransferId);
        Assert.AreEqual(1, performer.TakeConnectionId());
    }

    /// <summary>curl 8.24.0 gives an attempt refused before it has a connection an xfer_id and no conn_id (STD-640).</summary>
    [TestMethod]
    public void TakeNextAttemptIds_AttemptRefusedBeforeAConnection_TakesATransferIdOnly()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        performer.TakeTransferId();
        EngineTransferState state = NewState();

        performer.TakeNextAttemptIds(state, retriedUsedAConnection: false);

        Assert.IsNull(state.RetriedConnectionId);
        Assert.AreEqual(1, state.RetryTransferId);
        Assert.AreEqual(0, performer.TakeConnectionId());
    }

    [TestMethod]
    public void TakeNextAttemptIds_AttemptWithConnection_KeepsItsConnectionId()
    {
        TransferPerformer performer = new(clock, EasyErrorText);
        EngineTransferState state = NewState();
        state.ConnectionId = 5;

        performer.TakeNextAttemptIds(state, retriedUsedAConnection: true);

        Assert.AreEqual(5, state.RetriedConnectionId);
        Assert.IsNull(state.ConnectionId);
        Assert.AreEqual(0, state.RetryTransferId);
        Assert.AreEqual(0, performer.TakeConnectionId());
    }

    [TestMethod]
    [DataRow("http://h/", 0, 9, true, DisplayName = "http reusing the connection keeps its id")]
    [DataRow("https://h/", 0, 9, true, DisplayName = "https reusing the connection keeps its id")]
    [DataRow("http://h/", 1, 9, false, DisplayName = "http opening a connection takes a new id")]
    [DataRow("http://h/", 0, 0, false, DisplayName = "http that sent no request, its connect refused, takes a new id (STD-640)")]
    [DataRow("ftp://h/", 0, 9, false, DisplayName = "another scheme is taken to have opened one")]
    public void KeepRetriedConnectionIdWhenReused_Attempt_KeepsIdOnlyWhenReused(string url, int connections, int requestSize, bool keeps)
    {
        EngineTransferState state = NewState();
        state.RetriedConnectionId = 3;
        TransferResult attempt = TransferResult.Success(0) with { Report = new TransferReport { ConnectionCount = connections, RequestSize = requestSize } };

        TransferPerformer.KeepRetriedConnectionIdWhenReused(state, new TransferContext { Url = CurlUrl.Parse(url), Output = Stream.Null }, attempt);

        Assert.AreEqual(keeps ? 3 : null, state.ConnectionId);
    }

    [TestMethod]
    public void KeepRetriedConnectionIdWhenReused_RedirectedAttemptThatFailedToConnect_TakesANewId()
    {
        EngineTransferState state = NewState();
        state.RetriedConnectionId = 1;
        TransferResult attempt = TransferResult.Failure(CurlExitCode.CouldntConnect, "refused") with { Report = new TransferReport { ConnectionCount = 0, RequestSize = 9, RedirectCount = 1 } };

        TransferPerformer.KeepRetriedConnectionIdWhenReused(state, new TransferContext { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null }, attempt);

        Assert.IsNull(state.ConnectionId);
    }

    [TestMethod]
    public void KeepRetriedConnectionIdWhenReused_NoRetriedAttemptOrNoReport_LeavesConnectionId()
    {
        EngineTransferState state = NewState();
        TransferContext context = new() { Url = CurlUrl.Parse("http://h/"), Output = Stream.Null };

        TransferPerformer.KeepRetriedConnectionIdWhenReused(state, context, TransferResult.Success(0) with { Report = new TransferReport { ConnectionCount = 0 } });
        Assert.IsNull(state.ConnectionId);

        state.RetriedConnectionId = 3;
        TransferPerformer.KeepRetriedConnectionIdWhenReused(state, context, TransferResult.Success(0) with { Report = null });
        Assert.IsNull(state.ConnectionId);
    }

    [TestMethod]
    public void CreateRetryAttemptContext_StartsProgressThenCreatesTheContextAtTheOffset()
    {
        List<string> calls = [];
        TransferContext created = new() { Url = CurlUrl.Parse(First), Output = Stream.Null };

        TransferContext context = TransferPerformer.CreateRetryAttemptContext(
            () => calls.Add("progress"),
            resumeFrom =>
            {
                calls.Add($"context {resumeFrom}");
                return created;
            },
            7);

        Assert.AreSame(created, context);
        CollectionAssert.AreEqual(new[] { "progress", "context 7" }, calls);
    }

    private static RedirectFollower Follower(IProtocolHandler handler) => new(new ProtocolDispatcher([handler]));

    private static TransferResult Redirect(int status, string location) =>
        TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = status, RedirectUrl = location } };

    private static EngineTransferState NewState() => new();

    /// <summary>Stands in for curl's easy error text, naming the code it was asked for.</summary>
    private static string EasyErrorText(CurlExitCode code) => $"easy error text {(int)code}";

    /// <summary>Answers each transfer with the next scripted result and records the URLs asked for.</summary>
    private sealed class ScriptedHandler(params TransferResult[] results) : IProtocolHandler
    {
        private int next;

        public List<string> Urls { get; } = [];

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            Urls.Add(context.Url.OriginalString);
            return ValueTask.FromResult(results[next++]);
        }
    }

    /// <summary>Writes its head to the context's header stream and its body to the context's body stream.</summary>
    private sealed class WritingHandler(byte[] head, byte[] bodyBytes) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            await context.HeaderOutput!.WriteAsync(head, context.CancellationToken);
            await context.Output.WriteAsync(bodyBytes, context.CancellationToken);
            return TransferResult.Success(bodyBytes.Length);
        }
    }

    /// <summary>Stalls every transfer until its context's token is cancelled.</summary>
    private sealed class StallingHandler : IProtocolHandler
    {
        private readonly TaskCompletionSource stalled = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Stalled => stalled.Task;

        public List<TransferResult> Told { get; } = [];

        public Exception? Failure { get; init; }

        public Exception? NotificationFailure { get; init; }

        public bool Succeeds { get; init; }

        public bool IgnoresCancellation { get; init; }

        public TransferReport? CarriedReport { get; init; }

        public long BytesToReport { get; init; }

        public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult result)
        {
            Told.Add(result);
            return NotificationFailure is null ? ValueTask.CompletedTask : throw NotificationFailure;
        }

        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["http"];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            if (BytesToReport > 0)
            {
                context.Progress.ReportDownloaded(BytesToReport, null);
            }

            stalled.TrySetResult();
            if (Failure is not null)
            {
                throw Failure;
            }

            if (Succeeds)
            {
                return TransferResult.Success(0);
            }

            try
            {
                await Task.Delay(Timeout.Infinite, IgnoresCancellation ? CancellationToken.None : context.CancellationToken);
            }
            catch (OperationCanceledException cancelled) when (CarriedReport is not null)
            {
                cancelled.Data[EndPointReportingProtocolHandler.ReportDataKey] = CarriedReport;
                throw;
            }

            return TransferResult.Success(0);
        }
    }
}
