using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z: ending a transfer and recording the end of the run.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Ends one transfer of a <c>-Z</c> run, holding the run's <see cref="writeGate" />: once
    /// <c>--fail-early</c> has aborted it (<see cref="ParallelRun.HasAborted" />), the transfer counts as aborted
    /// and its report is written once every transfer the abort has reached has ended, in command-line order among
    /// them (<see cref="ParallelRun.HoldAbortedReport" />); otherwise its end is recorded
    /// (<see cref="ParallelRun.RecordEnd" />) and its report written at once, after any aborted reports the abort
    /// has already brought in, so reports come in completion order (ADR-0127, decisions 2 to 4; BL-6175,
    /// ADR-1519). A <c>--skip-existing</c> transfer's report is left for the end of the run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">What the transfer went through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="ended">The transfer's result and URLs, as <see cref="TransferUrlAsync" /> gives them.</param>
    /// <param name="cancelledWhileWaiting">Whether <c>--fail-early</c> ended its wait to start, so it is reported as aborted.</param>
    /// <returns>A task that completes when the report is written or left.</returns>
    private async Task EndParallelTransferAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        (TransferResult Result, string GivenUrl, string TransferUrl) ended,
        bool cancelledWhileWaiting)
    {
        if (run.FatalSessionFailure is not null)
        {
            await ReportAsync(dispatch, options, transfer, state, ResultBehindFatalSessionOf(run, state, ended.Result), ended.GivenUrl, ended.TransferUrl)
                .ConfigureAwait(false);
            return;
        }

        bool isAborted = run.HasAborted(state) || cancelledWhileWaiting;
        bool endedAheadOfTheDelay = run.HasAbortedAheadOfTheDelay(state);
        run.LeaveAbort(state);
        if (isAborted)
        {
            run.HoldAbortedReport(
                transfer.TransferId,
                () => ReportAsync(dispatch, options, transfer, state, AbortedResultOf(state), ended.GivenUrl, ended.TransferUrl));
            await run.WriteAbortedReportsOnceAllHaveEndedAsync(endedAheadOfTheDelay).ConfigureAwait(false);
            return;
        }

        await run.WriteAbortedReportsAheadOfOwnResultAsync().ConfigureAwait(false);
        RecordParallelTransferEnd(run, options, ended.Result);

        if (state.SkippedExistingOutputFile)
        {
            run.DeferReport(
                transfer.TransferId,
                () => ReportAsync(dispatch, options, transfer, state, ended.Result, ended.GivenUrl, ended.TransferUrl));
            return;
        }

        await ReportAsync(dispatch, options, transfer, state, ended.Result, ended.GivenUrl, ended.TransferUrl).ConfigureAwait(false);
    }

    /// <summary>
    /// Records on a <c>-Z</c> run how a transfer ended, a <c>-T</c> file that could not be opened as the run's
    /// setup failure too.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="result">The transfer's result.</param>
    private void RecordParallelTransferEnd(ParallelRun run, CommandLineOptions options, TransferResult result)
    {
        if (ReferenceEquals(result, CannotOpenUploadFileFailure))
        {
            run.RecordSetupFailure(result, endsTheRun: true);
        }

        run.RecordEnd(result, EndsTheRun(options, result), options.FailEarly || IsFatalFailure(result));
    }

    /// <summary>
    /// Gives the result a <c>-Z</c> transfer ending after a <c>telnet</c> session failed fatally is reported with:
    /// <see cref="AbortedResultOf" /> once the run has aborted it; a success that beat the abort keeps its
    /// response and bytes but is aborted too, as curl 8.22.0 reports it; its own failure stands (BL-6035).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="ended">How the transfer ended.</param>
    /// <returns>The result to report.</returns>
    private static TransferResult ResultBehindFatalSessionOf(ParallelRun run, RunningTransferState state, TransferResult ended)
    {
        if (run.IsAborted)
        {
            return AbortedResultOf(state);
        }

        return ended.IsSuccess
            ? ended with { ExitCode = CurlExitCode.AbortedByCallback, ErrorMessage = ParallelRun.AbortedMessage }
            : ended;
    }

    /// <summary>
    /// Gives the result a transfer <c>--fail-early</c> aborted is reported with: <see cref="ParallelRun.AbortedResult" />,
    /// carrying the code of the response it had already received, if any, for <c>%{http_code}</c>, as curl 8.22.0
    /// prints it (BL-3702, CGR-173).
    /// </summary>
    /// <param name="state">The aborted transfer's state.</param>
    /// <returns>The aborted result.</returns>
    private static TransferResult AbortedResultOf(RunningTransferState state) =>
        state.ReceivedResponseCode is null && !state.ConnectedAfterEarlyFailure
            ? ParallelRun.AbortedResult
            : ParallelRun.AbortedResult with
            {
                Report = new TransferReport
                {
                    ResponseCode = state.ReceivedResponseCode ?? 0,
                    ConnectionCount = state.ConnectedAfterEarlyFailure ? 1 : 0,
                },
            };

    /// <summary>
    /// Records, under <c>-Z</c> and holding the run's <see cref="writeGate" />, a failure that ends the
    /// run before its transfer starts, such as a URL that is not a well-formed glob. One in the run's
    /// first batch abandons it (<see cref="ParallelRun.AbandonFirstBatchAsync" />, BL-3699).
    /// </summary>
    /// <param name="failure">The failure.</param>
    /// <returns>A task that completes when it is recorded, at once without <c>-Z</c>.</returns>
    private Task RecordParallelRunEndAsync(TransferResult failure) =>
        parallelRun switch
        {
            null => Task.CompletedTask,
            { HoldsFirstBatch: true } run => run.AbandonFirstBatchAsync(failure),
            { } run => writeGate.RunExclusiveAsync(() =>
            {
                run.RecordEnd(failure, endsTheRun: true, failEarly: false);
                return Task.CompletedTask;
            }),
        };

    /// <summary>
    /// Records, under <c>-Z</c> and holding the run's <see cref="writeGate" />, that a group's extension options
    /// were refused: the run ends with exit 2 whatever its transfers end with, and the transfers already held or
    /// running are still performed, as the groups before a refused one are without <c>-Z</c> (ADR-1929).
    /// </summary>
    /// <param name="refusal">The refusal, its lines already written.</param>
    /// <returns>A task that completes when it is recorded, at once without <c>-Z</c>.</returns>
    private Task RecordParallelRefusedOptionsAsync(ExtensionOptionConflictException refusal) =>
        parallelRun is not { } run
            ? Task.CompletedTask
            : writeGate.RunExclusiveAsync(() =>
            {
                run.RecordSetupFailure(TransferResult.Failure(CurlExitCode.FailedInit, refusal.Message), endsTheRun: false);
                return Task.CompletedTask;
            });

    /// <summary>
    /// Makes the state of a transfer starting now, in the running option group.
    /// </summary>
    /// <param name="abortToken">The token <c>--fail-early</c> aborts the transfer through, under <c>-Z</c>.</param>
    /// <param name="transferStandardOutput">Standard output as the transfer writes it, recording its write failure.</param>
    /// <param name="gatedTransferStandardOutput"><paramref name="transferStandardOutput" /> through <see cref="writeGate" />.</param>
    /// <returns>The state.</returns>
    private RunningTransferState NewRunningTransferState(
        CancellationToken abortToken,
        StandardOutputFailureDeferringStream transferStandardOutput,
        Stream gatedTransferStandardOutput) =>
        new(firstTransferIdOfGroup, laterGroups, abortToken, transferStandardOutput, gatedTransferStandardOutput);
}
