using Curl.Cli;
using Curl.Core.Globbing;
using Curl.Output;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// The transfers with no URL curl sets up after a skipped glob URL of several URLs has been taken over.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The message curl 8.22.0 gives a transfer with no URL that it performs under <c>-Z</c>.</summary>
    private const string NoUrlSetMessage = "No URL set";

    /// <summary>
    /// The <c>%{urlnum}</c> of a URL globbing to several URLs whose transfer was skipped for its
    /// <c>--etag-save</c> file; <see langword="null" /> while there is none.
    /// </summary>
    private int? urlNumberOfSkippedGlob;

    /// <summary>
    /// Remembers a URL that globs to several URLs when its transfer was just skipped for its <c>--etag-save</c>
    /// file: curl 8.22.0 keeps the glob's URL count past the skip, so the group that transfers the URL goes on to
    /// transfers with no URL.
    /// </summary>
    /// <param name="glob">The URL's glob.</param>
    /// <param name="urlNumber">The URL's <c>%{urlnum}</c>.</param>
    private void NoteSkippedGlob(UrlGlob glob, int urlNumber)
    {
        if (urlLeftBySkippedTransfer is not null && glob.Expand().Skip(1).Any())
        {
            urlNumberOfSkippedGlob = urlNumber;
        }
    }

    /// <summary>
    /// Gives the <c>-T</c> matches a URL is transferred with: all of them, or only the first after a skipped glob URL
    /// of several URLs, as curl 8.22.0's tool moves on to no second one.
    /// </summary>
    /// <param name="uploadFiles">The URL's <c>-T</c> matches.</param>
    /// <returns>The matches transferred.</returns>
    private IReadOnlyList<UrlGlobMatch?> UploadsPairedWithUrl(IReadOnlyList<UrlGlobMatch?> uploadFiles) =>
        urlNumberOfSkippedGlob is null ? uploadFiles : [uploadFiles[0]];

    /// <summary>
    /// Ends an option group whose URLs are all transferred, or under <c>-Z</c> added to the run. The group that took
    /// a skipped glob URL (<see cref="NoteSkippedGlob" />) then ends the run as curl 8.22.0 does: it and each later
    /// group get one transfer with no URL (<see cref="TransferGroupsWithNoUrlAsync" />, or under <c>-Z</c>
    /// <see cref="StartNoUrlTransfersInParallelAsync" />), except a group whose <c>--etag-save</c> file cannot be
    /// created.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="exitCode">The group's exit code.</param>
    /// <returns>
    /// <paramref name="exitCode" /> with the run going on; otherwise the run ended with exit 3, or with exit 23 when
    /// a <c>-D</c> file cannot be opened. Under <c>-Z</c> an ended run exits with its own code
    /// (<see cref="ParallelRun.ExitCode" />), and <paramref name="exitCode" /> comes back.
    /// </returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> EndGroupUrlsAsync(CommandLineOptions options, CurlExitCode exitCode)
    {
        // The group that skipped the URL ends here too, leaving it for the next group.
        if (urlNumberOfSkippedGlob is not { } urlNumber || urlLeftBySkippedTransfer is not null)
        {
            return (exitCode, false);
        }

        if (parallelRun is not { } run)
        {
            return (await TransferGroupsWithNoUrlAsync(options, urlNumber).ConfigureAwait(false), true);
        }

        await StartNoUrlTransfersInParallelAsync(run, options, urlNumber).ConfigureAwait(false);
        return (exitCode, true);
    }

    /// <summary>
    /// Sets up the transfers with no URL (<see cref="SetUpGroupsWithNoUrlAsync" />) of a run without <c>-Z</c>, then
    /// reports each of them. One curl performs prints <c>%{xfer_id}</c> 0 and adds a <c>curl_easy_perform</c> call,
    /// with no option before it, to the <c>--libcurl</c> source; one it does not prints <c>%{xfer_id}</c> -1.
    /// </summary>
    /// <param name="takingGroup">The group that transferred the skipped URL.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <returns>The run's exit code: 3, or 23 when a <c>-D</c> file cannot be opened.</returns>
    private async Task<CurlExitCode> TransferGroupsWithNoUrlAsync(CommandLineOptions takingGroup, int urlNumber)
    {
        (IReadOnlyList<CommandLineOptions> groupsSetUp, TransferResult? headerFileFailure) =
            await SetUpGroupsWithNoUrlAsync(takingGroup, urlNumber).ConfigureAwait(false);
        TransferResult ending = headerFileFailure
            ?? TransferResult.Failure(CurlExitCode.UrlMalformat, CurlEasyErrorText.Of(CurlExitCode.UrlMalformat));
        for (int index = 0; index < groupsSetUp.Count; index++)
        {
            CommandLineOptions group = groupsSetUp[index];

            // Under --fail-early the first failure stops curl performing the others, which it still reports.
            bool performed = headerFileFailure is null && (index == 0 || !group.FailEarly);
            await ReportSerialTransferWithNoUrlAsync(group, urlNumber, performed, ending).ConfigureAwait(false);
        }

        return ending.ExitCode;
    }

    /// <summary>
    /// Reports one transfer with no URL of a run without <c>-Z</c>, first noting one curl performs for the
    /// <c>--libcurl</c> source.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <param name="performed">Whether curl performs the transfer.</param>
    /// <param name="ending">How the transfer failed.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private Task ReportSerialTransferWithNoUrlAsync(CommandLineOptions options, int urlNumber, bool performed, TransferResult ending)
    {
        if (performed)
        {
            libcurlTransfers.Add(new(options, string.Empty) { SetupFailure = LibcurlSetupFailure.PerformedWithNoOptionSet });
        }

        return ReportTransferWithNoUrlAsync(
            NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput),
            options,
            UrlTransfer.WithNoUrl(options, urlNumber, performed ? 0 : NoTransferId),
            ending);
    }

    /// <summary>
    /// Sets up the transfers with no URL, group by group, as curl 8.22.0 does: the group's ETag files, then its
    /// <c>-D</c> file, which is truncated, except that the group that transferred the skipped URL appends to it. A
    /// group whose <c>--etag-save</c> file cannot be created gets no transfer and its <c>-D</c> file is left alone.
    /// A <c>-D</c> file that cannot be opened is reported at once and no later group is set up (measured 2026-11-29,
    /// BL-6162 and BL-6171).
    /// </summary>
    /// <param name="takingGroup">The group that transferred the skipped URL.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <returns>
    /// The groups that have a transfer, and the failure of the last one's <c>-D</c> file or <see langword="null" />
    /// when every <c>-D</c> file opened.
    /// </returns>
    private async Task<(IReadOnlyList<CommandLineOptions> GroupsSetUp, TransferResult? HeaderFileFailure)> SetUpGroupsWithNoUrlAsync(
        CommandLineOptions takingGroup,
        int urlNumber)
    {
        List<CommandLineOptions> groupsSetUp = [];
        foreach (CommandLineOptions group in (CommandLineOptions[])[takingGroup, .. laterGroups])
        {
            RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
            runningTransfer.Value = state;
            if (await SetUpEtagFilesAsync(group).ConfigureAwait(false) is not null)
            {
                continue;
            }

            groupsSetUp.Add(group);

            // A -D file is truncated for the transfer numbered as its group's first and appended to for any other.
            // The taking group has transferred already; a later group's transfer with no URL is its first.
            long transferIdAtSetup = ReferenceEquals(group, takingGroup) ? NoTransferId : state.FirstTransferIdOfGroup;
            UrlTransfer transfer = UrlTransfer.WithNoUrl(group, urlNumber, transferIdAtSetup);
            if (await CreateHeaderFileOfNoUrlTransferAsync(group, transfer).ConfigureAwait(false) is { } failure)
            {
                return (groupsSetUp, failure);
            }
        }

        return (groupsSetUp, null);
    }

    /// <summary>
    /// Opens the <c>-D</c> file of a transfer with no URL (<see cref="OpenHeaderFileAsync" />) and closes it, as
    /// no header line ever reaches it.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, the running one.</param>
    /// <returns>The failure, or <see langword="null" /> when the file opens or <c>-D</c> names no file.</returns>
    private async Task<TransferResult?> CreateHeaderFileOfNoUrlTransferAsync(CommandLineOptions options, UrlTransfer transfer)
    {
        if (options.DumpHeaderFile is not { } headerFile || headerFile is StandardOutputHeaderFile or StandardErrorHeaderFile)
        {
            return null;
        }

        (Stream? headerStream, TransferResult? failure) = await OpenHeaderFileAsync(options, transfer, headerFile, HeaderFileWriteModeAtTransfer(transfer)).ConfigureAwait(false);
        if (headerStream is not null)
        {
            await new WriteFailureIgnoringStream(headerStream).DisposeAsync().ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Adds the transfers with no URL to a <c>-Z</c> run, group by group, as curl 8.22.0 adds any transfer: after its
    /// group's ETag files are set up each takes the next <c>%{xfer_id}</c> and has its <c>-D</c> file opened
    /// (<see cref="HeaderFileSetupFailureAsync" />). All are set up before any of them starts, however low
    /// <c>--parallel-max</c> is, so all are held with whatever the first batch still holds
    /// (<see cref="ParallelRun.HoldInFirstBatch" />) and then started. A group whose <c>--etag-save</c> file cannot be
    /// created gets none. A <c>-D</c> file that cannot be opened ends the setup and abandons what is held. Nothing of
    /// them goes to the <c>--libcurl</c> source (measured 2026-11-29, BL-6172).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="takingGroup">The group that took the skipped URL.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <returns>A task that completes when the transfers are started, or reported as abandoned.</returns>
    private async Task StartNoUrlTransfersInParallelAsync(ParallelRun run, CommandLineOptions takingGroup, int urlNumber)
    {
        TransferResult? headerFileFailure = null;
        foreach (CommandLineOptions group in (CommandLineOptions[])[takingGroup, .. laterGroups])
        {
            // A -D file is truncated for a later group's transfer, its group's first, and appended to for the
            // taking group's, which has transferred already.
            if (!ReferenceEquals(group, takingGroup))
            {
                firstTransferIdOfGroup = transferPerformer.NextTransferId;
            }

            StandardOutputFailureDeferringStream transferStandardOutput = new(standardOutput);
            RunningTransferState state = NewRunningTransferState(run.AbortToken, transferStandardOutput, writeGate.Guard(transferStandardOutput));
            runningTransfer.Value = state;
            if (await SetUpEtagFilesAsync(group).ConfigureAwait(false) is not null)
            {
                continue;
            }

            UrlTransfer transfer = UrlTransfer.WithNoUrl(group, urlNumber, transferPerformer.TakeTransferId());
            run.HoldInFirstBatch(
                () => StartNoUrlTransferInParallelAsync(run, group, transfer, state),
                failure => writeGate.RunExclusiveAsync(
                    () => ReportUnperformedTransferWithNoUrlAsync(state, group, urlNumber, failure.ExitCode)));
            run.HoldMeterUntilFirstBatchStarted();
            if (group.FailEarly)
            {
                run.NoteLastHeldFailsAtOnce();
            }

            headerFileFailure = await HeaderFileSetupFailureAsync(group, transfer, state).ConfigureAwait(false);
            if (headerFileFailure is not null)
            {
                stateWhoseHeaderFileAbandonedFirstBatch = state;
                break;
            }
        }

        await (headerFileFailure is null ? run.StartHeldAsync() : run.AbandonFirstBatchAsync(headerFileFailure)).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts a transfer with no URL once fewer than <c>--parallel-max</c> transfers are running. After a
    /// <c>--fail-early</c> failure one past the run's first <c>--parallel-max</c> is not performed: it is reported at
    /// the end of the run with the first failure's code, and so is each later one (measured 2026-11-29, BL-6172).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns><see langword="true" /> when the run has ended.</returns>
    private async Task<bool> StartNoUrlTransferInParallelAsync(
        ParallelRun run,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        await WaitForSlotAsync(run).ConfigureAwait(false);
        if (run.HasEnded)
        {
            return true;
        }

        if (run.CountStartAndTellWhetherPastParallelMax() && run.HasFailedEarly)
        {
            CurlExitCode firstExitCode = run.FirstFailure!.ExitCode;
            run.DeferReport(
                transfer.TransferId,
                () => ReportUnperformedTransferWithNoUrlAsync(state, options, transfer.UrlNumber, firstExitCode));
            return false;
        }

        state.ParallelProgress = run.ProgressMeter?.AddTransfer();
        LogParallelScheduler("started", transfer);
        Task mayPerform = PerformPermissionOf(run, options, state, isTelnet: false);
        run.Queue.Add(PerformNoUrlTransferInParallelAsync(run, options, transfer, state, mayPerform));
        return false;
    }

    /// <summary>
    /// Performs a transfer with no URL in a <c>-Z</c> run, which fails at once with exit 3 and
    /// <see cref="NoUrlSetMessage" />, and records and reports it as it ends.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="mayPerform">Completes when the transfer may be performed (<see cref="PerformPermissionOf" />).</param>
    /// <returns>The failure.</returns>
    private async Task<TransferResult> PerformNoUrlTransferInParallelAsync(
        ParallelRun run,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        Task mayPerform)
    {
        bool isHeld = !mayPerform.IsCompleted;
        await mayPerform.ConfigureAwait(false);
        TransferResult failure = TransferResult.Failure(CurlExitCode.UrlMalformat, NoUrlSetMessage);
        await WaitForReportTurnIfHeldAsync(run, isHeld).ConfigureAwait(false);
        await EndInParallelAsync(transfer, state, () =>
        {
            RecordParallelTransferEnd(run, options, failure);
            return ReportTransferWithNoUrlAsync(state, options, transfer, failure);
        }).ConfigureAwait(false);
        return failure;
    }

    /// <summary>
    /// Reports a transfer with no URL that a <c>-Z</c> run never performs: it prints <c>%{xfer_id}</c> -1 and fails
    /// with <paramref name="exitCode" /> and curl's text for it.
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <param name="exitCode">The code of the failure that kept it from being performed.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private Task ReportUnperformedTransferWithNoUrlAsync(
        RunningTransferState state,
        CommandLineOptions options,
        int urlNumber,
        CurlExitCode exitCode) =>
        ReportTransferWithNoUrlAsync(
            state,
            options,
            UrlTransfer.WithNoUrl(options, urlNumber, NoTransferId),
            TransferResult.Failure(exitCode, CurlEasyErrorText.Of(exitCode)));

    /// <summary>
    /// Reports one transfer with no URL: <paramref name="ending" />'s failure line and the group's <c>-w</c> output.
    /// It has no connection, scheme or <c>Referer</c>.
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, with the <c>%{xfer_id}</c> it prints.</param>
    /// <param name="ending">How the transfer failed.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private async Task ReportTransferWithNoUrlAsync(
        RunningTransferState state,
        CommandLineOptions options,
        UrlTransfer transfer,
        TransferResult ending)
    {
        runningTransfer.Value = state;
        TransferReport report = new();
        TransferResult failure = ending with { Report = report };
        state.EasyWriteOutInfo = new(
            WriteOutTransferInfo.FromReport(failure, string.Empty, timeProvider) with
            {
                ConnectionId = NoConnectionId,
                TransferId = transfer.TransferId,
                Scheme = null,
                Referer = null,
            },
            report);
        if (ShowsErrors(options))
        {
            await WriteFailureLinesAsync(failure).ConfigureAwait(false);
        }

        await WriteOutAsync(options, transfer, string.Empty, string.Empty, failure, !runsOnWindows || standardOutputSwitchedToBinary).ConfigureAwait(false);
    }
}
