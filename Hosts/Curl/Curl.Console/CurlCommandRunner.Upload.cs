using System.Diagnostics.CodeAnalysis;
using Curl.Cli;
using Curl.Core;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyAuthenticationOptions = Curl.Api.Options.Authentication.EasyAuthenticationOptions;
using EasyMimeBody = Curl.Api.Options.Http.EasyMimeBody;
using EasyProxyOptions = Curl.Api.Options.Proxy.EasyProxyOptions;

namespace Curl.Console;

// -T / --upload-file.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The <c>-T</c> file uploaded to the URL at <paramref name="index" />: the Nth <c>-T</c> value
    /// goes to the Nth URL, as curl 8.21.0 pairs them.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <returns>
    /// The <c>-T</c> value, or <see langword="null" /> when the URL has none or an empty one, which
    /// curl 8.21.0 takes as no upload (measured 2026-09-27, BL-030).
    /// </returns>
    private static string? UploadFileOf(CommandLineOptions options, int index) =>
        index < options.UploadFiles.Count && options.UploadFiles[index].Length > 0
            ? options.UploadFiles[index]
            : null;

    /// <summary>
    /// Performs one transfer for <see cref="TransferAsync" /> once its warning lines are written,
    /// opening the <c>-T</c> file first (<see cref="TakeOrOpenUploadFileAsync" />) when it names one other than
    /// standard input.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL to transfer.</param>
    /// <param name="uploadFile">The URL's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <returns>The transfer's result, as <see cref="TransferAsync" /> describes it.</returns>
    private async Task<TransferResult> TransferOpeningUploadFileAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        string? uploadFile,
        UrlTransfer transfer,
        Stream? headerOutput)
    {
        Running.UploadsFromStandardInputWithoutBlocking = uploadFile == ".";
        if (uploadFile is null || UploadUrl.IsStandardInput(uploadFile))
        {
            Stream? standardInputUpload = uploadFile is null ? null : StandardInputUploadStream.Over(
                standardInput, StandardInputUploadStream.OpenSeekableProcessStandardInput, StandardInputUploadStream.ReadsThroughSocket(uploadFile, runsOnWindows), StandardInputUploadStream.BlocksCurl(uploadFile, runsOnWindows, options.MaxTime), StandardInputUploadStream.MaxTimeAbortsReads(runsOnWindows, options.MaxTime));
            return await TransferUploadingUnlessSkippedAsync(dispatch, options, url, standardInputUpload, transfer, headerOutput)
                .ConfigureAwait(false);
        }

        FileOpenResult opened = await TakeOrOpenUploadFileAsync(uploadFile).ConfigureAwait(false);
        if (opened.Content is not { } upload)
        {
            return await TransferOrRefuseUnopenedUploadFileAsync(dispatch, options, url, uploadFile, opened, transfer, headerOutput)
                .ConfigureAwait(false);
        }

        (Stream sizedUpload, long uploadLength) = UploadSizedAtOpen(uploadFile, opened, upload);
        UpdateLibcurlTransfer(entry => entry with { UploadFileSize = uploadLength });
        await using (sizedUpload.ConfigureAwait(false))
        {
            return await TransferUploadingUnlessSkippedAsync(dispatch, options, url, UnsizedWhenDevice(uploadFile, sizedUpload), transfer, headerOutput)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Hides the size of a <c>-T</c> device off Windows, such as <c>/dev/null</c>: it seeks, but curl's <c>stat</c> finds no
    /// regular file, so curl 8.24.0 uploads it as data of unknown size (HTTP sends it chunked), as
    /// <see cref="SeekableFileLength" /> tells a device by its path (BL-7043).
    /// </summary>
    private Stream UnsizedWhenDevice(string uploadFile, Stream upload) =>
        !runsOnWindows && SeekableFileLength.AsPosixStatReportsIt(uploadFile, 0) is null
            ? new StandardInputUploadStream(upload)
            : upload;

    /// <summary>
    /// Handles a <c>-T</c> path that failed to open: a directory off Windows is uploaded as an empty stream
    /// (<see cref="UploadsDirectoryAsEmptyStream" />), a transfer <c>--skip-existing</c> skips is skipped, and
    /// anything else is refused (<see cref="RefuseUnopenableUploadFileAsync" />).
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">The URL to transfer.</param>
    /// <param name="uploadFile">The <c>-T</c> file that failed to open.</param>
    /// <param name="opened">The failed open of <paramref name="uploadFile" />.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <returns>The transfer's result, or the refusing result.</returns>
    private async Task<TransferResult> TransferOrRefuseUnopenedUploadFileAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        string uploadFile,
        FileOpenResult opened,
        UrlTransfer transfer,
        Stream? headerOutput)
    {
        // curl opens no -T file for a transfer --skip-existing skips (BL-7683).
        if (UploadsDirectoryAsEmptyStream(opened) || ExistingOutputFileToSkip(options, transfer, url) is not null)
        {
            return await TransferUploadingUnlessSkippedAsync(dispatch, options, url, new StandardInputUploadStream(new MemoryStream()), transfer, headerOutput)
                .ConfigureAwait(false);
        }

        return await RefuseUnopenableUploadFileAsync(options, uploadFile, transfer).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends a transfer whose <c>-T</c> file could not be opened as curl does: <c>cannot open</c> and the try-help
    /// line on standard error, the transfer never performed, and the result for the unopened file.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="uploadFile">The <c>-T</c> file that failed to open.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <returns>The refusing result.</returns>
    private async Task<TransferResult> RefuseUnopenableUploadFileAsync(CommandLineOptions options, string uploadFile, UrlTransfer transfer)
    {
        await WriteErrorLinesAsync([$"curl: cannot open '{uploadFile}'", CommandLineRefusal.TryHelpLine], commandLineEchoEncoding)
            .ConfigureAwait(false);
        NoteUploadFileCouldNotBeOpened(Running, options, transfer);
        Running.EndedBeforeBeingPerformed = true;
        NoteLibcurlSetupFailure(LibcurlSetupFailure.UploadFileNotOpened);
        return await CreateOutputDirectoriesBeforeRefusingAsync(options, transfer, CannotOpenUploadFileResult()).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the running transfer's <c>-T</c> file kept open from a <c>-Z</c> run's first-batch set-up
    /// (<see cref="RunningTransferState.TakeUploadKeptFromSetup" />), or takes or makes its open
    /// (<see cref="OpenUploadFileAsync" />) when none was kept.
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file.</param>
    /// <returns>The open, which may have failed.</returns>
    private async ValueTask<FileOpenResult> TakeOrOpenUploadFileAsync(string uploadFile) =>
        Running.TakeUploadKeptFromSetup()
            ?? await OpenUploadFileAsync(uploadFile).ConfigureAwait(false);

    /// <summary>
    /// Tells whether a <c>-T</c> path that failed to open is a directory curl uploads as an empty stream of
    /// unknown size, as it uploads standard input: off Windows curl's <c>open(2)</c> of a directory succeeds,
    /// <c>fstat</c> finds no regular file so the size stays unknown (HTTP sends it chunked), and <c>read(2)</c>'s
    /// <c>EISDIR</c> ends it, so Linux curl sends only the last chunk and exits 0 (CGR-069, BL-3895). The
    /// Windows build cannot open a directory and refuses it with <c>cannot open</c>.
    /// </summary>
    /// <param name="opened">The failed open of the <c>-T</c> path.</param>
    /// <returns><see langword="true" /> when the path is a directory and this is not the Windows build.</returns>
    private bool UploadsDirectoryAsEmptyStream(FileOpenResult opened) =>
        !runsOnWindows && opened.Status == FileAccessStatus.IsDirectory;

    /// <summary>
    /// Performs one transfer that sends <paramref name="upload" /> when given, to
    /// the file <paramref name="transfer" /> names when it names one and to standard output otherwise.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="url">
    /// The URL to transfer; the <c>-G</c> / <c>--url-query</c> query is appended by
    /// <see cref="QueryUrl" /> before it is parsed.
    /// </param>
    /// <param name="upload">
    /// The <c>-T</c> source, or <see langword="null" /> without <c>-T</c>, when a <c>telnet</c>
    /// transfer still uploads standard input.
    /// </param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="headerOutput">Where the <c>-D</c> header lines go, or <see langword="null" /> without <c>-D</c>.</param>
    /// <returns>The transfer's result, as <see cref="TransferAsync" /> describes it.</returns>
    private async Task<TransferResult> TransferUploadingAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        string url,
        Stream? upload,
        UrlTransfer transfer,
        Stream? headerOutput)
    {
        EasyProxyOptions proxyOptions = EasyOptionsFromCommandLine.ProxyOf(options);
        EasyAuthenticationOptions authentication = EasyOptionsFromCommandLine.AuthenticationOf(options);

        if (!TryCheckResolveEntriesAndParseUrl(url, dispatch.Dispatcher, options, transfer, out CurlUrl? transferUrl, out TransferResult? urlFailure))
        {
            // curl writes nothing for a URL it cannot parse, but does after a malformed --resolve entry (BL-6109).
            Running.EndedBeforeLibcurlWasSetUp = urlFailure.ExitCode == CurlExitCode.UrlMalformat || IsQueryRejection(urlFailure);
            Running.UrlWasRejected = Running.EndedBeforeLibcurlWasSetUp;
            await WriteOrRetryUrlRefusalAsync(options, transfer, urlFailure, () => TryCheckResolveEntriesAndParseUrl(url, dispatch.Dispatcher, options, transfer, out _, out _)).ConfigureAwait(false);

            return await CreateOutputDirectoriesBeforeRefusingAsync(options, transfer, urlFailure).ConfigureAwait(false);
        }

        if (TransferPerformer.ParsedUrlRefusal(transferUrl) is { } refusal)
        {
            return await RetryRefusalAsync(options, refusal, static () => { }).ConfigureAwait(false);
        }

        // The callback below selects the proxy and checks the URL credentials of each hop, so a redirect
        // is judged afresh; the follower is built per transfer because the options are the group's, and
        // after the URL is parsed because a -u transfer's netrc lookup for a hop compares it (BL-5035).
        RedirectFollower follower = new(
            dispatch.Dispatcher,
            (CurlUrl hopUrl, out ProxyEndpoint? hopProxy, [NotNullWhen(false)] out TransferResult? hopFailure) =>
            {
                if (!TransferProxySelection.TrySelect(dispatch.ProxySelector, proxyOptions, options.UnixSocketPath is not null, options.ProxyCredentials, hopUrl, out hopProxy, out hopFailure, diagnosticLog)
                    || !TransferCredentialLookup.TryCheckUrlCredentials(authentication, hopUrl, out hopFailure))
                {
                    return false;
                }

                // A hop keeps the CONNECT headers of the transfer's first URL, not of its own (ADR-1511).
                hopProxy = ToolConnectHeaderRule.ProxyForTransferOf(transferUrl, hopProxy);
                return true;
            },
            hsts: Hsts,
            selectHopAltSvc: (hopUrl, hopHttp) => Running.AltSvc is { } altSvc ? altSvc.ApplyTo(hopUrl, hopHttp) : hopHttp,
            selectHopCredentials: CredentialLookup.ForRedirectHops(authentication, transferUrl));

        ByteRange? range = ParseRange(options.Range);

        EasyMimeBody? mimePost = EasyOptionsFromCommandLine.HttpOf(options).MimePost;
        if (mimePost is null)
        {
            return await TransferWithBodyAsync(
                    follower, dispatch, options, transferUrl, transfer, range, headerOutput, null, upload)
                .ConfigureAwait(false);
        }

        return await TransferWithFormAsync(follower, dispatch, options, transferUrl, transfer, range, headerOutput, upload, mimePost)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Records, for <c>-w</c>, that a transfer ended because its <c>-T</c> file could not be opened: curl has named the
    /// <c>-o</c> file by then, so <c>%{filename_effective}</c> prints it, but it never reached the URL's scheme (BL-5339).
    /// </summary>
    /// <param name="running">The transfer's state.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    private static void NoteUploadFileCouldNotBeOpened(RunningTransferState running, CommandLineOptions options, UrlTransfer transfer)
    {
        running.OutputFileName = transfer.OutputFileName is { } fileName ? InOutputDirectory(options, fileName) : null;
        running.UploadFileCouldNotBeOpened = true;
    }
}
