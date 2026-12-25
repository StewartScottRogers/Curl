using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z with --libcurl: what the source records of a transfer of an abandoned first batch.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Notes for the <c>--libcurl</c> source a transfer held in a <c>-Z</c> run's first batch that a <c>-T</c> or
    /// <c>-F</c> setup failure abandoned, as curl 8.22.0 has written the option lines of every transfer it set up,
    /// the failing one's up to where its setup stopped (measured 2026-11-29, BL-6133). Nothing is noted for a
    /// transfer reported as aborted, nor with a fatal failure (exit 43 or 48), whose batch is noted in set-up order
    /// before any of it is performed (<see cref="NoteFirstBatchInLibcurlSourceAsync" />).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="failure">The failure the transfer is reported with.</param>
    /// <returns>A task that completes when the transfer is noted.</returns>
    private Task RecordAbandonedLibcurlTransferAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult failure) =>
        ReferenceEquals(failure, ParallelRun.AbortedResult) || ReferenceEquals(failure, fatalSetupFailure)
            ? Task.CompletedTask
            : NoteHeldLibcurlTransferAsync(options, transfer, state);

    /// <summary>
    /// Notes for the <c>--libcurl</c> source a transfer held in a <c>-Z</c> run's first batch, in the place it
    /// keeps if it is performed after all; nothing without <c>--libcurl</c>.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>A task that completes when the transfer is noted.</returns>
    private async Task NoteHeldLibcurlTransferAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (options.LibcurlFile is null)
        {
            return;
        }

        _ = TryRewriteIpfsUrl(options, transfer.Url, transfer.UploadFile, out string givenUrl, out _);
        LibcurlTransfer entry = new(options, givenUrl)
        {
            UploadFile = transfer.UploadFile,
            UploadFileSize = await UploadFileSizeAsync(state, transfer.UploadFile).ConfigureAwait(false),
            SetupFailure = FirstBatchLibcurlSetupFailureOf(state),
            IfNoneMatchHeaders = state.IfNoneMatchHeaders ?? [],
        };
        lock (libcurlTransfers)
        {
            state.LibcurlTransferIndex = libcurlTransfers.Count;
            libcurlTransfers.Add(entry);
        }
    }

    /// <summary>
    /// Where setting up a transfer of a <c>-Z</c> run's first batch stopped: nowhere, unless it is the one whose
    /// <c>-F</c> form or <c>-T</c> file abandoned the batch.
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <returns>The failure, for the <c>--libcurl</c> source.</returns>
    private LibcurlSetupFailure FirstBatchLibcurlSetupFailureOf(RunningTransferState state)
    {
        if (!ReferenceEquals(state, stateWhoseSetupAbandonedFirstBatch))
        {
            return LibcurlSetupFailure.None;
        }

        return state.EndedBeforeLibcurlWasSetUp ? LibcurlSetupFailure.FormNotBuilt : LibcurlSetupFailure.UploadFileNotOpened;
    }
}
