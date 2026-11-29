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
    /// transfer with no URL, except a group whose <c>--etag-save</c> file cannot be created. Every group's ETag
    /// files are set up before the first of those transfers is reported (measured 2026-11-29, BL-6162).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="exitCode">The group's exit code.</param>
    /// <returns><paramref name="exitCode" /> with the run going on, or exit 3 with the run ended.</returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> EndGroupUrlsAsync(CommandLineOptions options, CurlExitCode exitCode)
    {
        // The group that skipped the URL ends here too, leaving it for the next group.
        if (urlNumberOfSkippedGlob is not { } urlNumber || urlLeftBySkippedTransfer is not null)
        {
            return (exitCode, false);
        }

        List<CommandLineOptions> groupsSetUp = [];
        foreach (CommandLineOptions group in (CommandLineOptions[])[options, .. laterGroups])
        {
            runningTransfer.Value = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
            if (await SetUpEtagFilesAsync(group).ConfigureAwait(false) is null)
            {
                groupsSetUp.Add(group);
            }
        }

        for (int index = 0; index < groupsSetUp.Count; index++)
        {
            // Under --fail-early the first failure stops curl performing the others, which it still reports.
            bool performed = index == 0 || !groupsSetUp[index].FailEarly;
            await ReportTransferWithNoUrlAsync(groupsSetUp[index], urlNumber, performed).ConfigureAwait(false);
        }

        return (CurlExitCode.UrlMalformat, true);
    }

    /// <summary>
    /// Reports one transfer with no URL: exit 3's failure line and the group's <c>-w</c> output. One curl performs
    /// prints <c>%{xfer_id}</c> 0 and adds a <c>curl_easy_perform</c> call, with no option before it, to the
    /// <c>--libcurl</c> source; one it does not prints <c>%{xfer_id}</c> -1. Neither has a connection, a scheme or a
    /// <c>Referer</c>.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="urlNumber">The <c>%{urlnum}</c> of the skipped URL.</param>
    /// <param name="performed">Whether curl performs the transfer.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private async Task ReportTransferWithNoUrlAsync(CommandLineOptions options, int urlNumber, bool performed)
    {
        RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
        runningTransfer.Value = state;
        UrlTransfer transfer = UrlTransfer.WithNoUrl(options, urlNumber, performed ? 0 : NoTransferId);
        TransferReport report = new();
        string message = CurlEasyErrorText.Of(CurlExitCode.UrlMalformat);
        TransferResult failure = TransferResult.Failure(CurlExitCode.UrlMalformat, message) with { Report = report };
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
