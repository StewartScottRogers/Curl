using System.Globalization;

using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Holds one transfer attempt to <c>-m</c>/<c>--max-time</c> for every scheme, as libcurl
/// 8.21.0's multi loop does (ADR-0117, Decisions 2 and 3): it takes the attempt's start as
/// <see cref="OperationStarted" /> on the injected <see cref="TimeProvider" />, and once
/// <c>-m</c> has passed on that clock it sets <see cref="HasTimedOut" /> and cancels
/// <see cref="Token" />. A timer that fires before the limit has passed on the clock is set
/// again for the time left, so a handler that checks the clock after the cancellation always
/// finds its own limit passed. The progress sink it wraps tells it whether the attempt got past
/// its connect and how many body bytes it received, which <see cref="Failure" /> reports.
/// </summary>
public sealed class MaxTimeWatchdog : IDisposable
{
    private readonly Lock gate = new();

    private readonly TimeSpan maxTime;

    private readonly TimeProvider timeProvider;

    private readonly CancellationTokenSource timedOut = new();

    private readonly ITimer timer;

    private readonly IDiagnosticLog log;

    private bool transferStarted;

    private long bytesReceived;

    private long? expectedTotal;

    private TimeSpan elapsedWhenTimedOut;

    private bool stopped;

    /// <summary>
    /// Initializes a new instance of the <see cref="MaxTimeWatchdog" /> class, taking now as
    /// <see cref="OperationStarted" /> and starting the timer for <paramref name="maxTime" />.
    /// </summary>
    /// <param name="maxTime">The <c>-m</c> limit; more than zero.</param>
    /// <param name="timeProvider">The clock the limit is measured and timed on.</param>
    /// <param name="diagnosticLog">
    /// Where the watchdog writes, component <see cref="DiagnosticLogComponents.Runner" /> (ADR-0222,
    /// BL-921): the limit armed as <c>verbose</c> and the limit passed, ending the attempt with
    /// <see cref="CurlExitCode.OperationTimedOut" />, as <c>error</c>; <see langword="null" /> for none.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxTime" /> is not positive.</exception>
    public MaxTimeWatchdog(TimeSpan maxTime, TimeProvider timeProvider, IDiagnosticLog? diagnosticLog = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxTime, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.maxTime = maxTime;
        this.timeProvider = timeProvider;
        log = diagnosticLog ?? NoDiagnosticLog.Instance;
        OperationStarted = timeProvider.GetTimestamp();
        if (log.IsEnabled(DiagnosticLogLevel.Verbose))
        {
            log.Write(DiagnosticLogLevel.Verbose, DiagnosticLogComponents.Runner, string.Create(CultureInfo.InvariantCulture, $"--max-time {(long)maxTime.TotalMilliseconds} ms armed"));
        }

        timer = timeProvider.CreateTimer(_ => CheckMaxTime(), null, AtMostLongestTimerWait(maxTime), Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Gets the longest wait a .NET timer takes, 4294967294 milliseconds (about 49.7 days). A longer
    /// <c>-m</c>, which curl's 64-bit <c>long</c> takes on Linux and macOS, arms the timer for this
    /// long and sets it again for the time left each time it fires early (CGR-039, BL-3568).
    /// </summary>
    public static TimeSpan LongestTimerWait { get; } = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>
    /// Gets the <see cref="TimeProvider" /> timestamp the attempt started at, which becomes the
    /// context's <see cref="ITransferContext.OperationStarted" />, so every limit a handler keeps
    /// counts from the same instant.
    /// </summary>
    public long OperationStarted { get; }

    /// <summary>Gets the token cancelled once <c>-m</c> has passed.</summary>
    public CancellationToken Token => timedOut.Token;

    /// <summary>Gets a value indicating whether <c>-m</c> passed before the watchdog was stopped.</summary>
    public bool HasTimedOut { get; private set; }

    /// <summary>
    /// Gets the failure curl 8.21.0 ends a timed-out attempt with, exit 28 carrying the body bytes
    /// received: <c>Operation timed out after N milliseconds with M bytes received</c> (or
    /// <c>with M out of T bytes received</c> when the last report carried an expected size) once
    /// the handler reported the transfer started, and <c>Connection timed out after N
    /// milliseconds</c> before that, N counted from <see cref="OperationStarted" /> to the moment
    /// the limit was found passed (measured 2026-09-28, BL-511 Notes).
    /// </summary>
    public TransferResult Failure
    {
        get
        {
            lock (gate)
            {
                long milliseconds = (long)elapsedWhenTimedOut.TotalMilliseconds;
                return TransferResult.Failure(
                    CurlExitCode.OperationTimedOut,
                    transferStarted ? OperationTimedOutMessage(milliseconds) : ConnectionTimedOutMessage(milliseconds),
                    bytesReceived);
            }
        }
    }

    /// <summary>
    /// Gets the failure of an attempt <paramref name="cancelled" /> ended: <see cref="Failure" />, or curl 8.24.0's
    /// <c>Resolving timed out after N milliseconds</c> when the cancellation reached the attempt's connect while it
    /// was resolving a host name (<see cref="ConnectCancellationKeys.ArrivedWhileResolving" />, BL-7548).
    /// </summary>
    /// <param name="cancelled">What <see cref="Token" />'s cancellation made the attempt throw.</param>
    /// <returns>The failure.</returns>
    public TransferResult FailureOf(OperationCanceledException cancelled)
    {
        ArgumentNullException.ThrowIfNull(cancelled);
        TransferResult failure = Failure;
        return cancelled.Data[ConnectCancellationKeys.ArrivedWhileResolving] is true && !transferStarted
            ? TransferResult.Failure(
                CurlExitCode.OperationTimedOut,
                string.Create(CultureInfo.InvariantCulture, $"Resolving timed out after {(long)elapsedWhenTimedOut.TotalMilliseconds} milliseconds"),
                failure.BytesTransferred)
            : failure;
    }

    /// <summary>
    /// Starts a watchdog for curl's <c>-m</c> as given on the command line: none, like
    /// <c>-m 0</c>, watches nothing.
    /// </summary>
    /// <param name="maxTime">The <c>-m</c> value, or <see langword="null" /> when not given.</param>
    /// <param name="timeProvider">The clock the limit is measured and timed on.</param>
    /// <param name="diagnosticLog">Where the watchdog writes; <see langword="null" /> for none.</param>
    /// <returns>The started watchdog, or <see langword="null" /> when there is no limit.</returns>
    public static MaxTimeWatchdog? StartFromCommandLine(TimeSpan? maxTime, TimeProvider timeProvider, IDiagnosticLog? diagnosticLog = null) =>
        maxTime is { } limit && limit > TimeSpan.Zero ? new MaxTimeWatchdog(limit, timeProvider, diagnosticLog) : null;

    /// <summary>
    /// Wraps a transfer's progress sink so the watchdog learns whether the transfer got past its
    /// connect and how many body bytes it received; every report still reaches
    /// <paramref name="progress" />.
    /// </summary>
    /// <param name="progress">The attempt's progress sink.</param>
    /// <returns>The watching sink.</returns>
    public ITransferProgress WatchProgress(ITransferProgress progress) => new ReceivedWatchingProgress(progress, this);

    /// <summary>
    /// Gets how long an attempt has to end once <c>-m</c> has cancelled it: longer than the two seconds a mail handler waits
    /// for its end-of-session reply (BL-7058), so that handler keeps its own result (STD-580, BL-7496).
    /// </summary>
    public static TimeSpan EndingLimit { get; } = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Gets the clock <see cref="EndingLimit" /> runs on: the system's, whatever clock the transfer runs on, as it
    /// bounds how long code is really stuck; a test sets it.
    /// </summary>
    public TimeProvider EndingClock { get; init; } = TimeProvider.System;

    /// <summary>
    /// Waits for an attempt to end, and no longer than <see cref="EndingLimit" /> past <c>-m</c>, so <c>-m</c> ends the
    /// transfer even when the attempt is stuck in something its cancellation does not reach (BL-7156, ADR-1807). An
    /// attempt given up on is left running; its result is lost.
    /// </summary>
    /// <param name="attempt">The running attempt.</param>
    /// <returns>The attempt's result.</returns>
    /// <exception cref="OperationCanceledException">The attempt had not ended by then.</exception>
    public async Task<TransferResult> WaitForAttemptAsync(Task<TransferResult> attempt)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        TaskCompletionSource cancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (Token.UnsafeRegister(static source => ((TaskCompletionSource)source!).TrySetResult(), cancelled).ConfigureAwait(false))
        {
            await Task.WhenAny(attempt, cancelled.Task).ConfigureAwait(false);
        }

        await ((Task)attempt).WaitAsync(EndingLimit, EndingClock).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return attempt.IsCompleted ? await attempt.ConfigureAwait(false) : throw new OperationCanceledException(Token);
    }

    /// <summary>
    /// Stops the timer. <see cref="Token" />'s source is not disposed, for the reason
    /// <see cref="LowSpeedWatchdog.Dispose" /> gives.
    /// </summary>
    public void Dispose()
    {
        timer.Dispose();
        lock (gate)
        {
            stopped = true;
        }
    }

    private static TimeSpan AtMostLongestTimerWait(TimeSpan wait) =>
        wait < LongestTimerWait ? wait : LongestTimerWait;

    private void CheckMaxTime()
    {
        if (HasJustTimedOut())
        {
            LogTimedOut();
            timedOut.Cancel();
        }
    }

    private void LogTimedOut()
    {
        if (log.IsEnabled(DiagnosticLogLevel.Error))
        {
            log.Write(DiagnosticLogLevel.Error, DiagnosticLogComponents.Runner, string.Create(
                CultureInfo.InvariantCulture,
                $"--max-time {(long)maxTime.TotalMilliseconds} ms passed after {(long)elapsedWhenTimedOut.TotalMilliseconds} ms; the attempt ends with exit {(int)CurlExitCode.OperationTimedOut} ({CurlExitCode.OperationTimedOut})"));
        }
    }

    private bool HasJustTimedOut()
    {
        lock (gate)
        {
            if (stopped || HasTimedOut)
            {
                return false;
            }

            TimeSpan elapsed = timeProvider.GetElapsedTime(OperationStarted);
            if (elapsed < maxTime)
            {
                timer.Change(AtMostLongestTimerWait(maxTime - elapsed), Timeout.InfiniteTimeSpan);
                return false;
            }

            elapsedWhenTimedOut = elapsed;
            HasTimedOut = true;
            return true;
        }
    }

    private string OperationTimedOutMessage(long milliseconds) =>
        expectedTotal is { } total
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Operation timed out after {milliseconds} milliseconds with {bytesReceived} out of {total} bytes received")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Operation timed out after {milliseconds} milliseconds with {bytesReceived} bytes received");

