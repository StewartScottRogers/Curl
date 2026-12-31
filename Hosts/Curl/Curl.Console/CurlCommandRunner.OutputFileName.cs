using Curl.Cli;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -o, -O, -J and --output-dir: which file receives the body.
internal sealed partial class CurlCommandRunner
{
    /// <summary>The <see cref="IOutputPaths" /> used when the runner is given none.</summary>
    private static readonly PhysicalOutputPaths DiskOutputPaths = new();

    /// <summary>
    /// Names the <c>-o</c> file for <c>%{filename_effective}</c> when the transfer is refused for an unsupported
    /// scheme: curl has named it by then, though nothing is opened (BL-5116).
    /// </summary>
    /// <param name="failure">The refusal.</param>
    /// <param name="outputFile">The transfer's output file, or <see langword="null" /> for none.</param>
    private void NameOutputFileOfRefusedScheme(TransferResult failure, string? outputFile)
    {
        if (failure.ExitCode == CurlExitCode.UnsupportedProtocol && outputFile is not null)
        {
            Running.OutputFileName = outputFile;
        }
    }

    /// <summary>
    /// Gets what creates <c>--create-dirs</c> directories and checks for a <c>--skip-existing</c>
    /// file: the one the runner was given, else <see cref="DiskOutputPaths" />.
    /// </summary>
    private IOutputPaths OutputPaths => outputPaths ?? DiskOutputPaths;

    /// <summary>Makes the <c>--create-dirs</c> directories for <paramref name="outputFile" />.</summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="outputFile">The transfer's output file.</param>
    /// <returns>
    /// <see cref="CannotCreateDirectoryFailure" /> when a directory cannot be created, or
    /// <see langword="null" /> when the transfer goes ahead.
    /// </returns>
    private async Task<TransferResult?> CreateOutputDirectoriesAsync(CommandLineOptions options, string outputFile) =>
        options.CreateDirectories
        && OutputFileDirectories.CreateLeadingDirectories(OutputPaths, outputFile, runsOnWindows) is { } failure
            ? await ReportCannotCreateOutputDirectoryAsync(options, failure).ConfigureAwait(false)
            : null;

    /// <summary>
    /// The output file that makes <c>--skip-existing</c> skip the transfer: the one it names, or its URL's remote
    /// name, when it is already there. curl asks before libcurl reads the URL, so a URL libcurl would refuse, such
    /// as one with port 99999999 or a user name under <c>--disallow-username-in-url</c>, is skipped too (curl
    /// 8.24.0, BL-7683).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="url">The URL, without the <c>-G</c> / <c>--url-query</c> query.</param>
    /// <returns>The file, or <see langword="null" /> when the transfer is not skipped.</returns>
    private string? ExistingOutputFileToSkip(CommandLineOptions options, UrlTransfer transfer, string url)
    {
        if (!options.SkipExisting)
        {
            return null;
        }

        string? outputFile = transfer.OutputFileName is { } fileName
            ? InOutputDirectory(options, fileName)
            : CurlUrl.TryParse(url, QueryUrl.KeepsPathAsIs(options), out CurlUrl? parsed) ? ResolveOutputFile(options, transfer, parsed) : null;
        return outputFile is not null && OutputPaths.Exists(outputFile) ? outputFile : null;
    }

