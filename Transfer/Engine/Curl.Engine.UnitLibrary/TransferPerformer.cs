using System.Collections.Frozen;
using System.Globalization;
using Curl.Api.Options.Behaviour;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Performs one attempt of a transfer, following its redirects under the <c>-Y</c>/<c>-y</c> and
/// <c>-m</c> watchdogs - what libcurl does inside one <c>curl_easy_perform</c> - and numbers the
/// run's transfers and connections, as libcurl gives each its <c>%{xfer_id}</c> and
/// <c>%{conn_id}</c>. The <c>--retry</c> loop around it stays in <c>CurlCommandRunner</c>,
/// as retrying is the curl tool's work (<c>tool_operate.c</c>), not libcurl's (ADR-0506, BL-2282).
/// </summary>
/// <param name="timeProvider">The clock the watchdogs and the serial attempt start are read on.</param>
/// <param name="easyErrorText">
/// Curl's easy error text for each exit code, which the known-hosts and cookie-line failures carry:
/// <c>CurlEasyErrorText.Of</c> in production, which lives in <c>Hosts/Libcurl/Libcurl/Misc/ErrorText</c> and
/// which <c>Curl.Console</c> passes in (BL-2291, BL-2450).
/// </param>
internal sealed partial class TransferPerformer(TimeProvider timeProvider, Func<CurlExitCode, string> easyErrorText)
{
    /// <summary>The key a cancelled transfer's closing <c>-v</c> line is read from, spelled as <c>FtpSession</c> spells it (BL-6053).</summary>
    private const string CancelledClosingLineDataKey = "Curl.Engine.ClosingConnectionLine";

    /// <summary>The key a handler puts on a cancellation the reply head bytes it held unreported under.</summary>
    internal const string HeadBytesHeldAtTimeoutDataKey = "Curl.Engine.HeadBytesHeldAtTimeout";

    /// <summary>The key a handler puts on a cancellation the <c>-v</c> line that follows those bytes under.</summary>
    internal const string HeadInfoLineAtTimeoutDataKey = "Curl.Engine.HeadInfoLineAtTimeout";

    private static readonly string[] NeverSpeedCheckedPrefixes = ["telnet:", "mqtt:", "mqtts:"];

