using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --retry: following the attempts of a transfer.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The pieces of one attempt the runner chose before connecting: the proxy and the running transfer's looked-up
    /// credentials, SSH options, <c>If-None-Match</c> lines and alt-svc cache, beside the range, offset, form body
    /// and upload given, each read at the <c>--limit-rate</c> (<see cref="SendRateLimited(CommandLineOptions, Stream?)" />).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">
    /// The URL transferred: a <c>file://</c> upload is handed over unlimited, as curl 8.24.0 copies
    /// the whole <c>-T</c> file whatever the <c>--limit-rate</c> (<c>sendf: avoid truncating rate-limited file
    /// uploads</c>, BL-6769).
    /// </param>
    /// <param name="range">The parsed <c>-r</c> range, or <see langword="null" />.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset the attempt resumes from, or <see langword="null" />.</param>
    /// <param name="formBody">The <c>-F</c> body, or <see langword="null" />.</param>
    /// <param name="upload">The <c>-T</c> source, or <see langword="null" />.</param>
    /// <param name="proxy">The proxy chosen, or <see langword="null" /> to connect directly.</param>
    /// <returns>The pieces.</returns>
    private EngineToolTransferInputs AttemptInputsOf(CommandLineOptions options, CurlUrl url, ByteRange? range, long? resumeFrom, HttpRequestBody? formBody, Stream? upload, ProxyEndpoint? proxy)
    {
        RunningTransferState state = Running;
        // Only a form built as a stream can be read at the rate; a form held in memory is sent as it is.
        HttpRequestBody? sentFormBody = formBody is StreamBody streamBody
            ? streamBody with { Content = SendRateLimited(options, streamBody.Content) }
            : formBody;
        return new(proxy, state.LookedUpCredentials, state.Ssh, state.IfNoneMatchHeaders, range, resumeFrom, sentFormBody, url.Scheme == "file" ? upload : SendRateLimited(options, upload), state.AltSvc);
    }

    /// <summary>
    /// Holds the reads of <paramref name="upload" /> at the <c>--limit-rate</c> with a
    /// <see cref="RateLimitedUploadStream" /> on the runner's clock, as curl 8.22.0 sends a request body
    /// no faster than it (<c>CURLOPT_MAX_SEND_SPEED_LARGE</c>, AF-0300, ADR-0745); a rate of zero, like
    /// no rate, sets no limit.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="upload">The <c>-T</c> or <c>-F</c> source, or <see langword="null" /> for none.</param>
    /// <returns>The limited stream, or <paramref name="upload" /> when there is no limit or no upload.</returns>
    [return: NotNullIfNotNull(nameof(upload))]
    private Stream? SendRateLimited(CommandLineOptions options, Stream? upload) =>
        upload is not null && options.LimitRate is > 0 and long bytesPerSecond
            ? RateLimitedUploadStream.Over(upload, bytesPerSecond, timeProvider)
            : upload;

    /// <summary>
    /// Performs one transfer through <paramref name="follower" />, run again by
    /// <see cref="TransferRetrier" /> under <c>--retry</c> (<see cref="RetryPolicyMapping" />),
    /// each attempt with outputs and progress of its own.
    /// </summary>
    /// <param name="follower">Performs each attempt, following redirects under <c>-L</c>.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">
    /// What each attempt is built from, on the transfer's current <see cref="RunningTransferState.Progress" />;
    /// read for the first attempt and again after each retried one's lines are written.
    /// </param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="outputFile">
    /// The <c>-o</c> file, whose retried attempt's bytes are kept or cut back
    /// (<see cref="AttemptBytesKeptForResume" />); <see langword="null" /> when the body goes
    /// to standard output, where every attempt's body stays, as curl 8.21.0 leaves it.
    /// </param>
    /// <returns>The result of the attempt not retried.</returns>
    /// <remarks>
    /// Every transfer performs its attempts through one <c>Libcurl</c> <see cref="Libcurl.Easy.CurlEasy" /> of
    /// the runner's <see cref="engine" /> (ADR-0552, ADR-0624), whose options are the option group's
    /// (<see cref="EasyOptionsFromCommandLine.EasyOptionsOf" />) and which builds each attempt's context itself from
    /// them and the runner's hooks (BL-2394); a <c>-Z</c> transfer's handle performs through the run's
    /// <see cref="ParallelRun.Transfers" /> multi handle (ADR-0628).
    /// </remarks>
    private async Task<TransferResult> FollowRetryingAsync(
        RedirectFollower follower,
        CommandLineOptions options,
        TransferAttemptPieces attempt,
        long? resumeFrom,
        DeferredOutputFileStream? outputFile)
    {
        ToolEasyHandle easy = engine.EasyInit();
        await using (easy.ConfigureAwait(false))
        {
            if (SetUpToolEasy(easy, options, attempt) is { } setoptFailure)
            {
                _ = setoptFailures.TryAdd(setoptFailure, true);
                return setoptFailure;
            }

            TransferResult result = await FollowRetryingThroughAsync(easy, follower, options, attempt, resumeFrom, outputFile).ConfigureAwait(false);
            if (options.WriteOut is not null)
            {
                Running.EasyWriteOutInfo = EasyHandleWriteOutInfo.Read(easy.Easy, easy.Hooks.LastResult);
            }

            return result;
        }
    }

    /// <summary>
    /// Performs one transfer's attempts, as <see cref="FollowRetryingAsync" /> describes, each through
    /// <paramref name="easy" /> (<see cref="PerformThroughEasyAsync" />).
    /// </summary>
    /// <param name="easy">The transfer's easy handle.</param>
    /// <param name="follower">Performs each attempt, following redirects under <c>-L</c>.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">What each attempt is built from.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="outputFile">The <c>-o</c> file, or <see langword="null" /> when the body goes to standard output.</param>
    /// <returns>The result of the attempt not retried.</returns>
    private async Task<TransferResult> FollowRetryingThroughAsync(
        ToolEasyHandle easy,
        RedirectFollower follower,
        CommandLineOptions options,
        TransferAttemptPieces attempt,
        long? resumeFrom,
        DeferredOutputFileStream? outputFile)
    {
        long? attemptResumeFrom = resumeFrom;
        TransferContext transfer = new()
        {
            Url = attempt.Url,
            Output = Stream.Null,
            TimeProvider = timeProvider,
            DiagnosticLog = diagnosticLog,
            CancellationToken = Running.AbortToken,
        };
        bool retried = false;
        Task retryLinesWritten = Task.CompletedTask;
        TransferRetrier retrier = new(async _ =>
        {
            await retryLinesWritten.ConfigureAwait(false);
            await (Running.HostSlot?.ReenterAsync() ?? Task.CompletedTask).ConfigureAwait(false);
            transferPerformer.RecordSerialAttemptStart(runsInParallel: parallelRun is not null);
            if (retried)
            {
                StartTransferProgress(options, attemptResumeFrom, toStandardOutput: outputFile is null);
            }

            TransferResult attemptResult = await PerformThroughEasyAsync(easy, follower, attempt, attemptResumeFrom).ConfigureAwait(false);
            return outputFile is null ? attemptResult : await outputFile.EndAttemptAsync(attemptResult).ConfigureAwait(false);
        });

        TransferResult result = await retrier
            .RunAsync(
                transfer,
                RetryPolicyMapping.FromCommandLine(options),
                (attemptResult, warning) =>
                {
                    retried = true;
                    Running.RetryCount++;
                    Running.HostSlot?.LeaveForRetry();
                    transferPerformer.TakeNextAttemptIds(Running, UsedAConnection(attemptResult));
                    long? retriedResumeFrom = attemptResumeFrom;
                    long keptBytes = AttemptBytesKeptForResume(options, attemptResult, attempt.Url.Scheme, retriedResumeFrom, outputFile);
                    attemptResumeFrom = keptBytes > 0 ? retriedResumeFrom.GetValueOrDefault() + keptBytes : retriedResumeFrom;
                    Running.ParallelProgress?.ResetForRetry(keptBytes);
                    retryLinesWritten = WriteRetryLinesAsync(options, attemptResult, warning, new RetriedAttemptOffsets(retriedResumeFrom, attemptResumeFrom), outputFile);
                },
                (_, warning) => Running.AbandonedRetryWarning = warning)
            .ConfigureAwait(false);
        await retryLinesWritten.ConfigureAwait(false);

        return result;
    }

    /// <summary>
    /// Writes what curl 8.21.0 prints for an attempt <c>--retry</c> runs again, and readies the
    /// next attempt: the attempt's progress, its failure lines unless <c>-s</c> was given
    /// without <c>-S</c>, then the retry warning unless <c>-s</c> was given, whether or not with
    /// <c>-S</c> (measured 2026-09-27, BL-241 Notes). The attempt's <c>-o</c> bytes are then kept
    /// or cut back (<see cref="KeepOrThrowAwayAttemptBytesAsync" />); the next attempt gets fresh
    /// progress once the retry wait is over (<see cref="FollowRetryingThroughAsync" />).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The attempt's result.</param>
    /// <param name="warning">The retry warning, unwrapped.</param>
    /// <param name="offsets">The <c>-C</c> offsets the retried attempt and the next one resume from.</param>
    /// <param name="outputFile">The <c>-o</c> file, or <see langword="null" /> for standard output.</param>
    /// <returns>A task that completes when the lines are written.</returns>
    private async Task WriteRetryLinesAsync(
        CommandLineOptions options,
        TransferResult attempt,
        string warning,
        RetriedAttemptOffsets offsets,
        DeferredOutputFileStream? outputFile)
    {
        bool toStandardOutput = outputFile is null;
        if (outputFile is not null)
        {
            attempt = await SettleRetriedOutputFileAsync(options, attempt, outputFile).ConfigureAwait(false);
        }

        await WriteProgressAsync(options, attempt, offsets.Retried, toStandardOutput).ConfigureAwait(false);
        if (ShowsErrors(options) && attempt.ErrorMessage is not null)
        {
            await WriteFailureLinesAsync(attempt).ConfigureAwait(false);
        }

        await WriteWarningUnlessSilentAsync(options, warning).ConfigureAwait(false);
        if (outputFile is not null)
        {
            await KeepOrThrowAwayAttemptBytesAsync(options, attempt, outputFile, keeps: offsets.Next != offsets.Retried || outputFile.HoldsUnrepeatableBytes).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Reports a retried attempt whose <c>-o</c> file could not be opened as curl 8.21.0 does, for
    /// that attempt and not only the last: its <c>Warning: Failed to open the file</c> line unless
    /// <c>-s</c> was given, and the attempt's result made <c>client returned ERROR on write of N
    /// bytes</c>. With <c>-OJ --output-dir</c> naming a file, curl printed both for each of the two
    /// attempts, N being the <c>Content-Disposition</c> line's length, then the body's (measured
    /// 2026-10-09, upstream test 3036, BL-1849 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The handler's result for the retried attempt.</param>
    /// <param name="outputFile">The <c>-o</c> file.</param>
    /// <returns>The attempt's result as the file settles it (<see cref="DeferredOutputFileStream.SettleRetriedAttempt" />).</returns>
    private async Task<TransferResult> SettleRetriedOutputFileAsync(CommandLineOptions options, TransferResult attempt, DeferredOutputFileStream outputFile)
    {
        (TransferResult settled, string? warning) = outputFile.SettleRetriedAttempt(attempt);
        if (!options.Silent && warning is not null)
        {
            await WriteErrorLineAsync(warning).ConfigureAwait(false);
        }

        return settled;
    }

    /// <summary>
    /// Keeps a retried attempt's <c>-o</c> bytes for the next attempt to resume after, or cuts the
    /// file back, as curl 8.21.0's <c>retrycheck</c> does, noting either under <c>-v</c> or a
    /// <c>--trace</c> option without <c>-s</c> when the attempt wrote any: <c>Note: Keeping 5 bytes</c> or
    /// <c>Note: Throwing away 5 bytes</c> (measured 2026-10-03, BL-1402 Context). Only body bytes
    /// count, as curl's <c>outs-&gt;bytes</c> does: an attempt that wrote nothing but <c>-i</c>
    /// header lines leaves the file as it is, so test1633's and test1634's heads all stay, and
    /// one that wrote a body is cut back, its header lines too (measured 2026-10-10, BL-2008 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The retried attempt's result.</param>
    /// <param name="outputFile">The <c>-o</c> file.</param>
    /// <param name="keeps">
    /// Whether the attempt's bytes are kept: for a resume (<see cref="AttemptBytesKeptForResume" />), or because the
    /// next attempt cannot fetch them again (<see cref="DeferredOutputFileStream.HoldsUnrepeatableBytes" />, ADR-1692).
    /// </param>
    /// <returns>A task that completes when the note is written.</returns>
    private async Task KeepOrThrowAwayAttemptBytesAsync(CommandLineOptions options, TransferResult attempt, DeferredOutputFileStream outputFile, bool keeps)
    {
        long bytes = AttemptBodyBytesWritten(options, attempt, outputFile);
        if (keeps)
        {
            outputFile.KeepForRetry();
        }
        else if (bytes > 0)
        {
            outputFile.TruncateForRetry();
        }
        else
        {
            outputFile.LeaveForRetry();
        }

        if (bytes > 0 && ToolNotes.AreWritten(options))
        {
            string note = string.Create(CultureInfo.InvariantCulture, $"{(keeps ? "Keeping" : "Throwing away")} {bytes} bytes");
            await WriteErrorPiecesAsync(WarningLineWrapper.WrapNoteText(note, terminalColumns)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Works out how many body bytes the <c>-o</c> file holds past where a retry would cut it back:
    /// <see cref="DeferredOutputFileStream.AttemptBytesWritten" /> less the header lines <c>-i</c>
    /// or <c>-I</c> wrote there, which <see cref="TransferReport.HeaderSize" /> counts.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The retried attempt's result.</param>
    /// <param name="outputFile">The <c>-o</c> file.</param>
    /// <returns>The body bytes, never below zero.</returns>
    private static long AttemptBodyBytesWritten(CommandLineOptions options, TransferResult attempt, DeferredOutputFileStream outputFile)
    {
        long headerLines = options.ShowHeaders || options.NoBody ? attempt.Report?.HeaderSize ?? 0 : 0;
        return Math.Max(0, outputFile.AttemptBytesWritten - headerLines);
    }

    /// <summary>
    /// Works out how many of a retried attempt's <c>-o</c> bytes curl 8.21.0 keeps for the next
    /// attempt to resume after (<c>is_outfile_auto_resumable</c> and <c>retrycheck</c> in
    /// <c>src/tool_operate.c</c>): all of them when <c>-C -</c> was given without <c>-X</c>, the
    /// attempt wrote some and did not fail with exit 23 or 33, and it was an <c>http</c> or
    /// <c>https</c> <c>GET</c> answered <c>206</c> to a resume or <c>200</c> with
    /// <c>Accept-Ranges: bytes</c>; otherwise none.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The retried attempt's result.</param>
    /// <param name="scheme">The transfer's scheme, in lower case.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset the attempt resumed from, or <see langword="null" />.</param>
    /// <param name="outputFile">The <c>-o</c> file, or <see langword="null" /> for standard output.</param>
    /// <returns>The bytes kept, or zero.</returns>
    private static long AttemptBytesKeptForResume(
        CommandLineOptions options,
        TransferResult attempt,
        string scheme,
        long? resumeFrom,
        DeferredOutputFileStream? outputFile) =>
        outputFile is not null && IsAutoResumable(options, attempt) && IsHttpScheme(scheme) && TakesTheResume(attempt.Report, resumeFrom)
            ? outputFile.AttemptBytesWritten
            : 0;

    /// <summary>
    /// Tells whether curl 8.24.0's <c>is_outfile_auto_resumable</c> lets a retried attempt resume:
    /// <c>-C -</c> without <c>-X</c> and without <c>--compressed</c> (bytes of an encoded body
    /// cannot be resumed, BL-6796), and an attempt that did not fail with exit 23 or 33.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="attempt">The retried attempt's result.</param>
    /// <returns><see langword="true" /> when the attempt may be resumed.</returns>
    private static bool IsAutoResumable(CommandLineOptions options, TransferResult attempt) =>
        options.ResumeFromOutputSize
        && options.RequestMethod is null
        && !options.Compressed
        && attempt.ExitCode != CurlExitCode.WriteError
        && attempt.ExitCode != CurlExitCode.RangeError;

    /// <summary>
    /// Tells whether an attempt's response lets the next attempt resume: a <c>GET</c> answered
    /// <c>206</c> to a request that resumed, or <c>200</c> with <c>Accept-Ranges: bytes</c>.
    /// </summary>
    /// <param name="report">The attempt's report, or <see langword="null" /> when it made none.</param>
    /// <param name="resumeFrom">The <c>-C</c> offset the attempt resumed from, or <see langword="null" />.</param>
    /// <returns><see langword="true" /> when the server takes ranges.</returns>
    private static bool TakesTheResume(TransferReport? report, long? resumeFrom) =>
        report is { Method: "GET" }
        && (report.ResponseCode == 206 ? resumeFrom > 0 : report.ResponseCode == 200 && AcceptsByteRanges(report));

    /// <summary>Tells whether a response carries <c>Accept-Ranges: bytes</c>.</summary>
    /// <param name="report">The attempt's report.</param>
    /// <returns><see langword="true" /> when the header says <c>bytes</c>.</returns>
    private static bool AcceptsByteRanges(TransferReport report) =>
        report.ResponseHeaders.Any(header =>
            header.Key.Equals("Accept-Ranges", StringComparison.OrdinalIgnoreCase)
            && header.Value.Trim().Equals("bytes", StringComparison.OrdinalIgnoreCase));

    /// <summary>The <c>-C</c> offsets a retried attempt resumed from and the next attempt resumes from.</summary>
    /// <param name="Retried">The retried attempt's offset, or <see langword="null" />.</param>
    /// <param name="Next">The next attempt's offset: past the retried attempt's bytes when they are kept.</param>
    private readonly record struct RetriedAttemptOffsets(long? Retried, long? Next);

    /// <summary>
    /// Writes a warning line, such as a <see cref="TransferRetrier" /> one, wrapped as every <c>Warning: </c>
    /// line is, unless <c>-s</c> was given: curl 8.21.0 prints none under <c>-s</c> or
    /// <c>-sS</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="warning">The warning, unwrapped.</param>
    /// <returns>A task that completes when the line is written, or at once under <c>-s</c>.</returns>
    private Task WriteWarningUnlessSilentAsync(CommandLineOptions options, string warning) =>
        options.Silent ? Task.CompletedTask : WriteErrorLineAsync(warning);
}