    /// <summary>
    /// Performs one transfer as <see cref="TransferUploadingAsync" /> does, unless <c>--skip-existing</c> skips it
    /// (<see cref="ExistingOutputFileToSkip" />): then no <c>--resolve</c> entry, URL or proxy is checked. A query
    /// that cannot be set still ends the transfer, as curl's tool sets it before it looks for the file.
    /// </summary>
    private Task<TransferResult> TransferUploadingUnlessSkippedAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        Stream? upload,
        UrlTransfer transfer,
        Stream? headerOutput) =>
        ExistingOutputFileToSkip(options, transfer, url) is { } existing && QueryRejectionOf(url, dispatch.Dispatcher, options) is null
            ? SkipTransferAsync(options, transfer, url, existing)
            : TransferUploadingAsync(dispatch, options, url, upload, transfer, headerOutput);

    /// <summary>
    /// Skips a transfer after what curl's tool does first: it builds the <c>-F</c> form, whose unopenable file still
    /// fails the transfer, and makes the <c>--create-dirs</c> directories (curl 8.24.0, BL-7683).
    /// </summary>
    private async Task<TransferResult> SkipTransferAsync(CommandLineOptions options, UrlTransfer transfer, string url, string outputFile)
    {
        // %{url_effective} is empty for a URL curl cannot parse as typed, one without a scheme included (BL-7684).
        Running.UrlWasRejected = SchemeWrittenIn(transfer.Url) is null || !CurlUrl.TryParse(url, pathAsIs: false, out _);
        if (EasyOptionsFromCommandLine.HttpOf(options).MimePost is { } mimePost)
        {
            MultipartFormBuildResult form = await BuildFormAsync(options, mimePost, Uri.UriSchemeHttp, mimeMessage: false).ConfigureAwait(false);
            if (!form.IsBuilt)
            {
                return FormSetupFailureOf(form.Failure, options, transfer);
            }

            await form.Body.Content.DisposeAsync().ConfigureAwait(false);
        }

        return await CreateOutputDirectoriesAsync(options, outputFile).ConfigureAwait(false)
            ?? await SkipExistingOutputFileAsync(options, outputFile).ConfigureAwait(false);
    }

    /// <summary>
    /// Makes the <c>--create-dirs</c> directories of the output file for a transfer curl refuses after naming its output
    /// file, as curl 8.23.0 does for a URL it cannot parse, a <c>-G</c> query it cannot set or a malformed <c>--resolve</c>
    /// entry: it creates the directories first and then fails the transfer (measured 2026-12-05, BL-6417). A URL whose
    /// <c>-O</c> name cannot be taken was refused before.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The refused transfer, which names its output.</param>
    /// <param name="refusal">The refusal.</param>
    /// <returns><paramref name="refusal" />, or the failure to create a directory.</returns>
    private async Task<TransferResult> CreateOutputDirectoriesBeforeRefusingAsync(CommandLineOptions options, UrlTransfer transfer, TransferResult refusal)
    {
        // curl has named the file by then, so %{filename_effective} prints it (curl 8.24.0, STD-491, BL-7529).
        Running.OutputFileName = OutputFileAtSetupOf(options, transfer);
        if (options.CreateDirectories
            && Running.OutputFileName is { } fileName
            && OutputFileDirectories.CreateLeadingDirectories(OutputPaths, fileName, runsOnWindows) is { } failure)
        {
            return await ReportCannotCreateOutputDirectoryAsync(options, failure).ConfigureAwait(false);
        }

        return refusal;
    }
    /// <summary>
    /// Under <c>-Z</c>, gives back the <c>%{xfer_id}</c> of a transfer <c>--skip-existing</c> is going to skip, before
    /// the next transfer takes a number: curl 8.24.0 numbers only the transfers it starts (measured 2026-12-30,
    /// BL-7682). The skip itself comes later, when later transfers may already hold their numbers.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, the last one numbered.</param>
    private void ReturnTransferIdOfTransferToSkip(CommandLineOptions options, UrlTransfer transfer)
    {
        if (ExistingOutputFileToSkip(options, transfer, UnperformedTransferUrlOf(options, transfer)) is not null)
        {
            transferPerformer.ReturnTransferId(transfer.TransferId);
        }
    }

    /// <summary>
    /// Skips a transfer under <c>--skip-existing</c> because its output file is already there, as
    /// curl 8.21.0 does: nothing is connected, opened or written, no progress meter is drawn, and
    /// the transfer succeeds with <c>%{filename_effective}</c> naming the file and no <c>%{xfer_id}</c> or
    /// <c>%{conn_id}</c> (curl 8.24.0, BL-7672). Under <c>-v</c> or a
    /// <c>--trace</c> option, unless <c>-s</c> (curl 8.22.0, BL-2173), standard error gets
    /// <c>Note: skips transfer, "&lt;file&gt;" exists locally</c>, wrapped as a note is
    /// (measured 2026-09-28, BL-493 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="outputFile">The output file that exists.</param>
    /// <returns>A successful result with no bytes moved.</returns>
    private async Task<TransferResult> SkipExistingOutputFileAsync(CommandLineOptions options, string outputFile)
    {
        Running.OutputFileName = outputFile;
        Running.SkippedExistingOutputFile = true;
        // curl counts no %{xfer_id} for a skipped transfer, so the next one takes its number (BL-7672). Under -Z
        // the number went back before the transfer started (ReturnTransferIdOfTransferToSkip, BL-7682).
        if (parallelRun is null)
        {
            transferPerformer.ReturnTransferId(Running.TransferId);
        }

        UpdateLibcurlTransfer(entry => entry with { SkipsExistingOutputFile = true });
        if (ToolNotes.AreWritten(options))
        {
            await WriteErrorPiecesAsync(WarningLineWrapper.WrapNoteText($"skips transfer, \"{outputFile}\" exists locally", terminalColumns))
                .ConfigureAwait(false);
        }

        return TransferResult.Success(0);
    }

    /// <summary>
    /// Works out the file a transfer saves its body to: the <c>-o</c> name, or the remote name
    /// <see cref="RemoteFileName" /> takes from the URL's path (<see cref="RemoteFileName.Fallback" />
    /// when there is none, the warning for which <see cref="TransferAsync" /> has already printed),
    /// rewritten on Windows and put under <c>--output-dir</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="url">The URL.</param>
    /// <returns>The file, or <see langword="null" /> when the body goes to standard output.</returns>
    /// <remarks>
    /// The <c>-o</c> name comes from <see cref="UrlTransfer.OutputFileName" />, its <c>#N</c> already
    /// substituted and, on Windows, sanitized; on Windows a remote name goes through
    /// <see cref="WindowsOutputFileNameSanitizer.SanitizeRemoteName" />;
    /// the <c>--output-dir</c> text is kept as typed and joined with <c>/</c>, as curl 8.21.0 does
    /// (<c>--output-dir "o?d" -o x</c> fails on <c>o?d/x</c>, measured 2026-09-27, BL-239 Notes).
    /// </remarks>
    private string? ResolveOutputFile(CommandLineOptions options, UrlTransfer transfer, CurlUrl url)
    {
        if (transfer.OutputFileName is { } fileName)
        {
            return InOutputDirectory(options, fileName);
        }

        if (!transfer.UsesRemoteName)
        {
            return null;
        }

        return RemoteNamePath(options, RemoteFileName.FromUrlPath(RemoteNameUrlPath(transfer, url)) ?? RemoteFileName.Fallback);
    }

    /// <summary>
    /// The URL path <see cref="RemoteFileName" /> takes the remote name from: the URL's path, less the
    /// file name <see cref="UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile" /> appended for a <c>-T</c>
    /// upload, since curl 8.21.0 names the file from the URL as given, so <c>-T f.txt -O http://h/</c>
    /// warns and saves to <see cref="RemoteFileName.Fallback" /> rather than over <c>f.txt</c>
    /// (measured 2026-10-12, AF-0170, BL-2105).
    /// </summary>
    /// <param name="transfer">The transfer, which names its URL as given and its <c>-T</c> file.</param>
    /// <param name="url">The transfer's URL, the upload's file name appended.</param>
    /// <returns>The path.</returns>
    private static string RemoteNameUrlPath(UrlTransfer transfer, CurlUrl url) =>
        transfer.UploadFile is { } uploadFile
        && UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile(transfer.Url, uploadFile) != transfer.Url
            ? url.AbsolutePath[..(url.AbsolutePath.LastIndexOf('/') + 1)]
            : url.AbsolutePath;

    /// <summary>
    /// Whether <see cref="ResolveOutputFile" /> will fall back to <see cref="RemoteFileName.Fallback" />
    /// for this transfer: it takes the remote name (<c>-O</c>, no <c>-o</c>) and its URL, which
    /// parses, has no file name in its path. <see cref="TransferAsync" /> then prints
    /// <see cref="RemoteFileName.NoRemoteNameWarning" /> before the
    /// <see cref="TransferDispatch.WarningLinesBeforeEachTransfer" />, as curl 8.21.0 names the output
    /// file before it sets the transfer's options (measured 2026-10-03, BL-1362).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL, without the <c>-G</c> / <c>--url-query</c> query.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <returns><see langword="true" /> when the transfer saves to <see cref="RemoteFileName.Fallback" />.</returns>
    private static bool FallsBackToDefaultRemoteName(CommandLineOptions options, string url, UrlTransfer transfer) =>
        transfer.OutputFileName is null
        && transfer.UsesRemoteName
        && TransferPerformer.TryParseTransferUrl(QueryUrl.Append(url, options), options.DisallowUsernameInUrl, QueryUrl.KeepsPathAsIs(options), out CurlUrl? parsed, out _)
        && RemoteFileName.FromUrlPath(RemoteNameUrlPath(transfer, parsed)) is null;

    /// <summary>
    /// Turns a remote file name, from the URL or a <c>Content-Disposition</c> header, into the
    /// path opened: rewritten on Windows, and put under <c>--output-dir</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="remoteName">The file name, without a directory.</param>
    /// <returns>The path.</returns>
    private string RemoteNamePath(CommandLineOptions options, string remoteName) =>
        InOutputDirectory(options, runsOnWindows ? WindowsOutputFileNameSanitizer.SanitizeRemoteName(remoteName) : remoteName);

    /// <summary>
    /// Puts <paramref name="fileName" /> under the <c>--output-dir</c> directory, when one was given.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="fileName">The file name.</param>
    /// <returns><c>&lt;dir&gt;/&lt;fileName&gt;</c>, or <paramref name="fileName" /> without <c>--output-dir</c>.</returns>
    private static string InOutputDirectory(CommandLineOptions options, string fileName) =>
        options.OutputDirectory is { } directory ? directory + "/" + fileName : fileName;

    /// <summary>
    /// Tells whether a <c>Content-Disposition</c> header may rename the transfer's file: under
    /// <c>-J</c>, for a URL saved under its remote name and not an <c>-o</c> one, as measured on
    /// curl 8.21.0 (<c>-J -o o.txt</c> writes <c>o.txt</c>, BL-239 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <returns><see langword="true" /> when the header's name is used.</returns>
    private static bool TakesContentDispositionName(CommandLineOptions options, UrlTransfer transfer) =>
        options.RemoteHeaderName && transfer.OutputFileName is null;

    /// <summary>
    /// Reports an output file's directory that could not be created (<see cref="ReportCannotCreateDirectoryAsync" />). curl's tool has
    /// not kept the file's name or given its handle the URL by then, and performs nothing, so <c>-w</c> prints no
    /// <c>%{filename_effective}</c>, <c>%{url_effective}</c> or <c>%{scheme}</c> and -1 for <c>%{conn_id}</c> and <c>%{xfer_id}</c>
    /// (curl 8.24.0, BL-7529 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="failure">The directory and why it could not be created.</param>
    /// <returns><see cref="CannotCreateDirectoryFailure" />.</returns>
    private Task<TransferResult> ReportCannotCreateOutputDirectoryAsync(CommandLineOptions options, DirectoryCreationFailure failure)
    {
        Running.OutputFileName = null;
        Running.OutputDirectoryCouldNotBeMade = true;
        Running.UrlWasRejected = true;
        Running.RefusedAtSetUp = true;
        return ReportCannotCreateDirectoryAsync(options, failure);
    }

    /// <summary>
    /// Prints curl's line for a <c>--create-dirs</c> directory that could not be created -
    /// <c>curl: Error creating directory &lt;dir&gt;</c> or the errno's own message
    /// (<see cref="DirectoryCreationFailure.Message" />, BL-1433) - unless <c>-s</c> was given
    /// without <c>-S</c>, as curl 8.21.0 does (measured 2026-09-27, BL-239 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="failure">The directory and why it could not be created.</param>
    /// <returns><see cref="CannotCreateDirectoryFailure" />.</returns>
    private async Task<TransferResult> ReportCannotCreateDirectoryAsync(CommandLineOptions options, DirectoryCreationFailure failure)
    {
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync(failure.Message(errorNumbers)).ConfigureAwait(false);
        }

        EndBeforeLibcurlIsSetUp();
        return CannotCreateDirectoryFailure;
    }
}
