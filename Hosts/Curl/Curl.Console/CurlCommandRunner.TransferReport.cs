using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Running one transfer and reporting its outcome.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Runs one transfer: to its end without <c>-Z</c>, and under it as <see cref="StartInParallelAsync" /> does.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="exitCode">The exit code so far, kept under <c>-Z</c>, whose run decides its own.</param>
    /// <returns>The exit code so far, and whether the run ended.</returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> RunTransferAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        CurlExitCode exitCode)
    {
        if (parallelRun is { } run)
        {
            ReturnTransferIdOfTransferToSkip(options, transfer);
            return (exitCode, await StartInParallelAsync(run, dispatch, options, transfer).ConfigureAwait(false));
        }

        await WaitForTransferStartRateAsync(options).ConfigureAwait(false);
        transferPerformer.RecordSerialAttemptStart(runsInParallel: false);
        TransferResult result = await TransferAndReportAsync(dispatch, options, transfer).ConfigureAwait(false);

        // A transfer skipped for its --etag-save file is not reported, so it neither sets the exit code nor ends the run.
        return ReferenceEquals(result, EtagSaveFileSkippedTransfer)
            ? (exitCode, false)
            : (result.ExitCode, EndsTheRun(options, result));
    }

    /// <summary>
    /// Performs one transfer, then writes its failure lines, its <c>-w</c> output and the
    /// <c>-c</c> jar.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The transfer's result.</returns>
    private async Task<TransferResult> TransferAndReportAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer)
    {
        RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
        runningTransfer.Value = state;
        (TransferResult result, string givenUrl, string transferUrl) = await TransferUrlAsync(dispatch, options, transfer)
            .ConfigureAwait(false);
        if (ReferenceEquals(result, CannotCreateEtagDirectoryFailure) || NotesSkippedTransfer(options, transfer, result))
        {
            return result;
        }

        await ReportAsync(dispatch, options, transfer, state, result, givenUrl, transferUrl).ConfigureAwait(false);

        return result;
    }

    /// <summary>
    /// Tells whether <paramref name="result" /> is a transfer skipped for its <c>--etag-save</c> file, which is
    /// not reported and takes no <c>%{xfer_id}</c>; when it is, remembers its group for
    /// <see cref="ReportNoTransferPerformedAsync" /> and leaves its URL for the next group
    /// (<see cref="TakeOverUrlLeftBySkippedTransfer" />).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> for <see cref="EtagSaveFileSkippedTransfer" />.</returns>
    private bool NotesSkippedTransfer(CommandLineOptions options, UrlTransfer transfer, TransferResult? result)
    {
        if (!ReferenceEquals(result, EtagSaveFileSkippedTransfer))
        {
            return false;
        }

        lastSkippedTransferGroup = options;
        urlLeftBySkippedTransfer = (options, transfer.UrlNumber);
        transferPerformer.ReturnTransferId(transfer.TransferId);
        return true;
    }

    /// <summary>
    /// Writes a finished transfer's report: its failure lines, the <c>-#</c> bar's newline, the
    /// <c>--remove-on-error</c> removal, its <c>-w</c> output and its cleanup files
    /// (<see cref="WriteCleanupFilesAsync" />).
    /// </summary>
    /// <param name="dispatch">What the transfer went through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="givenUrl">The URL <c>%{url}</c> prints.</param>
    /// <param name="transferUrl">The URL transferred.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private async Task ReportAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult result,
        string givenUrl,
        string transferUrl)
    {
        runningTransfer.Value = state;
        anyTransferReported = true;
        LogTransferEnded(transfer, state, result);
        if (ShowsErrors(options) && HasFailureLinesToWrite(result))
        {
            await WriteFailureLinesAsync(result).ConfigureAwait(false);
        }

        if (state.AbandonedRetryWarning is { } abandonedRetryWarning)
        {
            await WriteWarningUnlessSilentAsync(options, abandonedRetryWarning).ConfigureAwait(false);
        }

        if (state.ProgressBar is { HasBeenCalled: true })
        {
            await WriteErrorLineAsync(string.Empty).ConfigureAwait(false);
        }

        await RemoveOutputFileOfFailedTransferAsync(options, result).ConfigureAwait(false);
        bool endsTheRun = EndsTheRun(options, result);
        standardOutputSwitchedToBinary |= SwitchesStandardOutputToBinary(options, transfer, result);
        bool standardOutputIsBinary = IsStandardOutputBinaryForWriteOut(
            options, transfer.UrlIndex, standardOutputSwitchedToBinary, endsTheRun);
        await WriteOutAsync(options, transfer, givenUrl, transferUrl, result, standardOutputIsBinary).ConfigureAwait(false);
        await WriteCleanupFilesAsync(dispatch, options, state, transferUrl, standardOutputIsBinary).ConfigureAwait(false);

        previousTransferResult = result;
    }

    /// <summary>
    /// Logs a transfer about to start: <c>info</c> <see cref="TransferDiagnosticLines.Started" />'s
    /// summary of its options, and marks the start its end line measures from.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    private void LogTransferStarted(CommandLineOptions options, UrlTransfer transfer)
    {
        Running.StartTimestamp = timeProvider.GetTimestamp();
        if (diagnosticLog.IsEnabled(DiagnosticLogLevel.Info))
        {
            string url = UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol);
            diagnosticLog.Write(
                DiagnosticLogLevel.Info,
                DiagnosticLogComponents.Runner,
                TransferDiagnosticLines.Started(transfer.TransferId, options, url, WritesToFile(options, transfer.UrlIndex)));
        }
    }

    /// <summary>
    /// Logs a transfer that has ended: <c>error</c> its failing exit code, then <c>info</c> its exit
    /// code, bytes and elapsed milliseconds.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="result">The transfer's result.</param>
    private void LogTransferEnded(UrlTransfer transfer, RunningTransferState state, TransferResult result)
    {
        if (!result.IsSuccess && diagnosticLog.IsEnabled(DiagnosticLogLevel.Error))
        {
            diagnosticLog.Write(DiagnosticLogLevel.Error, DiagnosticLogComponents.Runner, TransferDiagnosticLines.Failed(transfer.TransferId, result.ExitCode));
        }

        if (diagnosticLog.IsEnabled(DiagnosticLogLevel.Info))
        {
            diagnosticLog.Write(
                DiagnosticLogLevel.Info,
                DiagnosticLogComponents.Runner,
                TransferDiagnosticLines.Ended(transfer.TransferId, result, timeProvider.GetElapsedTime(state.StartTimestamp)));
        }
    }

    /// <summary>
    /// Under <c>--remove-on-error</c>, deletes the output file a failed transfer opened, as curl
    /// 8.21.0 does after the transfer's failure lines and before its <c>-w</c> output: under
    /// <c>-v</c> or a <c>--trace</c> option, unless <c>-s</c> (curl 8.22.0, BL-2173), standard error then gets
    /// <c>Note: Removed output file: &lt;file&gt;</c>, wrapped as a note is, and a file that
    /// cannot be deleted gets <c>Warning: Failed removing: &lt;file&gt;</c> unless <c>-s</c> was
    /// given, and off Windows one that is not a regular file, such as <c>/dev/null</c>, is left
    /// alone with <c>Warning: Skipping removal; not a regular file: &lt;file&gt;</c> unless
    /// <c>-s</c> was given (measured 2026-10-01, BL-752 Notes). A file the transfer never opened - a <c>-f</c> failure with no body written, a
    /// failed connect - is left as it is, even one there before the transfer (measured
    /// 2026-09-28, BL-494 Notes). The transfer's exit code and message are unchanged.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns>A task that completes when the file is dealt with.</returns>
    private async Task RemoveOutputFileOfFailedTransferAsync(CommandLineOptions options, TransferResult result)
    {
        if (result.IsSuccess || !options.RemoveOnError || Running.OpenedOutputFile is not { } openedFile)
        {
            return;
        }

        OutputFileRemoval removal = OutputPaths.RemoveFile(openedFile);
        if (removal != OutputFileRemoval.Removed)
        {
            await WriteWarningUnlessSilentAsync(options, RemovalWarningLine(removal, openedFile)).ConfigureAwait(false);
        }
        else if (ToolNotes.AreWritten(options))
        {
            await WriteErrorPiecesAsync(WarningLineWrapper.WrapNoteText($"Removed output file: {openedFile}", terminalColumns))
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Gives curl 8.21.0's warning for a <c>--remove-on-error</c> output file that was not removed.
    /// </summary>
    /// <param name="removal">What became of the file: not a regular file, or a failed delete.</param>
    /// <param name="file">The file.</param>
    /// <returns>The warning line.</returns>
    private static string RemovalWarningLine(OutputFileRemoval removal, string file) =>
        removal == OutputFileRemoval.NotRegularFile
            ? $"Warning: Skipping removal; not a regular file: {file}"
            : $"Warning: Failed removing: {file}";
}
