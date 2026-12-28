using Curl.Authentication;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --etag-compare and --etag-save.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The <c>If-None-Match</c> line <c>--etag-compare</c> sends for a file that is missing or empty.</summary>
    private const string EmptyIfNoneMatchHeader = "If-None-Match: \"\"";

    /// <summary>
    /// The <c>If-None-Match</c> lines <c>--etag-compare</c> has added to each option group, one per
    /// transfer started, as curl 8.21.0 adds them to the group's header list (BL-619 Notes). Locked
    /// while read or changed, as <c>-Z</c> transfers start at once.
    /// </summary>
    private readonly Dictionary<CommandLineOptions, List<string>> ifNoneMatchHeadersByGroup = [];

    /// <summary>
    /// Sets the transfer up for <c>--etag-compare</c> and <c>--etag-save</c>, in that order, as curl 8.21.0
    /// does before it connects: the compare file's <c>If-None-Match</c> line joins the group's
    /// (<see cref="AddIfNoneMatchHeader" />), and the save file is created, or kept as it is, and chosen as
    /// where the transfer's ETag goes (measured 2026-09-29, BL-619 Notes). A <c>-Z</c> transfer was set up
    /// before it started (<see cref="SkipsAtEtagSetupAsync" />), so only its <c>--libcurl</c> entry is told of
    /// its lines.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <returns>
    /// <see langword="null" /> when the transfer goes ahead; <see cref="CannotCreateEtagDirectoryFailure" /> when a
    /// <c>--create-dirs</c> directory of the save file cannot be made, or <see cref="EtagSaveFileSkippedTransfer" />
    /// when the save file cannot be created.
    /// </returns>
    private async Task<TransferResult?> PrepareEtagFilesAsync(CommandLineOptions options)
    {
        TransferResult? failure = await (Running.EtagFilesSetUpBeforeStart ?? SetUpEtagFilesAsync(options)).ConfigureAwait(false);
        if (Running.IfNoneMatchHeaders is { } headers)
        {
            UpdateLibcurlTransfer(entry => entry with { IfNoneMatchHeaders = headers });
        }

        return failure;
    }

    /// <summary>
    /// Holds a transfer of a <c>-Z</c> run's first batch as <see cref="HoldInFirstBatchAsync" /> does, after setting
    /// up its <c>--etag-compare</c> and <c>--etag-save</c> files, as curl 8.22.0 does while it sets the batch up: so
    /// their warnings come before any transfer is performed, and a transfer of an abandoned batch has its
    /// <c>If-None-Match</c> line (measured 2026-11-29, BL-6143). A transfer skipped for its <c>--etag-save</c> file
    /// is not held, and one whose <c>--etag-save</c> directory cannot be made ends the run.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="StartInParallelAsync" />.</returns>
    private async Task<bool> SetUpEtagFilesAndHoldInFirstBatchAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state) =>
        await SkipsAtEtagSetupAsync(dispatch, options, transfer, state).ConfigureAwait(false)
            ? state.EtagDirectoryCouldNotBeMade
            : await HoldInFirstBatchAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);

    /// <summary>
    /// Sets up a <c>-Z</c> transfer's <c>--etag-compare</c> and <c>--etag-save</c> files before it starts, so one
    /// skipped for its save file is known before the next group is set up. A transfer set up already, in the first
    /// batch, and one refused before its ETag files are reached (<see cref="ReachesEtagFiles" />) are left as they
    /// are. One whose <c>--create-dirs</c> directory cannot be made ends the run
    /// (<see cref="RecordParallelRunEndAsync" />), as it does without <c>-Z</c>.
    /// </summary>
    /// <param name="dispatch">The option group's dispatch.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state, which keeps how the setup ended.</param>
    /// <returns><see langword="true" /> when the transfer is skipped (<see cref="NotesSkippedTransfer" />) or ended the run (<see cref="RunningTransferState.EtagDirectoryCouldNotBeMade" />).</returns>
    private async Task<bool> SkipsAtEtagSetupAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (state.EtagFilesSetUpBeforeStart is not null || !ReachesEtagFiles(dispatch, options, transfer))
        {
            return false;
        }

        // Flows to the setup below only: an async method's change to it never reaches the caller.
        runningTransfer.Value = state;
        TransferResult? failure = await SetUpEtagFilesAsync(options).ConfigureAwait(false);
        state.EtagFilesSetUpBeforeStart = Task.FromResult(failure);
        if (ReferenceEquals(failure, CannotCreateEtagDirectoryFailure))
        {
            state.EtagDirectoryCouldNotBeMade = true;
            await RecordParallelRunEndAsync(CannotCreateEtagDirectoryFailure).ConfigureAwait(false);
            return true;
        }

        return NotesSkippedTransfer(options, transfer, failure);
    }

    /// <summary>
    /// Tells whether setting a transfer up gets as far as its ETag files: its IPFS URL can be rewritten, its
    /// <c>-T</c> URL parsed and its remote name taken, the checks <see cref="TransferUrlAsync" /> makes first.
    /// </summary>
    /// <param name="dispatch">The option group's dispatch.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns><see langword="true" /> when it does.</returns>
    private bool ReachesEtagFiles(TransferDispatch dispatch, CommandLineOptions options, UrlTransfer transfer) =>
        !TakesRemoteNameFromIpfsUrl(transfer)
        && !AppendsQueryToIpfsUrl(options, transfer)
        && TryRewriteIpfsUrl(options, transfer.Url, transfer.UploadFile, out string givenUrl, out _)
        && TryResolveTransferUrl(options, givenUrl, transfer.UploadFile, out string transferUrl)
        && RemoteNameExtractionFailureOf(dispatch.Dispatcher, options, transfer, transferUrl) is null;

    /// <summary>
    /// Does what <see cref="PrepareEtagFilesAsync" /> sets up, once per transfer: for <c>--etag-compare</c> the
    /// running transfer's <c>If-None-Match</c> lines, then for <c>--etag-save</c> where its ETag goes.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <returns>As <see cref="PrepareEtagFilesAsync" />.</returns>
    private async Task<TransferResult?> SetUpEtagFilesAsync(CommandLineOptions options)
    {
        if (options.EtagCompareFile is { } compareFile)
        {
            string? header = await ReadIfNoneMatchHeaderAsync(options, compareFile).ConfigureAwait(false);
            Running.IfNoneMatchHeaders = AddIfNoneMatchHeader(options, header);
        }

        return options.EtagSaveFile is { } saveFile
            ? await PrepareEtagSaveFileAsync(options, saveFile).ConfigureAwait(false)
            : null;
    }

    /// <summary>
    /// Reads the <c>--etag-compare</c> file into the <c>If-None-Match</c> line curl 8.21.0 sends: its bytes with
    /// every carriage return and line feed dropped, so several lines run together; <c>""</c> when the file has nothing in it or
    /// cannot be opened, the latter after <c>Warning: Failed to open &lt;file&gt;: &lt;reason&gt;</c> unless <c>-s</c>
    /// was given (measured 2026-09-29, BL-619 Notes); and no line at all when it holds line ends alone (BL-7194). The bytes are
    /// read as the platform's command-line text, which is what the header is sent in.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="compareFile">The <c>--etag-compare</c> value.</param>
    /// <returns>The header line, or <see langword="null" /> when the file holds line ends alone.</returns>
    private async Task<string?> ReadIfNoneMatchHeaderAsync(CommandLineOptions options, string compareFile)
    {
        FileOpenResult opened = await fileSystem.OpenForReadAsync(compareFile, CancellationToken.None).ConfigureAwait(false);
        if (opened.Content is not { } content)
        {
            await WriteWarningUnlessSilentAsync(options, $"Warning: Failed to open {compareFile}: {OutputFileOpenWarning.ReasonFor(opened.Status)}")
                .ConfigureAwait(false);
            return EmptyIfNoneMatchHeader;
        }

        using MemoryStream read = new();
        await using (content.ConfigureAwait(false))
        {
            try
            {
                await content.CopyToAsync(read).ConfigureAwait(false);
            }
            catch (IOException)
            {
                // curl 8.24.0 reads a file it cannot read, such as /proc/self/mem, as far as it can (measured, BL-7194).
            }
        }

        byte[] etag = [.. read.ToArray().Where(value => value is not ((byte)'\r' or (byte)'\n'))];
        if (etag.Length > 0)
        {
            return "If-None-Match: " + CredentialEncoding.CommandLineText.GetString(etag);
        }

        // Only a file with nothing in it sends the empty entity tag; one holding line ends alone sends none (curl 8.24.0, measured, BL-7194).
        return read.Length == 0 ? EmptyIfNoneMatchHeader : null;
    }

    /// <summary>
    /// Adds <paramref name="header" /> to the <c>If-None-Match</c> lines of <paramref name="options" />'s group.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="header">The line this transfer adds, or <see langword="null" /> when it adds none.</param>
    /// <returns>Every line the group has added so far, this one last.</returns>
    private IReadOnlyList<string> AddIfNoneMatchHeader(CommandLineOptions options, string? header)
    {
        lock (ifNoneMatchHeadersByGroup)
        {
            if (!ifNoneMatchHeadersByGroup.TryGetValue(options, out List<string>? headers))
            {
                headers = [];
                ifNoneMatchHeadersByGroup[options] = headers;
            }

            headers.AddRange(header is null ? [] : [header]);
            return [.. headers];
        }
    }

    /// <summary>
    /// Chooses where the transfer's ETag goes: standard output for <c>-</c>; otherwise the file, which is
    /// created now if it is missing, its <c>--create-dirs</c> directories first, and otherwise kept as it
    /// is until an ETag arrives, as curl 8.21.0 opens it for appending before it connects. A file that cannot
    /// be created skips the transfer, after
    /// <c>Warning: Failed creating file for saving etags: "&lt;file&gt;". Skip this transfer</c> unless
    /// <c>-s</c> was given (measured 2026-09-29, BL-619 Notes).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="saveFile">The <c>--etag-save</c> value.</param>
    /// <returns>
    /// <see langword="null" /> when the transfer goes ahead; otherwise <see cref="CannotCreateEtagDirectoryFailure" />
    /// or <see cref="EtagSaveFileSkippedTransfer" />.
    /// </returns>
    private async Task<TransferResult?> PrepareEtagSaveFileAsync(CommandLineOptions options, string saveFile)
    {
        if (saveFile == StandardOutputHeaderFile)
        {
            Running.SaveEtag = SaveEtagToStandardOutputAsync;
            return null;
        }

        if (options.CreateDirectories
            && OutputFileDirectories.CreateLeadingDirectories(OutputPaths, saveFile, runsOnWindows) is { } failure)
        {
            await ReportCannotCreateDirectoryAsync(options, failure).ConfigureAwait(false);
            anyTransferReported = true;
            return CannotCreateEtagDirectoryFailure;
        }

        if (await CreateEtagSaveFileAsync(saveFile).ConfigureAwait(false) is not { } created)
        {
            await WriteWarningUnlessSilentAsync(options, $"Warning: Failed creating file for saving etags: \"{saveFile}\". Skip this transfer")
                .ConfigureAwait(false);
            return EtagSaveFileSkippedTransfer;
        }

        if (IsPipeOrDevice(saveFile))
        {
            Running.HeldEtagSaveStream = created;
            Running.SaveEtag = (etagLine, cancellationToken) => SaveEtagToHeldStreamAsync(created, etagLine, cancellationToken);
            return null;
        }

        await created.DisposeAsync().ConfigureAwait(false);
        Running.SaveEtag = (etagLine, cancellationToken) => SaveEtagToFileAsync(saveFile, etagLine, cancellationToken);
        return null;
    }

    /// <summary>
    /// Tells whether <paramref name="path" /> is a named pipe or a device, which curl 8.24.0's <c>post_etag_save</c>
    /// does not truncate (<c>S_ISREG</c> fails): off Windows what <see cref="IOutputPaths.IsSpecialFile" /> finds, on
    /// Windows a <c>\\.\pipe\</c> or <c>\\?\pipe\</c> name.
    /// </summary>
    /// <param name="path">The <c>--etag-save</c> file.</param>
    /// <returns><see langword="true" /> for a pipe or a device.</returns>
    private bool IsPipeOrDevice(string path) =>
        OutputPaths.IsSpecialFile(path)
        || (runsOnWindows
            && (path.StartsWith(@"\\.\pipe\", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith(@"\\?\pipe\", StringComparison.OrdinalIgnoreCase)));

    /// <summary>Writes an ETag line to the pipe or device <c>--etag-save</c> holds open, leaving it open.</summary>
    /// <param name="held">The held stream.</param>
    /// <param name="etagLine">The ETag and its line feed.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    private static async ValueTask SaveEtagToHeldStreamAsync(Stream held, byte[] etagLine, CancellationToken cancellationToken)
    {
        await held.WriteAsync(etagLine, cancellationToken).ConfigureAwait(false);
        await held.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the <c>--etag-save</c> file for appending, creating it when it is missing, unless on Windows
    /// it is the open <c>--stderr</c> file (<see cref="IsOpenStandardErrorFileOnWindows" />).
    /// </summary>
    /// <param name="saveFile">The <c>--etag-save</c> file.</param>
    /// <returns>The opened file, or <see langword="null" /> when it cannot be opened.</returns>
    private async Task<Stream?> CreateEtagSaveFileAsync(string saveFile)
    {
        if (IsOpenStandardErrorFileOnWindows(saveFile))
        {
            return null;
        }

        FileOpenResult opened = await fileSystem
            .OpenForWriteAsync(saveFile, FileWriteMode.Append, DeferredOutputFileStream.CreateMode, CancellationToken.None)
            .ConfigureAwait(false);
        return opened.Content;
    }

    /// <summary>
    /// Tells whether, on Windows, <paramref name="path" /> names the file an <c>--stderr</c> holds open,
    /// which curl 8.22.0's Schannel build cannot open again for <c>--etag-save</c>, so it skips the
    /// transfer and exits 26 (AF-0538, ADR-1221). Windows paths compare without regard to case.
    /// </summary>
    /// <param name="path">The <c>--etag-save</c> file.</param>
    /// <returns><see langword="true" /> when the run is on Windows and the file is the open <c>--stderr</c> file.</returns>
    private bool IsOpenStandardErrorFileOnWindows(string path) =>
        runsOnWindows
        && standardErrorFileFullPath is { } held
        && string.Equals(Path.GetFullPath(path), held, StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes an <c>--etag-save -</c> ETag line to standard output, among the header and body bytes.</summary>
    /// <param name="etagLine">The ETag and its line feed.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the line is flushed.</returns>
    private async ValueTask SaveEtagToStandardOutputAsync(byte[] etagLine, CancellationToken cancellationToken)
    {
        await GatedStandardOutput.WriteAsync(etagLine, cancellationToken).ConfigureAwait(false);
        await GatedStandardOutput.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Saves the ETag the transfer kept (<see cref="RunningTransferState.KeptEtag" />) once the transfer has
    /// succeeded, after its output file is closed, as curl 8.24.0's <c>post_etag_save</c> does; a transfer that
    /// failed, or ended in a retry, leaves the <c>--etag-save</c> file as it was (BL-6776). A save that fails prints
    /// <c>curl: Failed writing etag</c> unless <c>-s</c> was given without <c>-S</c> and turns the result into
    /// exit 23.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="result">The transfer's result, its output file closed.</param>
    /// <returns><paramref name="result" />, or the write failure when the ETag could not be saved.</returns>
    private async Task<TransferResult> SaveKeptEtagAsync(CommandLineOptions options, TransferResult result)
    {
        byte[]? etagLine = Running.KeptEtag;
        Running.KeptEtag = null;
        Stream? held = Running.HeldEtagSaveStream;
        Running.HeldEtagSaveStream = null;
        TransferResult saved = await WriteKeptEtagAsync(options, result, etagLine).ConfigureAwait(false);
        await CloseHeldEtagSaveStreamAsync(held).ConfigureAwait(false);
        return saved;
    }

    /// <summary>Closes the pipe or device <c>--etag-save</c> held open, if one was.</summary>
    /// <param name="held">The held stream, or <see langword="null" />.</param>
    /// <returns>A task that completes when it is closed.</returns>
    private static async Task CloseHeldEtagSaveStreamAsync(Stream? held)
    {
        if (held is not null)
        {
            await held.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Writes the kept ETag line through <see cref="RunningTransferState.SaveEtag" />, as <see cref="SaveKeptEtagAsync" /> says.</summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="etagLine">The kept ETag line, or <see langword="null" /> when none.</param>
    /// <returns><paramref name="result" />, or the write failure.</returns>
    private async Task<TransferResult> WriteKeptEtagAsync(CommandLineOptions options, TransferResult result, byte[]? etagLine)
    {
        if (etagLine is null || Running.SaveEtag is not { } saveEtag || !result.IsSuccess)
        {
            return result;
        }

        try
        {
            await saveEtag(etagLine, CancellationToken.None).ConfigureAwait(false);
            return result;
        }
        catch (IOException)
        {
            if (ShowsErrors(options))
            {
                await WriteErrorLineAsync("curl: Failed writing etag").ConfigureAwait(false);
            }

            // curl's post_etag_save writes only the line above: no "curl: (23)" line follows (STD-642).
            return new TransferResult(CurlExitCode.WriteError, 0) { Report = result.Report, WriteOutErrorMessage = WriteErrorDescription };
        }
    }

    /// <summary>
    /// Replaces what the <c>--etag-save</c> file holds with an ETag line, as curl 8.24.0 truncates the file
    /// before it writes the transfer's ETag (<see cref="SaveKeptEtagAsync" />).
    /// </summary>
    /// <param name="saveFile">The <c>--etag-save</c> file.</param>
    /// <param name="etagLine">The ETag and its line feed.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the file is closed.</returns>
    /// <exception cref="IOException">The file could not be opened again, which fails the transfer (<see cref="SaveKeptEtagAsync" />).</exception>
    private async ValueTask SaveEtagToFileAsync(string saveFile, byte[] etagLine, CancellationToken cancellationToken)
    {
        if (await OpenEmptiedEtagSaveFileAsync(saveFile, cancellationToken).ConfigureAwait(false) is not { } saved)
        {
            throw new IOException($"Could not write the ETag to {saveFile}.");
        }

        await using (saved.ConfigureAwait(false))
        {
            await saved.WriteAsync(etagLine, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Opens the <c>--etag-save</c> file holding nothing: truncated, or, when it cannot be opened so, as a hidden
    /// file on Windows cannot, opened for appending and then emptied, as curl 8.24.0 opens it <c>"ab"</c> and calls
    /// <c>ftruncate</c> (measured 2026-12-23, BL-7175).
    /// </summary>
    /// <param name="saveFile">The <c>--etag-save</c> file.</param>
    /// <param name="cancellationToken">Cancels the open.</param>
    /// <returns>The empty file, or <see langword="null" /> when it cannot be opened.</returns>
    private async ValueTask<Stream?> OpenEmptiedEtagSaveFileAsync(string saveFile, CancellationToken cancellationToken)
    {
        FileOpenResult truncated = await fileSystem
            .OpenForWriteAsync(saveFile, FileWriteMode.Truncate, DeferredOutputFileStream.CreateMode, cancellationToken)
            .ConfigureAwait(false);
        if (truncated.Content is { } content)
        {
            return content;
        }

        FileOpenResult appended = await fileSystem
            .OpenForWriteAsync(saveFile, FileWriteMode.Append, DeferredOutputFileStream.CreateMode, cancellationToken)
            .ConfigureAwait(false);
        appended.Content?.SetLength(0);
        return appended.Content;
    }
}
