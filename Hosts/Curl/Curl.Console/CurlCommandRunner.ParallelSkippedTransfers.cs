using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// -Z: reporting transfers that were skipped or abandoned in the first batch.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Writes the report of a transfer <c>--fail-early</c> kept from starting: it ends with the first
    /// failure's code and curl's generic text for it (<see cref="CurlEasyErrorText" />), as curl 8.21.0
    /// reports it (ADR-0127, rows 12 and 13).
    /// </summary>
    /// <param name="dispatch">What the transfer would have gone through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="firstFailure">The run's first failure.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private Task ReportSkippedAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult firstFailure)
    {
        // The transfer curl refused at set-up is the first failure's own.
        TransferResult skipped = KeepsItsMessage(options, firstFailure) || state.RefusedAtSetUp
            ? firstFailure
            : TransferResult.Failure(firstFailure.ExitCode, CurlEasyErrorText.Of(firstFailure.ExitCode));
        NoteSetupFailureOfSkipped(firstFailure, options, transfer, state);
        state.EndedBeforeBeingPerformed = true;
        return ReportAsync(dispatch, options, transfer, state, skipped, transfer.Url, UnperformedTransferUrlOf(options, transfer));
    }

    private bool KeepsItsMessage(CommandLineOptions options, TransferResult firstFailure) =>
        ReferenceEquals(firstFailure, ParallelRun.AbortedResult) || ReferenceEquals(firstFailure, fatalSetupFailure) || SharesQueryRejection(options, firstFailure);

    /// <summary>
    /// Decides whether a transfer ends with the rejected query of its own option group, which is kept as it is: curl prints no line
    /// for it, only the one it wrote at set-up. A transfer of another group gets a line of its own (curl 8.24.0, BL-7529 Notes).
    /// </summary>
    private bool SharesQueryRejection(CommandLineOptions options, TransferResult firstFailure) =>
        IsQueryRejection(firstFailure) && ReferenceEquals(optionsWhoseQueryWasRejected ?? options, options);

    /// <summary>Records, for <c>-w</c>, the set-up failure a skipped transfer shares with the first one.</summary>
    /// <param name="firstFailure">The failure that ended the run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    private void NoteSetupFailureOfSkipped(TransferResult firstFailure, CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        if (ReferenceEquals(firstFailure, CannotOpenUploadFileFailure) || ReferenceEquals(firstFailure, cannotOpenUploadFileAfterFailure))
        {
            NoteUploadFileCouldNotBeOpened(state, options, transfer);
        }

        if (IsRefusedFormEncoder(firstFailure))
        {
            NoteFormEncoderRefused(state, options, transfer);
        }
    }

    /// <summary>
    /// Records, for <c>-w</c>, that the transfer is <see cref="RunningTransferState.NeverAddedAfterEarlyFailure" />:
    /// curl 8.22.0 has named its <c>-o</c> file by then, so <c>%{filename_effective}</c> prints it (measured
    /// 2026-11-29, BL-6163).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    private static void NoteNeverAddedAfterEarlyFailure(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        state.NeverAddedAfterEarlyFailure = true;
        state.OutputFileName = NamedOutputFileOf(options, transfer);
    }

    /// <summary>Gives the <c>-o</c> file a transfer that was never performed names.</summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The file name, under <c>--output-dir</c>; <see langword="null" /> when the transfer names none.</returns>
    private static string? NamedOutputFileOf(CommandLineOptions options, UrlTransfer transfer) =>
        transfer.OutputFileName is { } fileName ? InOutputDirectory(options, fileName) : null;

    /// <summary>
    /// Writes the report of a transfer held in a <c>-Z</c> run's abandoned first batch
    /// (<see cref="ReportSkippedAsync" />), after noting it for the <c>--libcurl</c> source
    /// (<see cref="RecordAbandonedLibcurlTransferAsync" />; not the one whose <c>-D</c> file abandoned the batch, of
    /// which curl writes nothing) and reading its <c>--alt-svc</c> file
    /// (<see cref="OpenAltSvcCacheAsync" />), so the report's cleanup writes it, as curl 8.22.0 does for each transfer
    /// it had set up (measured 2026-11-28, BL-6122). When a file that cannot be opened abandoned the batch, each other
    /// transfer is noted first as never performed (<see cref="NoteAbandonedForUnopenedFile" />).
    /// </summary>
    /// <param name="dispatch">What the transfer would have gone through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="failure">The failure that abandoned the batch.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private async Task ReportAbandonedInFirstBatchAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult failure)
    {
        if (!ReferenceEquals(state, stateWhoseHeaderFileAbandonedFirstBatch))
        {
            await RecordAbandonedLibcurlTransferAsync(options, transfer, state, failure).ConfigureAwait(false);
        }

        NoteAbandonedForUnopenedFile(options, transfer, state);
        await OpenAltSvcCacheAsync(options, state, UnperformedTransferUrlOf(options, transfer)).ConfigureAwait(false);
        await ReportSkippedAsync(dispatch, options, transfer, state, failure).ConfigureAwait(false);
    }

    /// <summary>
    /// Records, for <c>-w</c>, that a <c>-D</c>, <c>-T</c> or <c>-F</c> file that cannot be opened kept a transfer of
    /// the <c>-Z</c> first batch from being performed: curl 8.22.0 has named its <c>-o</c> file by then, so
    /// <c>%{filename_effective}</c> prints it (measured 2026-11-29, BL-6157). Does nothing for the transfer whose
    /// own <c>-D</c> file it was, which curl never named a file for, nor when no file abandoned the batch.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    private void NoteAbandonedForUnopenedFile(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        if (state.HeaderFileCouldNotBeOpened || (stateWhoseHeaderFileAbandonedFirstBatch ?? stateWhoseSetupAbandonedFirstBatch) is null)
        {
            return;
        }

        state.AbandonedForAnUnopenedFile = true;
        state.OutputFileName = NamedOutputFileOf(options, transfer);
    }

    /// <summary>
    /// Opens a <c>-T</c> file to learn its size, for the <c>--libcurl</c> source, and closes it. One kept open from
    /// set-up is not opened again: it cannot be sought, as a named pipe cannot, and so has no size. One kept open
    /// from sizing before the trace file opened is taken (<see cref="OpenUploadFileAsync" />) and closed.
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="uploadFile">The <c>-T</c> value, or <see langword="null" />.</param>
    /// <returns>
    /// The size, zero for a file that cannot be sought; <see langword="null" /> for no upload, standard input, a file
    /// kept open from set-up or one that cannot be opened.
    /// </returns>
    private async Task<long?> UploadFileSizeAsync(RunningTransferState state, string? uploadFile)
    {
        if (uploadFile is null || UploadUrl.IsStandardInput(uploadFile) || state.UploadKeptFromSetup is not null)
        {
            return null;
        }

        FileOpenResult opened = await OpenUploadFileAsync(uploadFile).ConfigureAwait(false);
        if (opened.Content is not { } content)
        {
            return null;
        }

        await content.DisposeAsync().ConfigureAwait(false);
        return opened.Length;
    }

    /// <summary>
    /// Gives the URL a transfer that was never performed would have transferred: resolved as
    /// <see cref="TryResolveTransferUrl" /> does, or, for a <c>-T</c> URL that cannot be parsed, only given a scheme.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The URL.</returns>
    private static string UnperformedTransferUrlOf(CommandLineOptions options, UrlTransfer transfer) =>
        TryResolveTransferUrl(options, transfer.Url, transfer.UploadFile, out string transferUrl)
            ? transferUrl
            : UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol);
}
