using Curl.Cli;
using Curl.Core.Globbing;
using Curl.Output;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// The transfers with no URL curl sets up after a skipped glob URL of several URLs has been transferred.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The <c>%{urlnum}</c> of a URL globbing to several URLs whose transfer was skipped for its
    /// <c>--etag-save</c> file in a run without <c>-Z</c>; <see langword="null" /> while there is none.
    /// </summary>
    private int? urlNumberOfSkippedGlob;

    /// <summary>
    /// Remembers a URL that globs to several URLs when its transfer was just skipped for its <c>--etag-save</c>
    /// file: curl 8.22.0 keeps the glob's URL count past the skip, so the group that transfers the URL goes on to
    /// transfers with no URL. Under <c>-Z</c> nothing is remembered.
    /// </summary>
    /// <param name="glob">The URL's glob.</param>
    /// <param name="urlNumber">The URL's <c>%{urlnum}</c>.</param>
    private void NoteSkippedGlob(UrlGlob glob, int urlNumber)
    {
        if (parallelRun is null && urlLeftBySkippedTransfer is not null && glob.Expand().Skip(1).Any())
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
    /// Ends an option group whose URLs are all transferred. The group that transferred a skipped glob URL
    /// (<see cref="NoteSkippedGlob" />) then ends the run as curl 8.22.0 does: it and each later group get one
    /// transfer with no URL (<see cref="TransferGroupsWithNoUrlAsync" />), except a group whose <c>--etag-save</c>
    /// file cannot be created.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="exitCode">The group's exit code.</param>
    /// <returns>
    /// <paramref name="exitCode" /> with the run going on; otherwise the run ended with exit 3, or with exit 23 when
    /// a <c>-D</c> file cannot be opened.
    /// </returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> EndGroupUrlsAsync(CommandLineOptions options, CurlExitCode exitCode)
    {
        // The group that skipped the URL ends here too, leaving it for the next group.
        if (urlNumberOfSkippedGlob is not { } urlNumber || urlLeftBySkippedTransfer is not null)
        {
            return (exitCode, false);
        }

        return (await TransferGroupsWithNoUrlAsync(options, urlNumber).ConfigureAwait(false), true);
    }

    /// <summary>
    /// Sets up the transfers with no URL (<see cref="SetUpGroupsWithNoUrlAsync" />), then reports each of them.
    /// </summary>
    /// <param name="takingGroup">The group that transferred the skipped URL.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <returns>The run's exit code: 3, or 23 when a <c>-D</c> file cannot be opened.</returns>
    private async Task<CurlExitCode> TransferGroupsWithNoUrlAsync(CommandLineOptions takingGroup, int urlNumber)
    {
        (IReadOnlyList<CommandLineOptions> groupsSetUp, TransferResult? headerFileFailure) =
            await SetUpGroupsWithNoUrlAsync(takingGroup, urlNumber).ConfigureAwait(false);
        for (int index = 0; index < groupsSetUp.Count; index++)
        {
            // Under --fail-early the first failure stops curl performing the others, which it still reports.
            bool performed = headerFileFailure is null && (index == 0 || !groupsSetUp[index].FailEarly);
            await ReportTransferWithNoUrlAsync(groupsSetUp[index], urlNumber, performed, headerFileFailure).ConfigureAwait(false);
        }

        return headerFileFailure?.ExitCode ?? CurlExitCode.UrlMalformat;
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

        (Stream? headerStream, TransferResult? failure) = await OpenHeaderFileAsync(options, transfer, headerFile).ConfigureAwait(false);
        if (headerStream is not null)
        {
            await new WriteFailureIgnoringStream(headerStream).DisposeAsync().ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Reports one transfer with no URL: its failure line (exit 3's, or <paramref name="setupFailure" />'s) and the
    /// group's <c>-w</c> output. One curl performs prints <c>%{xfer_id}</c> 0 and adds a <c>curl_easy_perform</c>
    /// call, with no option before it, to the <c>--libcurl</c> source; one it does not prints <c>%{xfer_id}</c> -1.
    /// Neither has a connection, a scheme or a <c>Referer</c>.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <param name="performed">Whether curl performs the transfer.</param>
    /// <param name="setupFailure">The <c>-D</c> failure that ends every one of these transfers, if there is one.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private async Task ReportTransferWithNoUrlAsync(
        CommandLineOptions options,
        int urlNumber,
        bool performed,
        TransferResult? setupFailure)
    {
        RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
        runningTransfer.Value = state;
        UrlTransfer transfer = UrlTransfer.WithNoUrl(options, urlNumber, performed ? 0 : NoTransferId);
        TransferReport report = new();
        TransferResult ending = setupFailure
            ?? TransferResult.Failure(CurlExitCode.UrlMalformat, CurlEasyErrorText.Of(CurlExitCode.UrlMalformat));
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
        if (performed)
        {
            libcurlTransfers.Add(new(options, string.Empty) { SetupFailure = LibcurlSetupFailure.PerformedWithNoOptionSet });
        }

        if (ShowsErrors(options))
        {
            await WriteFailureLinesAsync(failure).ConfigureAwait(false);
        }

        await WriteOutAsync(options, transfer, string.Empty, string.Empty, failure, standardOutputSwitchedToBinary).ConfigureAwait(false);
    }
}
