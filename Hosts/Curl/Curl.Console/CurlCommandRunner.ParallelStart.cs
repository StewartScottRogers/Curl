using System.Globalization;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyMimeBody = Curl.Api.Options.Http.EasyMimeBody;

namespace Curl.Console;

// -Z: starting a transfer, in a free slot, and deferring the report of an early failure.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Starts one transfer of a <c>-Z</c> run as <see cref="StartNowInParallelAsync" /> does, unless it is
    /// one of the run's first batch, which <see cref="SetUpEtagFilesAndHoldInFirstBatchAsync" /> holds until
    /// the batch is set up (CGR-170, BL-3699).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>
    /// <see langword="true" /> when a result that ends the run without <c>--fail-early</c> has stopped
    /// every further start, or the transfer is the last one reported after a <c>--fail-early</c> failure
    /// (<see cref="DeferReportOfEarlyFailure" />).
    /// </returns>
    private Task<bool> StartInParallelAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer)
    {
        StandardOutputFailureDeferringStream transferStandardOutput = new(standardOutput);
        RunningTransferState state = NewRunningTransferState(run.AbortToken, transferStandardOutput, writeGate.Guard(transferStandardOutput));

        return run.HoldsFirstBatch
            ? SetUpEtagFilesAndHoldInFirstBatchAsync(run, dispatch, options, transfer, state)
            : SetUpHeaderFileAndStartNowInParallelAsync(run, dispatch, options, transfer, state);
    }

    /// <summary>
    /// Sets up the <c>-D</c> file of a transfer past a <c>-Z</c> run's first batch
    /// (<see cref="TruncateHeaderFileAtLaterSetUpAsync" />), then starts it as <see cref="StartNowInParallelAsync" /> does.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="StartInParallelAsync" />.</returns>
    private async Task<bool> SetUpHeaderFileAndStartNowInParallelAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        await TruncateHeaderFileAtLaterSetUpAsync(options, transfer, state).ConfigureAwait(false);
        return await StartNowInParallelAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);
    }

    private static bool ReadsStandardInput(EasyMimeBody mimePost) =>
        MultipartFormPartMapping.FromMimeBody(mimePost).Any(part => part.ReadsStandardInput);

    /// <summary>
    /// Starts one transfer of a <c>-Z</c> run once fewer than <c>--parallel-max</c> are running, without
    /// waiting for it to end (ADR-0127, decision 1). One an early failure keeps from starting
    /// (<see cref="IsKeptFromStartingByEarlyFailure" />) has its report left for the end of the run. Its ETag files are set up before
    /// the wait (<see cref="SkipsAtEtagSetupAheadOfSlotAsync" />), and the transfer added before it is performed
    /// only then (<see cref="PerformPermissionOf" />).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="StartInParallelAsync" />.</returns>
    private async Task<bool> StartNowInParallelAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (await SkipsAtEtagSetupAheadOfSlotAsync(run, dispatch, options, transfer, state).ConfigureAwait(false))
        {
            return state.EtagDirectoryCouldNotBeMade;
        }

        await WaitForSlotAsync(run).ConfigureAwait(false);
        return await StartInFreeSlotAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);
    }

    /// <summary>
    /// Lets the transfer added before be performed, then waits until fewer than <c>--parallel-max</c> transfers are
    /// running, noting when a new batch of added transfers begins.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <returns>A task that completes when a transfer may start.</returns>
    private async Task WaitForSlotAsync(ParallelRun run)
    {
        run.Queue.ReleaseAddedTransfer();
        Task slotFree = run.WaitForFreeSlotAsync();
        bool beginsABatch = !slotFree.IsCompleted || !run.Queue.HasStartedAny;
        await slotFree.ConfigureAwait(false);
        if (beginsABatch)
        {
            run.Queue.BatchAddedTimestamp = timeProvider.GetTimestamp();
        }
    }

    /// <summary>
    /// Sets up a transfer's ETag files (<see cref="SkipsAtEtagSetupAsync" />) before it waits for a slot, unless
    /// the run has ended or failed early. curl 8.22.0 sets a transfer up as soon as it has added the one before
    /// it, so past the first batch an <c>--etag-save</c> warning comes before the failure lines of the transfers
    /// then running (measured 2026-11-29 on Windows, BL-6166 Notes).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">The option group's dispatch.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns><see langword="true" /> when the transfer is skipped.</returns>
    private async Task<bool> SkipsAtEtagSetupAheadOfSlotAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state) =>
        run is { HasEnded: false, HasFailedEarly: false }
        && await SkipsAtEtagSetupAsync(dispatch, options, transfer, state).ConfigureAwait(false);

    /// <summary>
    /// Starts one transfer of a <c>-Z</c> run in the slot it waited for, unless the run has ended or an early
    /// failure keeps it from starting (<see cref="IsKeptFromStartingByEarlyFailure" />). curl 8.22.0 runs a
    /// whole <c>telnet</c> session inside one call of its <c>-Z</c> loop, so for a
    /// <c>telnet</c> transfer this completes, and later transfers start, only once the session has ended
    /// (STD-183, BL-6017, ADR-1420). A session that fails fatally is noted on the run
    /// (<see cref="ParallelRun.NoteFatalSessionFailure" />, BL-6035).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="StartInParallelAsync" />.</returns>
    private async Task<bool> StartInFreeSlotAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (run.HasEnded)
        {
            return true;
        }

        bool isPastParallelMax = run.CountStartAndTellWhetherPastParallelMax();
        if (IsKeptFromStartingByEarlyFailure(run, options, isPastParallelMax))
        {
            return DeferReportOfEarlyFailure(run, dispatch, options, transfer, state);
        }

        state.ParallelProgress = run.ProgressMeter?.AddTransfer();

        LogParallelScheduler("started", transfer);
        bool isTelnet = UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol).StartsWith("telnet:", StringComparison.OrdinalIgnoreCase);
        Task mayPerform = PerformPermissionOf(run, options, state, isTelnet);
        Task<TransferResult> running = TransferInParallelAsync(run, dispatch, options, transfer, state, mayPerform);
        run.Queue.Add(running);

        if (isTelnet
            && await running.ConfigureAwait(false) is var session
            && IsFatalFailure(session))
        {
            run.NoteFatalSessionFailure(session);
        }

        return false;
    }

    /// <summary>
    /// Tells when a transfer about to be added may be performed: at once, unless its option group or a later one
    /// has <c>--etag-save</c>, whose warning for the next transfer must come before anything this one reports,
    /// however fast it ends, or a later group dumps headers to a file, which setting up that group's first transfer
    /// truncates (<see cref="TruncateHeaderFileAtLaterSetUpAsync" />) before this one has written its head, as curl
    /// 8.23.0 sets the next transfer up as it adds this one (BL-6248); then once the next is set up
    /// (<see cref="ParallelTransferQueue.HoldAddedTransfer" />).
    /// A transfer held so also reports only in its turn (<see cref="ParallelTransferQueue.WaitForReportTurnAsync" />),
    /// so that transfers ending while a later one is set up do not report ahead of its warning.
    /// A <c>telnet</c> session, which the start itself waits for, is never held.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="isTelnet">Whether the transfer is a <c>telnet</c> session.</param>
    /// <returns>A task that completes when the transfer may be performed.</returns>
    private static Task PerformPermissionOf(ParallelRun run, CommandLineOptions options, RunningTransferState state, bool isTelnet) =>
        isTelnet ? Task.CompletedTask
        : HasEtagSaveFile(options, state) ? run.Queue.HoldAddedTransfer()
        : state.LaterGroups.Any(DumpsHeadersToFile) ? run.Queue.HoldAddedTransferUntilPolled()
        : Task.CompletedTask;

    private static bool HasEtagSaveFile(CommandLineOptions options, RunningTransferState state) =>
        ((CommandLineOptions[])[options, .. state.LaterGroups]).Any(group => group.EtagSaveFile is not null);

    /// <summary>Tells whether an option group's <c>-D</c> names a file rather than standard output or error.</summary>
    /// <param name="group">The option group.</param>
    /// <returns><see langword="true" /> when its transfers dump headers to a file.</returns>
    private static bool DumpsHeadersToFile(CommandLineOptions group) =>
        group.DumpHeaderFile is not null and not (StandardOutputHeaderFile or StandardErrorHeaderFile);

    /// <summary>
    /// Tells whether a failure that ended the run keeps a transfer from starting: one past
    /// <c>--parallel-max</c>, or any when the failure is fatal without <c>--fail-early</c>. Under
    /// <c>--fail-early</c> the first <c>--parallel-max</c> still start, however soon the failure came, as curl
    /// 8.22.0 adds them all before it performs any (BL-6180, ADR-1524). The one transfer started behind a
    /// fatally failed <c>telnet</c> session is never kept.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="isPastParallelMax">Whether the transfer comes after the run's first <c>--parallel-max</c>.</param>
    /// <returns><see langword="true" /> when the transfer is not to start.</returns>
    private static bool IsKeptFromStartingByEarlyFailure(ParallelRun run, CommandLineOptions options, bool isPastParallelMax) =>
        run is { HasFailedEarly: true, IsStartingBehindFatalSession: false }
        && (isPastParallelMax || AbortsAsFatal(options, run.FirstFailure!));

    /// <summary>
    /// Tells whether a first failure aborts every other transfer as fatal: it is fatal and <c>--fail-early</c>
    /// was not given.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="first">The run's first failure.</param>
    /// <returns><see langword="true" /> when it does.</returns>
    private static bool AbortsAsFatal(CommandLineOptions options, TransferResult first) =>
        !options.FailEarly && IsFatalFailure(first);

    /// <summary>
    /// Leaves the report of a transfer <c>-Z</c> kept from starting once a failure ended the run: aborted
    /// (exit 42) when the failure is fatal and <c>--fail-early</c> was not given, as curl aborts every other
    /// transfer, otherwise skipped with the first failure's code (BL-5386). curl 8.22.0 sets up only
    /// <c>--parallel-max</c> plus one transfers ahead, so under <c>--fail-early</c> the skipped transfer, the one
    /// past <c>--parallel-max</c>, is the last one reported, as
    /// <see cref="RunningTransferState.NeverAddedAfterEarlyFailure" />, and no later one is set up (BL-6163,
    /// ADR-1515).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">What the transfer would go through.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns><see langword="true" /> when no later transfer is to be set up.</returns>
    private bool DeferReportOfEarlyFailure(ParallelRun run, TransferDispatch dispatch, CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        TransferResult first = run.FirstFailure!;
        state.EndedBeforeBeingPerformed = true;
        bool abortsAsFatal = AbortsAsFatal(options, first);
        if (!abortsAsFatal)
        {
            NoteNeverAddedAfterEarlyFailure(options, transfer, state);
        }

        run.DeferReport(
            transfer.TransferId,
            abortsAsFatal
                ? () => ReportAsync(dispatch, options, transfer, state, AbortedResultOf(state), transfer.Url, UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol))
                : () => ReportSkippedAsync(dispatch, options, transfer, state, first));
        return !abortsAsFatal;
    }

    /// <summary>
    /// Performs one transfer of a <c>-Z</c> run, then, holding the run's <see cref="writeGate" />,
    /// records how it ended and writes its report (<see cref="EndParallelTransferAsync" />), a held one only in its
    /// report turn. A transfer that <c>--fail-early</c> cancels ends as <see cref="ParallelRun.AbortedResult" />.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="mayPerform">Completes when the transfer may be performed (<see cref="PerformPermissionOf" />).</param>
    /// <returns>The transfer's result, once it and its report, if not deferred, are done.</returns>
    private async Task<TransferResult> TransferInParallelAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        Task mayPerform)
    {
        bool isHeld = !mayPerform.IsCompleted;
        await mayPerform.ConfigureAwait(false);
        runningTransfer.Value = state;
        ((TransferResult Result, string GivenUrl, string TransferUrl) ended, bool cancelledWhileWaiting) =
            await PerformInParallelAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);
        await WaitForReportTurnIfHeldAsync(run, isHeld).ConfigureAwait(false);
        await EndInParallelAsync(transfer, state, () => EndParallelTransferAsync(run, dispatch, options, transfer, state, ended, cancelledWhileWaiting))
            .ConfigureAwait(false);
        return ended.Result;
    }

    /// <summary>
    /// Waits, for an ended transfer that was held before it was performed, until the queue gives it its report turn.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="isHeld">Whether the transfer was held (<see cref="PerformPermissionOf" />).</param>
    /// <returns>A task that completes when the transfer may report.</returns>
    private static Task WaitForReportTurnIfHeldAsync(ParallelRun run, bool isHeld) =>
        isHeld ? run.Queue.WaitForReportTurnAsync() : Task.CompletedTask;

    /// <summary>
    /// Performs one transfer of a <c>-Z</c> run once its host is free; one that <c>--fail-early</c> cancels while
    /// it waits ends as <see cref="ParallelRun.AbortedResult" />.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>How the transfer ended, and whether it was cancelled while it waited.</returns>
    private async Task<((TransferResult Result, string GivenUrl, string TransferUrl) Ended, bool CancelledWhileWaiting)> PerformInParallelAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        runningTransfer.Value = state;
        try
        {
            return (await TransferOnceHostIsFreeAsync(run, dispatch, options, transfer, run.HostWaitToken).ConfigureAwait(false), false);
        }
        catch (OperationCanceledException) when (run.HasFailedEarly)
        {
            state.EndedBeforeBeingPerformed = true;
            return ((AbortedResultOf(state), transfer.Url, UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol)), true);
        }
    }

    /// <summary>
    /// Ends a performed <c>-Z</c> transfer: logs that it finished, writes its report holding the run's
    /// <see cref="writeGate" />, and ends its part in the progress meter.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="report">Writes the transfer's report.</param>
    /// <returns>A task that completes when the transfer has ended.</returns>
    private async Task EndInParallelAsync(UrlTransfer transfer, RunningTransferState state, Func<Task> report)
    {
        runningTransfer.Value = state;
        LogParallelScheduler("finished", transfer);

        await writeGate.RunExclusiveAsync(report).ConfigureAwait(false);
        state.ParallelProgress?.End();
    }

    /// <summary>
    /// Logs, at <c>verbose</c>, the <c>-Z</c> scheduler starting or finishing a transfer.
    /// </summary>
    /// <param name="happened">What the scheduler did: <c>started</c> or <c>finished</c>.</param>
    /// <param name="transfer">The transfer.</param>
    private void LogParallelScheduler(string happened, UrlTransfer transfer)
    {
        if (diagnosticLog.IsEnabled(DiagnosticLogLevel.Verbose))
        {
            diagnosticLog.Write(
                DiagnosticLogLevel.Verbose,
                DiagnosticLogComponents.Runner,
                string.Create(CultureInfo.InvariantCulture, $"parallel scheduler {happened} transfer {transfer.TransferId}"));
        }
    }
}
