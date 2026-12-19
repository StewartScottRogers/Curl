using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyTransferOptions = Curl.Api.Options.Behaviour.EasyTransferOptions;

namespace Curl.Console;

// Transferring into an output file.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Performs one transfer whose output is the <paramref name="target" /> file.
    /// </summary>
    /// <param name="follower">Performs the transfer with the handler for its scheme, following redirects under <c>-L</c>.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL.</param>
    /// <param name="target">The file, as <see cref="ResolveOutputFile" /> resolved it.</param>
    /// <param name="range">The parsed <c>-r</c> range, or <see langword="null" />.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <param name="formBody">The <c>-F</c> body, or <see langword="null" /> without <c>-F</c>.</param>
    /// <param name="upload">The <c>-T</c> source, or <see langword="null" /> without <c>-T</c>.</param>
    /// <param name="proxy">The proxy chosen for the transfer, or <see langword="null" /> to connect directly.</param>
    /// <returns>
    /// The transfer's result. A transfer that resumes past byte zero opens the file for
    /// appending before it starts, as curl 8.21.0 does; when that open fails the result is
    /// <see cref="ReportCannotOpenForResumeAsync" />'s, and nothing is transferred. Under
    /// <c>-R</c> a success then stamps the closed file, under the name <c>-J</c> gave it if it
    /// gave one, with the source's time.
    /// </returns>
    private async Task<TransferResult> TransferToOutputFileAsync(
        RedirectFollower follower,
        CommandLineOptions options,
        CurlUrl url,
        OutputFileTarget target,
        ByteRange? range,
        long? resumeFrom,
        Stream? headerOutput,
        HttpRequestBody? formBody,
        Stream? upload,
        ProxyEndpoint? proxy)
    {
        DeferredOutputFileStream output = CreateOutputFileStream(options, target.Path, resumeFrom);
        Running.OutputFile = output;
        TransferResult completed;
        try
        {
            completed = await TransferIntoOutputFileAsync(
                    follower,
                    options,
                    url,
                    output,
                    HeaderOutputWatcher(options, target, output),
                    range,
                    resumeFrom,
                    headerOutput,
                    formBody,
                    upload,
                    proxy)
                .ConfigureAwait(false);
        }
        finally
        {
            // Also when -Z --fail-early aborts it: its report names the file and --remove-on-error deletes it (BL-3702).
            Running.OutputFileName = output.Path;
            Running.OpenedOutputFile = output.IsOpen ? output.Path : null;
        }

        await FinishOutputFileAsync(options, output, url, completed).ConfigureAwait(false);

        return completed;
    }

    /// <summary>
    /// Applies the after-transfer file options in curl 8.21.0's order: <c>--xattr</c>'s attributes
    /// (<see cref="WriteRequestedExtendedAttributesAsync" />), then, under <c>-R</c>, the source's
    /// time on a successful transfer whose result carries one and which opened or created the file;
    /// a 304 or an unmet time condition leaves an existing file's time alone, as curl 8.24.0 does (BL-6783).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="output">The output file's stream, closed.</param>
    /// <param name="url">The transfer's URL.</param>
    /// <param name="completed">The transfer's result.</param>
    /// <returns>A task that completes when both are done.</returns>
    private async Task FinishOutputFileAsync(
        CommandLineOptions options,
        DeferredOutputFileStream output,
        CurlUrl url,
        TransferResult completed)
    {
        await WriteRequestedExtendedAttributesAsync(options, output, url, completed).ConfigureAwait(false);
        if (options.RemoteTime && completed.IsSuccess && output.IsOpen && completed.SourceLastWriteUnixSeconds is { } sourceLastWriteUnixSeconds)
        {
            await StampOutputFileTimeAsync(options, output.Path, sourceLastWriteUnixSeconds).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates the stream that opens <paramref name="path" /> on its first write: for appending
    /// when the transfer resumes past byte zero, as curl opens the file <c>"ab"</c> then, and
    /// truncated otherwise, or kept and numbered under <c>--no-clobber</c>.
    /// </summary>
    /// <param name="options">The accepted command line, whose <c>--clobber</c> choice the stream takes.</param>
    /// <param name="path">The output file.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <returns>The stream, not yet opened.</returns>
    private DeferredOutputFileStream CreateOutputFileStream(CommandLineOptions options, string path, long? resumeFrom) =>
        new(fileSystem, path, resumeFrom is > 0 ? FileWriteMode.Append : FileWriteMode.Truncate, options.Clobber, OutputPaths.OpenUnderRawBytes, maxNoClobberNumber, OperatingSystem.IsWindows());

    /// <summary>
    /// Gives the wrapper that puts a <see cref="RemoteHeaderNameStream" /> in front of the
    /// transfer's header output, when <paramref name="target" /> takes its name from
    /// <c>Content-Disposition</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="target">The output file as resolved before the transfer.</param>
    /// <param name="output">The output file's stream, which the header's name opens.</param>
    /// <returns>The wrapper, or <see langword="null" /> when the file keeps its name.</returns>
    private Func<Stream?, Stream>? HeaderOutputWatcher(
        CommandLineOptions options,
        OutputFileTarget target,
        DeferredOutputFileStream output) =>
        target.TakesContentDispositionName
            ? chosen => new RemoteHeaderNameStream(output, chosen, name => RemoteHeaderNamePath(options, Running, name))
            : null;

    /// <summary>
    /// Names the file a <c>Content-Disposition</c> <c>filename=</c> value opens. A value with nothing but
    /// white space (never an empty one: curl 8.24.0 treats that as no filename) leaves curl no name to extract, so it is remembered in
    /// <see cref="RunningTransferState.RemoteHeaderNameWasBlank" /> for <see cref="TransferIntoOutputFileAsync" /> to end the run,
    /// and the transfer stops with an <see cref="IOException" /> before any file is opened (BL-5016).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer whose header named the file.</param>
    /// <param name="name">The header's file name.</param>
    /// <returns>The path to open.</returns>
    /// <exception cref="IOException">The name is blank.</exception>
    private string RemoteHeaderNamePath(CommandLineOptions options, RunningTransferState transfer, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            transfer.RemoteHeaderNameWasBlank = true;
            throw new IOException("The Content-Disposition file name is blank.");
        }

        return RemoteNamePath(options, name);
    }

    /// <summary>
    /// Performs one transfer into <paramref name="output" /> and closes the file.
    /// </summary>
    /// <param name="follower">Performs the transfer with the handler for its scheme, following redirects under <c>-L</c>.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL.</param>
    /// <param name="output">The output file, not yet opened; closed here.</param>
    /// <param name="watchHeaderOutput">
    /// Wraps the transfer's header output in a <see cref="RemoteHeaderNameStream" /> under
    /// <c>-J</c>, or <see langword="null" />.
    /// </param>
    /// <param name="range">The parsed <c>-r</c> range, or <see langword="null" />.</param>
    /// <param name="resumeFrom">The resolved <c>-C</c> offset, or <see langword="null" />.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <param name="formBody">The <c>-F</c> body, or <see langword="null" /> without <c>-F</c>.</param>
    /// <param name="upload">The <c>-T</c> source, or <see langword="null" /> without <c>-T</c>.</param>
    /// <param name="proxy">The proxy chosen for the transfer, or <see langword="null" /> to connect directly.</param>
    /// <returns>The transfer's result, as <see cref="TransferToOutputFileAsync" /> describes it.</returns>
    private async Task<TransferResult> TransferIntoOutputFileAsync(
        RedirectFollower follower,
        CommandLineOptions options,
        CurlUrl url,
        DeferredOutputFileStream output,
        Func<Stream?, Stream>? watchHeaderOutput,
        ByteRange? range,
        long? resumeFrom,
        Stream? headerOutput,
        HttpRequestBody? formBody,
        Stream? upload,
        ProxyEndpoint? proxy)
    {
        await using (output.ConfigureAwait(false))
        {
            if (resumeFrom is > 0 && !await output.TryOpenNowAsync().ConfigureAwait(false))
            {
                return await ReportCannotOpenForResumeAsync(options, output.Path).ConfigureAwait(false);
            }

            EasyTransferOptions transferOptions = TransferOptionsOf(options, upload);
            AttemptUploadRewinder rewinder = new(upload, formBody);
            TransferResult fileResult = await FollowRetryingAsync(
                    follower,
                    options,
                    new TransferAttemptPieces(
                        url,
                        transferOptions,
                        () => new EngineToolTransferOutputs(RateLimited(options, url, FlushedEachWriteUnderNoBuffer(options, output)), headerOutput, watchHeaderOutput),
                        attemptResumeFrom =>
                        {
                            rewinder.Rewind();
                            return AttemptInputsOf(options, url, range, attemptResumeFrom, formBody, upload, proxy);
                        }),
                    resumeFrom,
                    output)
                .ConfigureAwait(false);
            if (Running.RemoteHeaderNameWasBlank)
            {
                Running.RemoteHeaderNameWasBlank = false;
                return await RefuseRemoteNameExtractionAsync(options, RemoteNameUrlMalformedFailure).ConfigureAwait(false);
            }

            return await CompleteOutputFileAsync(options, output, fileResult).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Completes an <c>-o</c> file after its transfer and prints or holds its open-failure warning.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="output">The deferred output file.</param>
    /// <param name="fileResult">The transfer's result.</param>
    /// <returns>The result after the file is completed.</returns>
    private async Task<TransferResult> CompleteOutputFileAsync(CommandLineOptions options, DeferredOutputFileStream output, TransferResult fileResult)
    {
        TransferResult completed = await output.CompleteAsync(fileResult).ConfigureAwait(false);
        Running.SucceededBeforeOutputFileCreationFailed = fileResult.IsSuccess && !completed.IsSuccess;

        if (!options.Silent && output.OpenFailureWarning is { } warning)
        {
            await WriteOrHoldOutputFileOpenWarningAsync(warning).ConfigureAwait(false);
        }

        return completed;
    }

    /// <summary>
    /// Prints an <c>-o</c> file's <c>Warning: Failed to open the file</c> line now under <c>-#</c>,
    /// whose bar writes its newline after the failure lines, and otherwise holds it as
    /// <see cref="RunningTransferState.OutputFileOpenWarning" /> for
    /// <see cref="WriteProgressAndAbandonedRetryWarningAsync" /> to print after the progress
    /// meter's closing newline, where curl 8.21.0 prints it (AF-0145, BL-1964).
    /// </summary>
    /// <param name="warning">The warning line.</param>
    /// <returns>A task that completes when the line is written or held.</returns>
    private async Task WriteOrHoldOutputFileOpenWarningAsync(string warning)
    {
        if (Running.ProgressBar is not null)
        {
            await WriteErrorLineAsync(warning).ConfigureAwait(false);
            return;
        }

        Running.OutputFileOpenWarning = warning;
    }

    /// <summary>
    /// Prints curl's <c>curl: cannot open '&lt;path&gt;'</c> line for an <c>-o</c> file a
    /// resumed transfer could not open for appending, unless <c>-s</c> was given without
    /// <c>-S</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="outputFile">The file: the <c>-o</c> value, after <see cref="WindowsOutputFileNameSanitizer" /> on Windows.</param>
    /// <returns><see cref="CannotOpenForResumeFailure" />: exit 23 with <see cref="WriteReceivedDataFailedMessage" />.</returns>
    private async Task<TransferResult> ReportCannotOpenForResumeAsync(CommandLineOptions options, string outputFile)
    {
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync($"curl: cannot open '{outputFile}'", commandLineEchoEncoding).ConfigureAwait(false);
        }

        EndBeforeLibcurlIsSetUp();
        return CannotOpenForResumeFailure;
    }
}
