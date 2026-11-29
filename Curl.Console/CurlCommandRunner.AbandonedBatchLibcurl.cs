using Curl.Cli;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z with --libcurl: what the source records of a transfer of an abandoned first batch.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Notes for the <c>--libcurl</c> source a transfer held in a <c>-Z</c> run's first batch that a setup failure
    /// abandoned, as curl 8.22.0 has written the option lines of every transfer it set up, the failing one's up to
    /// where its setup stopped (measured 2026-11-29, BL-6133). Nothing is noted without <c>--libcurl</c>, or for a
    /// batch a fatal setup failure (exit 43 or 48) abandoned, whose transfers are not reported in the order they
    /// were set up.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="failure">The failure the transfer is reported with.</param>
    /// <returns>A task that completes when the transfer is noted.</returns>
    private async Task RecordAbandonedLibcurlTransferAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult failure)
    {
        if (options.LibcurlFile is null || ReferenceEquals(failure, ParallelRun.AbortedResult) || ReferenceEquals(failure, fatalSetupFailure))
        {
            return;
        }

        _ = TryRewriteIpfsUrl(options, transfer.Url, out string givenUrl, out _);
        LibcurlTransfer entry = new(options, givenUrl)
        {
            UploadFile = transfer.UploadFile,
            UploadFileSize = await UploadFileSizeAsync(transfer.UploadFile).ConfigureAwait(false),
            SetupFailure = FirstBatchLibcurlSetupFailureOf(state),
            IfNoneMatchHeaders = state.IfNoneMatchHeaders ?? [],
        };
        lock (libcurlTransfers)
        {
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