    private static string ConnectionTimedOutMessage(long milliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection timed out after {milliseconds} milliseconds");

    /// <summary>Passes every report through and keeps whether the transfer started and what it received.</summary>
    private sealed class ReceivedWatchingProgress(ITransferProgress inner, MaxTimeWatchdog watchdog) : ITransferProgress
    {
        public void ReportTransferStarted()
        {
            lock (watchdog.gate)
            {
                watchdog.transferStarted = true;
            }

            inner.ReportTransferStarted();
        }

        public void ReportRequestRetried()
        {
            MarkTransferStarted();
            inner.ReportRequestRetried();
        }

        public void ReportRequestResentOnFreshConnection()
        {
            MarkTransferStarted();
            inner.ReportRequestResentOnFreshConnection();
        }

        private void MarkTransferStarted()
        {
            lock (watchdog.gate)
            {
                watchdog.transferStarted = true;
            }
        }

        // A size only announced is not named in the message: curl 8.24.0 says "0 bytes received" until the download it
        // belongs to has started, which ReportDownloaded tells (BL-7522).
        public void ReportDownloadSizeKnown(long expectedTotal) => inner.ReportDownloadSizeKnown(expectedTotal);

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal)
        {
            lock (watchdog.gate)
            {
                watchdog.bytesReceived = bytesSoFar;
                watchdog.expectedTotal = expectedTotal;
            }

            inner.ReportDownloaded(bytesSoFar, expectedTotal);
        }

        public void ReportUploaded(long bytesSoFar, long? expectedTotal) => inner.ReportUploaded(bytesSoFar, expectedTotal);

        public void ReportCountersReset() => inner.ReportCountersReset();

        public void ReportTransferDone() => inner.ReportTransferDone();

        public void ReportControlPhaseBegan() => inner.ReportControlPhaseBegan();

        public void ReportDataPhaseBegan() => inner.ReportDataPhaseBegan();
    }
}
