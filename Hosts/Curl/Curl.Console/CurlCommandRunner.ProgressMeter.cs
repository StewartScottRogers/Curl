using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// The progress meter and the -# progress bar.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Makes the current transfer's progress sink, on the runner's clock, with a
    /// <see cref="ProgressBarRecorder" /> for its <see cref="RunningTransferState.ProgressBar" /> when
    /// <see cref="ShowsProgressBar" /> says the bar is shown, and
    /// <see cref="WriteProgressMeterLive" /> as its live writer when
    /// <see cref="ShowsProgressMeter" /> says the meter is.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="toStandardOutput">Whether the transfer writes its body to standard output.</param>
    private void StartTransferProgress(CommandLineOptions options, long? resumeFrom, bool toStandardOutput)
    {
        RunningTransferState state = Running;
        state.ProgressBar = ShowsProgressBar(options, toStandardOutput)
            ? new ProgressBarRecorder(timeProvider, resumeFrom ?? 0, terminalColumns)
            : null;
        state.Progress = new TransferProgressRecorder(
            timeProvider,
            state.ProgressBar,
            ShowsProgressMeter(options, toStandardOutput) ? statusText => WriteProgressMeterLive(state, resumeFrom, statusText) : null,
            eventStandardError,
            state.ParallelProgress);
    }

    /// <summary>
    /// Writes status-line text the handler's reports drew to standard error while the transfer
    /// runs, after the meter's header lines when they are not yet written, and flushes it. The
    /// write is synchronous because <see cref="ITransferProgress" /> reports are.
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="statusText">The status lines, each starting with a carriage return.</param>
    private void WriteProgressMeterLive(RunningTransferState state, long? resumeFrom, string statusText)
    {
        StringBuilder text = new();
        foreach (string headerLine in TakeProgressMeterHeaderLines(state, resumeFrom))
        {
            text.Append(headerLine).Append(Environment.NewLine);
        }

        standardError.Write(Encoding.UTF8.GetBytes(text.Append(statusText).ToString()));
        standardError.Flush();
    }

    /// <summary>
    /// Writes curl's progress for a finished transfer. Under <c>-#</c>, when the transfer's
    /// <see cref="RunningTransferState.ProgressBar" /> is set, that is everything the bar drew, the last call of a
    /// successful transfer included, and no newline: curl writes that after the transfer's
    /// failure lines (task BL-132). Otherwise it is the progress meter, when
    /// <see cref="ShowsProgressMeter" /> says it is shown: its header lines, then the status
    /// lines its <see cref="RunningTransferState.Progress" /> drew, each starting with a carriage return, then
    /// one newline, as curl 8.21.0 does (task BL-131); under <c>-L</c>, one such line per hop
    /// (task BL-277). The header lines and status lines <see cref="WriteProgressMeterLive" />
    /// already wrote while the transfer ran are not written again (task BL-383).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="result">
    /// The transfer's result; the meter follows a success, a <c>-f</c> failure
    /// (<see cref="CurlExitCode.HttpReturnedError" />), and any failure after the handler
    /// reported the transfer past connect or open (<see cref="RunningTransferState.Progress" />), which
    /// curl 8.21.0 reports after the meter (task BL-130).
    /// </param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="toStandardOutput">Whether the transfer wrote its body to standard output.</param>
    /// <returns><paramref name="result" />, unchanged.</returns>
    private async Task<TransferResult> WriteProgressAsync(
        CommandLineOptions options,
        TransferResult result,
        long? resumeFrom,
        bool toStandardOutput)
    {
        RunningTransferState state = Running;
        if (state.ProgressBar is { } progressBar)
        {
            progressBar.Finish(result.IsSuccess, result.BytesTransferred);
            await WriteErrorTextAsync(progressBar.Drawn).ConfigureAwait(false);

            return result;
        }

        if (EndsWithProgressMeter(options, result, state, toStandardOutput))
        {
            FinishTransferProgress(state, result);
            await WriteMeterEndAsync(state, resumeFrom, FailsInProxyTunnelBeforeStarting(result, state)).ConfigureAwait(false);
        }

        // Every transfer runs after TransferEachUrlAsync has opened the event output.
        eventStandardError!.Release();

        return result;
    }

    /// <summary>
    /// Writes the progress meter's header lines not yet written and the lines that end it. A
    /// <c>-T .</c> upload's status lines get no newline after them: curl 8.22.0 reads that
    /// standard input under its own progress callback, which keeps <c>Curl_pgrsDone</c> from
    /// writing one (upstream test1498, BL-2170). Nor do those of a transfer that failed in a
    /// proxy's CONNECT tunnel before it started: curl writes its <c>curl: (N)</c> line straight
    /// after the zero line (measured, BL-6131).
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="failedInProxyTunnel">Whether <see cref="FailsInProxyTunnelBeforeStarting" /> holds.</param>
    /// <returns>A task that completes when the lines are written.</returns>
    private async Task WriteMeterEndAsync(RunningTransferState state, long? resumeFrom, bool failedInProxyTunnel)
    {
        IReadOnlyList<string> headerLines = TakeProgressMeterHeaderLines(state, resumeFrom);
        if (failedInProxyTunnel || (state.UploadsFromStandardInputWithoutBlocking && state.OutputFileOpenWarning is null))
        {
            await WriteErrorLinesAsync(headerLines).ConfigureAwait(false);
            await WriteErrorTextAsync(state.Progress.TakeUnwrittenStatusLines()).ConfigureAwait(false);

            return;
        }

        await WriteErrorLinesAsync([.. headerLines, .. TakeMeterEndLines(state)]).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives the lines that end the progress meter: its status lines not yet written, each
    /// written with a newline after it. A held <c>-o</c> open warning of a body write that
    /// failed goes on the meter's row, before the meter's newline, as curl 8.21.0 prints it when
    /// the first write fails (BL-2040); one for an empty file created after a success stays held
    /// for after the newline (BL-1964, BL-2039).
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <returns>The status lines, or the status lines with the warning, then the meter's newline.</returns>
    private static string[] TakeMeterEndLines(RunningTransferState state)
    {
        string statusLines = state.Progress.TakeUnwrittenStatusLines();
        if (state.OutputFileOpenWarning is not { } warning || state.SucceededBeforeOutputFileCreationFailed)
        {
            return [statusLines];
        }

        state.OutputFileOpenWarning = null;

        return [statusLines + warning, string.Empty];
    }

    /// <summary>
    /// Tells whether a finished transfer writes its progress meter's end: after a success, after a
    /// <c>-f</c> failure (exit 22), after a failure once the handler reported the transfer
    /// started and after one in a proxy's CONNECT tunnel
    /// (<see cref="FailsInProxyTunnelBeforeStarting" />), when
    /// <see cref="ShowsProgressMeter" /> says the meter is shown.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="toStandardOutput">Whether the transfer wrote its body to standard output.</param>
    /// <returns><see langword="true" /> when the meter's end is written.</returns>
    private bool EndsWithProgressMeter(CommandLineOptions options, TransferResult result, RunningTransferState state, bool toStandardOutput) =>
        (result.IsSuccess || result.ExitCode == CurlExitCode.HttpReturnedError || state.Progress.HasTransferStarted
            || FailsInProxyTunnelBeforeStarting(result, state))
        && ShowsProgressMeter(options, toStandardOutput);

    /// <summary>
    /// Tells whether a transfer failed after its proxy CONNECT was sent or answered and before the
    /// handler reported it started: an unanswered or refused CONNECT, or a TLS handshake inside the
    /// tunnel that failed or timed out. curl draws its meter for these and never ends it.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns><see langword="true" /> when the transfer failed there.</returns>
    private static bool FailsInProxyTunnelBeforeStarting(TransferResult result, RunningTransferState state) =>
        !result.IsSuccess && !state.Progress.HasTransferStarted
        && (state.Progress.HasProxyConnectBeenSent || result.Report is { ProxyConnectResponseCode: not 0 });

    /// <summary>
    /// Makes the draws curl 8.21.0 makes as <paramref name="state" />'s transfer ends: a
    /// redirect hop's when <c>--max-redirs</c> refused to follow its redirect (exit 47), which
    /// curl draws like a followed hop (task BL-277), and the finished transfer's otherwise; a
    /// transfer whose empty <c>-o</c> file could not be created afterwards draws a success's
    /// done rows, as curl finishes its meter before it creates the file (BL-2039).
    /// </summary>
    /// <param name="state">The transfer's state, holding its progress sink.</param>
    /// <param name="result">The transfer's result.</param>
    private static void FinishTransferProgress(RunningTransferState state, TransferResult result)
    {
        // A redirect whose upload cannot be rewound, exit 65, ends its hop as a redirect does, so the rows hold the
        // bytes uploaded (measured with curl 8.24.0, BL-7246).
        if (result.ExitCode is CurlExitCode.TooManyRedirects or CurlExitCode.SendFailRewind)
        {
            state.Progress.FinishRedirectHop();
        }
        else
        {
            state.Progress.Finish(result.IsSuccess || result.WriteOutErrorMessage is not null || state.SucceededBeforeOutputFileCreationFailed);
        }
    }

    /// <summary>
    /// Gets the progress meter's header lines the first time the transfer writes its
    /// meter, and none after: curl 8.21.0 writes them once however many times <c>--retry</c>
    /// runs the transfer (measured 2026-09-27, BL-241 Notes).
    /// </summary>
    /// <param name="state">The transfer's state.</param>
    /// <param name="resumeFrom">
    /// The resolved <c>-C</c> offset, or <see langword="null" />; a <c>-T</c> upload under
    /// <c>-C -</c> (<see cref="RunningTransferState.UploadResumesFromUnknownOffset" />) names
    /// <see cref="ProgressMeterLines.UnknownUploadOffset" /> instead.
    /// </param>
    /// <returns>The header lines, or none when they were already written.</returns>
    private static IReadOnlyList<string> TakeProgressMeterHeaderLines(RunningTransferState state, long? resumeFrom)
    {
        long? meterResumeFrom = state.UploadResumesFromUnknownOffset ? ProgressMeterLines.UnknownUploadOffset : resumeFrom;
        IReadOnlyList<string> headerLines = state.ProgressMeterHeaderWritten ? [] : ProgressMeterLines.HeaderLines(meterResumeFrom);
        state.ProgressMeterHeaderWritten = true;

        return headerLines;
    }

    /// <summary>
    /// Tells whether a transfer's progress meter is shown: when <see cref="ShowsProgress" />
    /// says progress is shown and <c>-#</c> did not ask for the bar instead.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="toStandardOutput">Whether the transfer wrote its body to standard output.</param>
    /// <returns><see langword="true" /> when the meter is shown.</returns>
    private bool ShowsProgressMeter(CommandLineOptions options, bool toStandardOutput) =>
        ShowsProgress(options, toStandardOutput) && !options.ProgressBar;

    /// <summary>
    /// Tells whether a transfer's <c>-#</c> bar is shown: when <see cref="ShowsProgress" />
    /// says progress is shown and <c>-#</c> asked for the bar.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="toStandardOutput">Whether the transfer writes its body to standard output.</param>
    /// <returns><see langword="true" /> when the bar is shown.</returns>
    private bool ShowsProgressBar(CommandLineOptions options, bool toStandardOutput) =>
        ShowsProgress(options, toStandardOutput) && options.ProgressBar;

    /// <summary>
    /// Tells whether a transfer shows progress, the meter or the <c>-#</c> bar: only when this
    /// runner writes it, never under <c>-s</c> (except for a <c>-T .</c> upload, which curl 8.22.0 still draws it for, CGR-176) or <c>--no-progress-meter</c>, not for a body
    /// written to standard output when that is a terminal, and never under <c>-Z</c>, whose run draws
    /// one combined meter instead (<see cref="ParallelProgressMeter" />), as curl 8.21.0 does.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="toStandardOutput">Whether the transfer writes its body to standard output.</param>
    /// <returns><see langword="true" /> when progress is shown.</returns>
    private bool ShowsProgress(CommandLineOptions options, bool toStandardOutput) =>
        writesProgressMeter
        && parallelRun is null
        && !IsSilencedProgress(options)
        && !options.ProgressMeterOff
        && !(toStandardOutput && standardOutputIsTerminal);

    /// <summary>
    /// Tells whether <c>-s</c> silences progress: it does, except for a <c>-T .</c> upload of
    /// standard input, which curl 8.22.0 still draws the meter for (CGR-176).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <returns><see langword="true" /> when <c>-s</c> silences progress.</returns>
    private bool IsSilencedProgress(CommandLineOptions options) =>
        options.Silent && !Running.UploadsFromStandardInputWithoutBlocking;
}