    private static readonly FrozenSet<string> SchemesReportingTransferStart = new[]
    {
        "dict", "ftp", "ftps", "gopher", "gophers", "http", "https", "imap", "imaps", "ldap", "ldaps", "pop3", "pop3s", "rtsp", "scp",
        "sftp", "smtp", "smtps", "ws", "wss",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The <c>%{conn_id}</c> the next transfer that connects takes, counted per run from zero.</summary>
    private long nextConnectionId;

    /// <summary>
    /// The <c>%{xfer_id}</c> the next transfer takes, counted per run from zero, one for every URL
    /// a glob expands to.
    /// </summary>
    private long nextTransferId;

    /// <summary>Gets the <c>%{xfer_id}</c> the next transfer will take, without taking it.</summary>
    internal long NextTransferId => nextTransferId;

    /// <summary>
    /// Gets when the run's last serial transfer started - its last <c>--retry</c> attempt's start, set by
    /// <see cref="RecordSerialAttemptStart" /> - as a <see cref="TimeProvider.GetTimestamp" />, which
    /// <c>--rate</c> measures from; <see langword="null" /> before the first.
    /// </summary>
    internal long? SerialTransferStart { get; private set; }

    /// <summary>
    /// Gives the performer a runner was made with, or, when it was given none, a new one on the
    /// runner's clock (the system's when it was given none either).
    /// </summary>
    /// <param name="performer">The performer the runner was given, or <see langword="null" />.</param>
    /// <param name="timeProvider">The clock the runner was given, or <see langword="null" />.</param>
    /// <param name="easyErrorText">Curl's easy error text for each exit code, for a new performer.</param>
    /// <returns>The performer the runner uses.</returns>
    internal static TransferPerformer GivenOrOnClock(TransferPerformer? performer, TimeProvider? timeProvider, Func<CurlExitCode, string> easyErrorText) =>
        performer ?? new TransferPerformer(timeProvider ?? TimeProvider.System, easyErrorText);

    /// <summary>Gives a performer on the same clock and error text whose <c>%{xfer_id}</c> and <c>%{conn_id}</c> count from 0, as a new libcurl easy or multi handle's do (CGR-247).</summary>
    /// <returns>The new performer.</returns>
    internal TransferPerformer StartingAtZero() => new(timeProvider, easyErrorText);

    /// <summary>Takes the next <c>%{xfer_id}</c>.</summary>
    /// <returns>The transfer's number.</returns>
    internal long TakeTransferId() => nextTransferId++;

    /// <summary>
    /// Gives back <paramref name="transferId"/> when it is still the last one taken, so the next transfer takes it:
    /// curl 8.22.0 counts no <c>%{xfer_id}</c> for a transfer it skips for its <c>--etag-save</c> file (BL-6144).
    /// </summary>
    /// <param name="transferId">The skipped transfer's number.</param>
    internal void ReturnTransferId(long transferId)
    {
        if (transferId == nextTransferId - 1)
        {
            nextTransferId = transferId;
        }
    }

    /// <summary>Takes the next <c>%{conn_id}</c>.</summary>
    /// <returns>The connection's number.</returns>
    internal long TakeConnectionId() => nextConnectionId++;

    /// <summary>
    /// Gets or sets what gives the transfer running in the calling flow its <c>%{conn_id}</c> when it
    /// holds none, which the curl tool's runner sets; it does nothing by default.
    /// </summary>
    internal Action NumberRunningTransfer { get; set; } = static () => { };

    /// <summary>
    /// Takes the next <c>%{conn_id}</c> for a connection the running transfer's own needs, a
    /// <c>--doh-url</c> one, once that transfer holds its number (<see cref="NumberRunningTransfer" />):
    /// curl numbers a connection before it resolves its host (ADR-1463).
    /// </summary>
    /// <returns>The sub-transfer connection's number.</returns>
    internal long TakeSubTransferConnectionId()
    {
        NumberRunningTransfer();
        return TakeConnectionId();
    }

    /// <summary>
    /// Moves <see cref="SerialTransferStart" /> to now as a serial transfer's attempt starts, after any
    /// <c>--retry</c> wait, so <c>--rate</c> measures from the last attempt's start, as curl 8.21.0's
    /// <c>serial_transfers</c> resets its start on every retry: 503 then 200 with <c>--retry-delay 1</c> and
    /// 300 ms answers printed <c>Note: Transfer took 315 ms</c> (measured 2026-10-02, BL-971 Notes). Under
    /// <c>-Z</c>, where <c>--rate</c> waits for nothing, it is left alone.
    /// </summary>
    /// <param name="runsInParallel">Whether the run is a <c>-Z</c> one.</param>
    internal void RecordSerialAttemptStart(bool runsInParallel)
    {
        if (!runsInParallel)
        {
            SerialTransferStart = timeProvider.GetTimestamp();
        }
    }

    /// <summary>
    /// Numbers the attempt <c>--retry</c> is about to run as a transfer of its own, as curl 8.21.0
    /// does: it takes the next <c>%{xfer_id}</c>, and the retried attempt keeps the <c>%{conn_id}</c>
    /// it connected with, so the next attempt takes a new one unless it reuses that connection
    /// (<see cref="KeepRetriedConnectionIdWhenReused" />). Against 503, 503, 200 on connections the
    /// server closed, curl printed <c>xfer_id</c> 2 and <c>conn_id</c> 2 (measured 2026-09-29, BL-799 Notes).
    /// An attempt that never got as far as a connection takes no <c>%{conn_id}</c> (measured, curl 8.24.0, STD-640, BL-7502).
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <param name="retriedUsedAConnection">Whether the attempt retried got as far as a connection of its own.</param>
    internal void TakeNextAttemptIds(EngineTransferState state, bool retriedUsedAConnection)
    {
        state.RetriedConnectionId = retriedUsedAConnection ? state.ConnectionId ?? nextConnectionId++ : null;
        state.ConnectionId = null;
        state.RetryTransferId = nextTransferId++;
    }

    /// <summary>
    /// Gives a <c>--retry</c> attempt that reused the retried attempt's connection that attempt's
    /// <c>%{conn_id}</c>, as curl 8.21.0 printed <c>conn_id</c> 0 after three attempts over one
    /// kept-alive connection (measured 2026-09-29, BL-799 Notes). Only an <c>http</c> or
    /// <c>https</c> attempt says whether it opened a connection (<see cref="TransferReport.ConnectionCount" />);
    /// any other is taken to have opened one.
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <param name="context">The attempt's context.</param>
    /// <param name="attempt">The attempt's result.</param>
    internal static void KeepRetriedConnectionIdWhenReused(EngineTransferState state, TransferContext context, TransferResult attempt)
    {
        if (state.RetriedConnectionId is { } retriedConnectionId && ReportsNoConnectionOpened(context, attempt))
        {
            state.ConnectionId = retriedConnectionId;
        }
    }

    /// <summary>
    /// Creates the context of an attempt <c>--retry</c> runs again, on fresh progress started now,
    /// once the retry wait is over, so its meter counts from the attempt's start as curl 8.21.0's
    /// does: after a one-second wait curl drew no <c>00:01</c> status line for a 6-byte body,
    /// which progress started before the wait did (measured 2026-10-09, BL-1849 Notes).
    /// </summary>
    /// <param name="startProgress">Starts the attempt's fresh progress.</param>
    /// <param name="createAttemptContext">Creates an attempt's context on the transfer's current progress.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset the attempt resumes from, or <see langword="null" />.</param>
    /// <returns>The attempt's context.</returns>
    internal static TransferContext CreateRetryAttemptContext(
        Action startProgress,
        Func<long?, TransferContext> createAttemptContext,
        long? resumeFrom)
    {
        startProgress();

        return createAttemptContext(resumeFrom);
    }

    /// <summary>
    /// Starts the <c>-Y</c>/<c>-y</c> watchdog for the attempt whose context is being created, on
    /// the performer's clock, and keeps it on <paramref name="state" /> for
    /// <see cref="FollowWatchingSpeedAsync" />, watching for <see cref="EasyTransferOptions.LowSpeedTime" />
    /// below <see cref="EasyTransferOptions.LowSpeedLimit" /> (<c>-Y</c> alone gives 30 seconds and <c>-y</c>
    /// alone 1 byte per second, as curl 8.21.0 does, measured 2026-09-27, BL-400 Notes). A <c>telnet</c> or
    /// <c>mqtt</c>/<c>mqtts</c> URL is never watched: curl runs the whole session without checking its speed
    /// (curl 8.24.0, STD-576, STD-578).
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <param name="transfer">The transfer's options, whose low-speed limit and time are <c>-Y</c> and <c>-y</c>.</param>
    /// <param name="url">The transfer's URL as given.</param>
    /// <param name="diagnosticLog">Where the watchdog writes.</param>
    /// <returns>The started watchdog, or <see langword="null" /> when the limit or the time is zero or the URL is a <c>telnet</c> one, so the speed is not watched; so for a <c>telnet</c> or <c>mqtt</c> one.</returns>
    internal LowSpeedWatchdog? StartLowSpeedWatchdog(EngineTransferState state, EasyTransferOptions transfer, string? url, IDiagnosticLog diagnosticLog) =>
        state.AttemptLowSpeedWatchdog = IsNeverSpeedChecked(url)
            ? null
            : LowSpeedWatchdog.StartFromCommandLine(
                transfer.LowSpeedLimit, (long)transfer.LowSpeedTime.TotalSeconds, timeProvider, diagnosticLog);

    private static bool IsNeverSpeedChecked(string? url) =>
        NeverSpeedCheckedPrefixes.Any(prefix => url.AsSpan().StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Keeps <paramref name="watchdog" /> from measuring until the attempt's handler reports the transfer started,
    /// as curl 8.24.0 checks no speed while it connects: not through a SOCKS or <c>CONNECT</c> handshake, a TLS one or
    /// an FTP login (measured, BL-7220, ADR-1947). Only for a URL whose handler reports that start: one of
    /// curl's own protocols that connects, or a URL with no scheme, which is guessed to be one of them. Any other
    /// URL is measured from the attempt's start.
    /// </summary>
    /// <param name="watchdog">The attempt's watchdog, or <see langword="null" /> for none.</param>
    /// <param name="url">The transfer's URL as given.</param>
    internal static void HoldSpeedCheckUntilTransferStarts(LowSpeedWatchdog? watchdog, string? url)
    {
        if (ReportsItsTransferStart(url))
        {
            watchdog?.PauseForControlPhase();
        }
    }

    private static bool ReportsItsTransferStart(string? url)
    {
        var schemeEnd = url?.IndexOf("://", StringComparison.Ordinal) ?? -1;
        return schemeEnd < 0 || SchemesReportingTransferStart.Contains(url![..schemeEnd]);
    }

    /// <summary>
    /// Starts the <c>-m</c> watchdog for the attempt whose context is being created, on the
    /// performer's clock, and keeps it on <paramref name="state" /> for
    /// <see cref="FollowWatchingSpeedAsync" /> (ADR-0117): each <c>--retry</c> attempt gets a fresh
    /// <c>-m</c>, as in curl 8.21.0.
    /// </summary>
    /// <param name="state">The running transfer.</param>
    /// <param name="transfer">The transfer's options, whose <see cref="EasyTransferOptions.Timeout" /> is <c>-m</c>, zero when not given.</param>
    /// <param name="diagnosticLog">Where the watchdog writes.</param>
    /// <returns>The started watchdog, or <see langword="null" /> without a positive <c>-m</c>.</returns>
    internal MaxTimeWatchdog? StartMaxTimeWatchdog(EngineTransferState state, EasyTransferOptions transfer, IDiagnosticLog diagnosticLog) =>
        state.AttemptMaxTimeWatchdog = MaxTimeWatchdog.StartFromCommandLine(transfer.Timeout, timeProvider, diagnosticLog);

    /// <summary>
    /// Performs one attempt through <paramref name="follower" /> under the <c>-Y</c>/<c>-y</c> and
    /// <c>-m</c> watchdogs its context was created with, stopping both when the attempt ends. An
    /// attempt either watchdog cancelled ends with that watchdog's exit 28 failure, which
    /// <c>--retry</c> counts as transient; one still running <see cref="MaxTimeWatchdog.EndingLimit" /> after
    /// <c>-m</c> cancelled it is given up on with the same failure (BL-7156, ADR-1807).
    /// </summary>
    /// <param name="state">The running transfer, holding the attempt's watchdogs.</param>
    /// <param name="follower">Performs the attempt, following redirects under <c>-L</c>.</param>
    /// <param name="context">The attempt's context.</param>
    /// <param name="redirectPolicy">The <c>-L</c> policy.</param>
    /// <param name="endsAsAbortedByCallback">Tells whether the caller answers an exception from a hop as <c>CURLE_ABORTED_BY_CALLBACK</c>, as it does for a read callback's abort that surfaces as an <see cref="IOException" />; <see langword="null" /> for none (BL-5173).</param>
    /// <returns>The attempt's result, or a watchdog's failure.</returns>
    internal static async Task<TransferResult> FollowWatchingSpeedAsync(
        EngineTransferState state,
        RedirectFollower follower,
        TransferContext context,
        RedirectPolicy redirectPolicy,
        Func<Exception, bool>? endsAsAbortedByCallback = null)
    {
        using LowSpeedWatchdog? watchdog = state.AttemptLowSpeedWatchdog;
        using MaxTimeWatchdog? maxTimeWatchdog = state.AttemptMaxTimeWatchdog;
        state.AttemptLowSpeedWatchdog = null;
        state.AttemptMaxTimeWatchdog = null;
        TransferResult result = null!;
        Exception? hopFailure = null;
        try
        {
            Task<TransferResult> attempt = follower.FollowWithoutNotifyingAsync(context, redirectPolicy).AsTask();
            result = await (maxTimeWatchdog?.WaitForAttemptAsync(attempt) ?? attempt).ConfigureAwait(false);
        }
        catch (OperationCanceledException cancelled) when (HasStoppedTheTransfer(watchdog))
        {
            return await FinishedByWatchdogAsync(follower, context, cancelled, watchdog!.Failure).ConfigureAwait(false);
        }
        catch (OperationCanceledException cancelled) when (HasStoppedTheTransfer(maxTimeWatchdog))
        {
            return await FinishedByWatchdogAsync(follower, context, cancelled, maxTimeWatchdog!.FailureOf(cancelled)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            hopFailure = exception;
        }

        if (hopFailure is not null)
        {
            await TellChainFinishedByExceptionAsync(follower, context, hopFailure, endsAsAbortedByCallback).ConfigureAwait(false);
        }

        // Awaiting a faulted task rethrows the hop's exception with its own stack trace kept.
        result = await (hopFailure is null ? Task.FromResult(result) : Task.FromException<TransferResult>(hopFailure)).ConfigureAwait(false);
        await follower.NotifyChainFinishedAsync(context, result).ConfigureAwait(false);
        return result;
    }

    // A watchdog's failure with the report of the connection the cancelled transfer had made, so -w still knows its times and end points (BL-5491).
    private static TransferResult WithReportOf(OperationCanceledException cancelled, TransferResult failure) =>
        EndPointReportingProtocolHandler.ReportCarriedBy(cancelled) is { } report
            ? failure with { Report = report with { DownloadSize = failure.BytesTransferred, Timings = WithFirstByte(report.Timings, failure.BytesTransferred) } }
            : failure;

    // A receive the watchdog ended after bytes came has a first byte: it was read before the transfer ended (BL-5843).
    private static TransferTimings? WithFirstByte(TransferTimings? timings, long received) =>
        timings is { FirstByteReceived: null } && received > 0
            ? timings with { FirstByteReceived = timings.Completed }
            : timings;

    private static bool HasStoppedTheTransfer(LowSpeedWatchdog? watchdog) => watchdog is { IsTooSlow: true };

    private static bool HasStoppedTheTransfer(MaxTimeWatchdog? watchdog) => watchdog is { HasTimedOut: true };

    /// <summary>
    /// Tells the transfer's handler that the abort token or an exception from a hop ended it with no result (BL-5170):
    /// the exit code the transfer then ends with (BL-5173): exit 42 (<c>AbortedByCallback</c>) when the transfer's own
    /// token is cancelled (the abort token) or the caller says it answers the exception as an abort
    /// (<paramref name="endsAsAbortedByCallback" />, a read callback's abort that escaped as an <see cref="IOException" />),
    /// exit 2 (<c>FailedInit</c>) for any other exception, including an <see cref="OperationCanceledException" /> the
    /// transfer's token did not cause (an internal timeout). The caller then rethrows the hop's exception with its own
    /// stack trace; one the notification itself throws is dropped so the hop's is the one that leaves.
    /// </summary>
    private static async Task TellChainFinishedByExceptionAsync(
        RedirectFollower follower,
        TransferContext context,
        Exception exception,
        Func<Exception, bool>? endsAsAbortedByCallback)
    {
        bool aborted = (exception is OperationCanceledException && context.CancellationToken.IsCancellationRequested)
            || endsAsAbortedByCallback?.Invoke(exception) == true;
        TransferResult failure = TransferResult.Failure(
            aborted ? CurlExitCode.AbortedByCallback : CurlExitCode.FailedInit,
            exception.Message);
        try
        {
            await follower.NotifyChainFinishedAsync(context, failure).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // The hop's exception is the failure; the handler's own is secondary.
        }
    }

    /// <summary>
    /// Ends a transfer a watchdog cancelled: writes the closing <c>-v</c> lines the cancellation asks for, then
    /// tells the transfer's handler that the watchdog's exit 28 ended it, which the follower could not, as the
    /// cancellation left it before any result existed (BL-5165).
    /// </summary>
    private static async Task<TransferResult> FinishedByWatchdogAsync(RedirectFollower follower, TransferContext context, OperationCanceledException cancelled, TransferResult failure)
    {
        ReportClosingLines(context.Events, cancelled, failure.ErrorMessage!);
        TransferResult reported = WithReportOf(cancelled, failure);
        await follower.NotifyChainFinishedAsync(context, reported).ConfigureAwait(false);
        return reported;
    }

    // A handler that names its connection's closing line gets curl's two: the failure's text, as failf echoes it, then that
    // line (BL-6053). Reply head bytes it still held come between them, as curl 8.24.0 writes them out on the way (BL-7109).
    private static void ReportClosingLines(ITransferEvents events, OperationCanceledException cancelled, string message)
    {
        if (ClosingLineOf(cancelled) is { } closingLine)
        {
            events.ReportInfo(message);
            ReportHeldHeadBytes(events, cancelled);
            ReportHeldHeadInfoLine(events, cancelled);
            events.ReportInfo(closingLine);
        }
    }

    // The closing line the handler named, else the one of a connect the watchdog ended before the connector's own limit
    // did: the connector counts -m from the connect's start, so the watchdog is first whenever the transfer did
    // something before it (BL-7548). Such a connect takes its connection number here, as nothing else reports it.
    private static string? ClosingLineOf(OperationCanceledException cancelled)
    {
        if (cancelled.Data[CancelledClosingLineDataKey] is string named)
        {
            return named;
        }

        return cancelled.Data[ConnectCancellationKeys.ConnectionNumberTaker] is Func<long> takeNumber
            ? string.Create(CultureInfo.InvariantCulture, $"closing connection #{takeNumber()}")
            : null;
    }

    private static void ReportHeldHeadBytes(ITransferEvents events, OperationCanceledException cancelled)
    {
        if (cancelled.Data[HeadBytesHeldAtTimeoutDataKey] is byte[] { Length: > 0 } held)
        {
            events.ReportResponseHeader(held);
        }
    }

    private static void ReportHeldHeadInfoLine(ITransferEvents events, OperationCanceledException cancelled)
    {
        if (cancelled.Data[HeadInfoLineAtTimeoutDataKey] is string line)
        {
            events.ReportInfo(line);
        }
    }

    /// <summary>
    /// Tells whether an attempt sent its request on a connection it did not open: an <c>http</c> or <c>https</c> one
    /// whose report counts no connection but a request. One that failed to connect, at once or after a redirect, takes a
    /// <c>%{conn_id}</c> of its own (measured on curl 8.24.0, BL-7502).
    /// </summary>
    /// <param name="context">The attempt's context.</param>
    /// <param name="attempt">The attempt's result.</param>
    /// <returns><see langword="true" /> when the attempt reused a connection.</returns>
    private static bool ReportsNoConnectionOpened(TransferContext context, TransferResult attempt) =>
        IsHttpOrHttps(context.Url) && attempt.ExitCode != CurlExitCode.CouldntConnect && attempt.Report is { ConnectionCount: 0, RequestSize: > 0 };

    private static bool IsHttpOrHttps(CurlUrl url) => url.Scheme is "http" or "https";
}
