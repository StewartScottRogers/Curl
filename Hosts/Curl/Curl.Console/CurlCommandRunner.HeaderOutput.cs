using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -D / --dump-header: where the headers of a transfer go.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The <c>-D</c> value that sends the header lines to standard error, as curl 8.10.0 and later do.</summary>
    private const string StandardErrorHeaderFile = "%";

    /// <summary>Gets <see cref="processStandardError" /> through <see cref="writeGate" />, where <c>-D %</c> writes.</summary>
    private Stream GatedProcessStandardError => gatedProcessStandardError ??= writeGate.Guard(processStandardError);

    /// <summary>
    /// Performs <paramref name="transfer" /> with its <c>-o</c> file,
    /// sending its header lines where <c>-D</c> says: nowhere without <c>-D</c>, standard
    /// output for <c>-D -</c>, otherwise the named file.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="url">The URL to transfer: with its guessed scheme, or for a <c>-T</c> upload as <see cref="UploadTransferUrl" /> resolved it.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <returns>
    /// The transfer's result; <see cref="CannotOpenHeaderFileFailure" />, with nothing
    /// transferred, when the <c>-D</c> file cannot be opened.
    /// </returns>
    /// <remarks>
    /// The <c>-D</c> file is opened before the transfer starts and closed after it, as curl
    /// 8.21.0 does: truncated for the first transfer and appended to for each one after it, even
    /// one of the same glob (measured 2026-09-27, BL-240 Notes), and
    /// never renamed by <see cref="WindowsOutputFileNameSanitizer" />, which curl applies to
    /// <c>-o</c> names only.
    /// </remarks>
    private async Task<TransferResult> TransferWithHeaderOutputAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        string url,
        string? uploadFile)
    {
        string? headerFile = options.DumpHeaderFile;

        if (headerFile is null)
        {
            return await TransferAsync(dispatch, options, url, uploadFile, transfer, null).ConfigureAwait(false);
        }

        if (headerFile is StandardOutputHeaderFile or StandardErrorHeaderFile)
        {
            Stream headerStream = headerFile == StandardOutputHeaderFile ? GatedStandardOutput : GatedProcessStandardError;
            return await TransferReportingHeaderWriteFailureAsync(dispatch, options, url, uploadFile, transfer, headerFile, headerStream)
                .ConfigureAwait(false);
        }

        return await TransferWithHeaderFileAsync(dispatch, options, url, uploadFile, transfer, headerFile)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the <c>-D</c> file (<see cref="OpenHeaderFileAsync" />), or takes the one a <c>-Z</c> run's first batch
    /// kept open for the transfer (<see cref="RunningTransferState.HeaderStreamKeptFromSetup" />), performs the
    /// transfer with its header lines going there, and closes the file.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL to transfer.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="headerFile">The <c>-D</c> file name, used as given.</param>
    /// <returns>
    /// The transfer's result; <see cref="CannotOpenHeaderFileFailure" />, with nothing
    /// transferred, when the <c>-D</c> file cannot be opened.
    /// </returns>
    private async Task<TransferResult> TransferWithHeaderFileAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        string? uploadFile,
        UrlTransfer transfer,
        string headerFile)
    {
        (Stream? headerStream, TransferResult? failure) = Running.TakeHeaderStreamKeptFromSetup() is { } kept
            ? (kept, null)
            : await OpenHeaderFileAsync(options, transfer, headerFile, HeaderFileWriteModeAtTransfer(transfer)).ConfigureAwait(false);
        if (headerStream is null)
        {
            return failure!;
        }

        // curl ignores the -D file's fclose result, so a close that fails (a full device whose
        // header write already failed) leaves the transfer's result alone (CGR-026, BL-3830).
        await using (new WriteFailureIgnoringStream(headerStream).ConfigureAwait(false))
        {
            return await TransferReportingHeaderWriteFailureAsync(dispatch, options, url, uploadFile, transfer, headerFile, headerStream)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// How a transfer opens its <c>-D</c> file: appending when the file was already opened while its <c>-Z</c> run's
    /// first batch was set up (<see cref="RunningTransferState.HeaderFileOpenedAtSetUp" />), which truncated it then
    /// if it was to be; otherwise truncating for its option group's first transfer and appending after it.
    /// </summary>
    /// <param name="transfer">The transfer, the running one.</param>
    /// <returns>The write mode of the open.</returns>
    private FileWriteMode HeaderFileWriteModeAtTransfer(UrlTransfer transfer) =>
        !Running.HeaderFileOpenedAtSetUp && transfer.TransferId == Running.FirstTransferIdOfGroup
            ? FileWriteMode.Truncate
            : FileWriteMode.Append;

    /// <summary>
    /// Truncates the <c>-D</c> file of the first transfer of an option group when a <c>-Z</c> run sets that transfer
    /// up past its first batch, as curl 8.23.0 does: it sets a transfer up as soon as it has added the one before, so
    /// the heads of the transfers that have already finished are lost, and only those of the last
    /// <c>--parallel-max</c> plus one transfers are left in a file shared across <c>--next</c> groups (BL-6248). The
    /// transfer's own open then appends. A file that cannot be opened here is left to the transfer's own open, which
    /// reports it.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>A task that completes when the file is truncated and closed or kept.</returns>
    private async Task TruncateHeaderFileAtLaterSetUpAsync(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        if (transfer.TransferId != state.FirstTransferIdOfGroup || !DumpsHeadersToFile(options))
        {
            return;
        }

        FileOpenResult opened = await RawByteFileName
            .OpenForWriteAsync(
                fileSystem,
                options.DumpHeaderFile!,
                FileWriteMode.Truncate,
                DeferredOutputFileStream.CreateMode,
                OutputPaths.OpenUnderRawBytes,
                CancellationToken.None)
            .ConfigureAwait(false);
        if (opened.Content is { } content)
        {
            state.HeaderFileOpenedAtSetUp = true;
            await CloseOrKeepSetUpHeaderStreamAsync(content, state).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Creates the <c>-D</c> file's leading directories under <c>--create-dirs</c>, as curl 8.21.0
    /// does (upstream test 3031, BL-1852), and opens the file, truncated for the first transfer of
    /// its option group and appended to after it; reports a directory that cannot be created, or the
    /// file when it cannot be opened, and notes either failure on the running transfer for its <c>-w</c>
    /// (<see cref="RunningTransferState.HeaderFileCouldNotBeOpened" />).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, the running one.</param>
    /// <param name="headerFile">The <c>-D</c> file name, used as given.</param>
    /// <param name="writeMode">Whether the open truncates the file or appends to it.</param>
    /// <returns>The open file, or <see langword="null" /> and the transfer's failure.</returns>
    private async Task<(Stream? Stream, TransferResult? Failure)> OpenHeaderFileAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        string headerFile,
        FileWriteMode writeMode)
    {
        if (options.CreateDirectories
            && OutputFileDirectories.CreateLeadingDirectories(OutputPaths, headerFile, runsOnWindows) is { } failure)
        {
            Running.HeaderFileCouldNotBeOpened = true;
            return (null, await ReportCannotCreateDirectoryAsync(options, failure).ConfigureAwait(false));
        }

        // A -D name holding an argument byte that is not valid UTF-8 opens under its raw bytes off
        // Windows, as curl 8.18.0's fopen does (CGR-016, BL-3868).
        if (await OpenHeaderContentAsync(headerFile, writeMode).ConfigureAwait(false) is { } content)
        {
            return (content, null);
        }

        Running.HeaderFileCouldNotBeOpened = true;
        return (null, await ReportCannotOpenHeaderFileAsync(options, headerFile).ConfigureAwait(false));
    }

    /// <summary>
    /// Opens the <c>-D</c> file in <paramref name="writeMode" />, and for appending when it cannot be opened
    /// truncated, as a hidden file on Windows cannot: curl 8.24.0 ignores a truncation that fails and adds the
    /// headers after what the file holds (measured 2026-12-23, BL-7175).
    /// </summary>
    /// <param name="headerFile">The <c>-D</c> file name.</param>
    /// <param name="writeMode">Whether the open truncates the file or appends to it.</param>
    /// <returns>The open file, or <see langword="null" /> when it cannot be opened at all.</returns>
    private async Task<Stream?> OpenHeaderContentAsync(string headerFile, FileWriteMode writeMode)
    {
        FileOpenResult opened = await RawByteFileName
            .OpenForWriteAsync(
                fileSystem,
                headerFile,
                writeMode,
                DeferredOutputFileStream.CreateMode,
                OutputPaths.OpenUnderRawBytes,
                CancellationToken.None)
            .ConfigureAwait(false);
        return opened.Content is null && writeMode == FileWriteMode.Truncate
            ? await OpenHeaderContentAsync(headerFile, FileWriteMode.Append).ConfigureAwait(false)
            : opened.Content;
    }

    /// <summary>
    /// Performs the transfer with its header lines going to <paramref name="destination" />
    /// through a <see cref="DumpHeaderOutputStream" />, which prints curl's
    /// <c>curl: Failed writing headers to &lt;file&gt;</c> line to standard error the moment a
    /// header write fails, naming the <c>-D</c> value as given, unless <c>-s</c> was given
    /// without <c>-S</c>; curl 8.21.0 prints it before the handler's <c>-v</c> line and the
    /// transfer's <c>curl: (23)</c> line (measured 2026-09-26, BL-111 Notes; BL-388).
    /// <c>-D -</c> off Windows prints no such line: see <see cref="DumpHeaderOutputStream.FailsAsShortWrite" />.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL to transfer.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="headerFile">The <c>-D</c> value, as given.</param>
    /// <param name="destination">Standard output for <c>-D -</c>, otherwise the opened <c>-D</c> file.</param>
    /// <returns>The transfer's result.</returns>
    private async Task<TransferResult> TransferReportingHeaderWriteFailureAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        string? uploadFile,
        UrlTransfer transfer,
        string headerFile,
        Stream destination)
    {
        DumpHeaderOutputStream headerOutput = new(destination, headerFile, ShowsErrors(options) ? standardError : null)
        {
            FailsAsShortWrite = headerFile == StandardOutputHeaderFile && !runsOnWindows,
        };

        TransferResult result;
        try
        {
            result = await TransferAsync(dispatch, options, url, uploadFile, transfer, headerOutput).ConfigureAwait(false);
        }
        catch (OutputWriteFailedException) when (headerOutput.ShortWriteLength is not null)
        {
            // POP3 and SMTP let a failed header write out of the handler.
            result = TransferResult.Success(0);
        }

        return headerOutput.ShortWriteLength is { } length
            ? result with
            {
                ExitCode = CurlExitCode.WriteError,
                ErrorMessage = $"Failure writing output to destination, passed {length} returned 0",
            }
            : result;
    }

    /// <summary>
    /// Prints curl's <c>curl: Failed to open &lt;file&gt;</c> line for a <c>-D</c> file that
    /// could not be opened, unless <c>-s</c> was given without <c>-S</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="headerFile">The <c>-D</c> value.</param>
    /// <returns><see cref="CannotOpenHeaderFileFailure" />: exit 23 with <see cref="WriteReceivedDataFailedMessage" />.</returns>
    private async Task<TransferResult> ReportCannotOpenHeaderFileAsync(CommandLineOptions options, string headerFile)
    {
        if (ShowsErrors(options))
        {
            await WriteErrorPiecesAsync(WrappedMessage.Lines("curl: ", $"Failed to open {headerFile}", terminalColumns)).ConfigureAwait(false);
        }

        EndBeforeLibcurlIsSetUp();
        return CannotOpenHeaderFileFailure;
    }
}
