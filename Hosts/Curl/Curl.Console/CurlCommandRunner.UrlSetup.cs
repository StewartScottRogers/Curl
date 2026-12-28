using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;
using EasyHttpOptions = Curl.Api.Options.Http.EasyHttpOptions;

namespace Curl.Console;

// Setting up the transfer of one URL.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Performs one transfer: rewrites an <c>ipfs://</c> or <c>ipns://</c> URL to its gateway URL,
    /// gives a URL typed without a scheme the <c>--proto-default</c> scheme or the one <see cref="UrlSchemeGuesser" /> guesses, and
    /// resolves the URL of a <c>-T</c> upload with <see cref="UploadTransferUrl" />, then loads
    /// the <c>--resolve</c> entries and the <c>-b</c> cookie files, in curl 8.21.0's order, before
    /// the transfer itself.
    /// </summary>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>
    /// The transfer's result; the URL <c>%{url}</c> prints, the gateway URL for a rewritten IPFS
    /// URL and otherwise the URL as the glob expanded it; and the URL transferred, with its
    /// guessed scheme and, for a <c>-T</c> upload, as resolved. An IPFS URL that cannot be
    /// rewritten, and a <c>-T</c> URL that cannot be parsed, return their failure and an empty
    /// URL transferred, with nothing else done.
    /// </returns>
    private async Task<(TransferResult Result, string GivenUrl, string TransferUrl)> TransferUrlAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer)
    {
        LogTransferStarted(options, transfer);
        Running.EndedBeforeLibcurlWasSetUp = true;
        if (TakesRemoteNameFromIpfsUrl(transfer))
        {
            return (await RefuseIpfsRemoteNameAsync(options).ConfigureAwait(false), transfer.Url, string.Empty);
        }

        if (AppendsQueryToIpfsUrl(options, transfer))
        {
            return (await RefuseQueryOnIpfsUrlAsync(options, transfer).ConfigureAwait(false), transfer.Url, string.Empty);
        }

        if (!TryRewriteIpfsUrl(options, transfer.Url, transfer.UploadFile, out string givenUrl, out IpfsGatewayFailure? ipfsFailure))
        {
            return (await ReportIpfsGatewayFailureAsync(options, transfer, ipfsFailure).ConfigureAwait(false), givenUrl, string.Empty);
        }

        string? uploadFile = transfer.UploadFile;
        RecordLibcurlTransfer(options, givenUrl, uploadFile);
        if (!TryResolveTransferUrl(options, givenUrl, uploadFile, out string transferUrl))
        {
            return (UploadUrlMalformedFailure, givenUrl, transferUrl);
        }

        if (RemoteNameExtractionFailureOf(dispatch.Dispatcher, options, transfer, transferUrl) is { } extractionFailure)
        {
            return (await RefuseRemoteNameExtractionAsync(options, extractionFailure).ConfigureAwait(false), givenUrl, transferUrl);
        }

        if (await PrepareEtagFilesAsync(options).ConfigureAwait(false) is { } etagFailure)
        {
            return (etagFailure, givenUrl, transferUrl);
        }

        Running.EndedBeforeLibcurlWasSetUp = false;
        NoteLibcurlSetupFailure(LibcurlSetupFailure.None);
        (TransferResult result, string finalUrl) = await TransferAfterSetupAsync(dispatch, options, transfer, givenUrl, transferUrl, uploadFile).ConfigureAwait(false);
        return (result, givenUrl, finalUrl);
    }

    /// <summary>
    /// Runs the part of one transfer that follows the URL's checks: the transfer events, the setopt check, the
    /// <c>-b</c> files, the alt-svc cache and HSTS, then the transfer itself.
    /// </summary>
    /// <param name="dispatch">The option group's dispatch.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="givenUrl">The URL as given, after any IPFS rewrite.</param>
    /// <param name="transferUrl">The URL to transfer.</param>
    /// <param name="uploadFile">The <c>-T</c> file, or <see langword="null" />.</param>
    /// <returns>The transfer's result and the URL transferred, after any HSTS switch.</returns>
    private async Task<(TransferResult Result, string TransferUrl)> TransferAfterSetupAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        string givenUrl,
        string transferUrl,
        string? uploadFile)
    {
        ITransferEvents eventsBeforeConnecting = SetUpTransferEvents(options, transfer);
        if (await SetoptFailureAsync(dispatch.Dispatcher, options, transfer, givenUrl, transferUrl, eventsBeforeConnecting).ConfigureAwait(false) is { } setoptFailure)
        {
            return (setoptFailure, transferUrl);
        }

        dispatch.LoadResolveEntries(eventsBeforeConnecting);
        TraceTransferStart(options, eventsBeforeConnecting);
        ReportAppliedDefaultProtocol(options, givenUrl, eventsBeforeConnecting);
        (TransferResult? unreadStateFile, transferUrl) = await LoadStateFilesAsync(dispatch, options, transferUrl, eventsBeforeConnecting).ConfigureAwait(false);
        if (unreadStateFile is not null)
        {
            return (unreadStateFile, transferUrl);
        }

        Running.TransferId = transfer.TransferId;
        Running.RequestUrl = WriteOutRequestUrl(options, transferUrl, givenUrl);
        TransferResult result = await TransferWithHeaderOutputAsync(dispatch, options, transfer, transferUrl, uploadFile)
            .ConfigureAwait(false);
        return (result, transferUrl);
    }

    /// <summary>
    /// Reads the <c>-b</c>, <c>--alt-svc</c> and <c>--hsts</c> files before a transfer connects. One that opens but cannot
    /// be read, such as a file whose bytes another process has locked, fails the transfer with exit 26 and no request,
    /// as curl 8.24.0 does (measured, BL-7194).
    /// </summary>
    /// <param name="dispatch">The option group's dispatch.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transferUrl">The URL to transfer.</param>
    /// <param name="events">Where the files' <c>-v</c> lines go.</param>
    /// <returns>The failure, or <see langword="null" />, and the URL to transfer, after any HSTS switch.</returns>
    private async Task<(TransferResult? Failure, string TransferUrl)> LoadStateFilesAsync(TransferDispatch dispatch, CommandLineOptions options, string transferUrl, ITransferEvents events)
    {
        try
        {
            if (await transferPerformer.LoadCookieFilesAsync(dispatch.Cookies, EasyOptionsFromCommandLine.TransferSettingsOf(options), transferUrl, fileSystem, standardInput, events).ConfigureAwait(false) is { } cookieFileFailure)
            {
                return (cookieFileFailure, transferUrl);
            }

            EasyHttpOptions http = EasyOptionsFromCommandLine.HttpOf(options);
            await OpenAltSvcCacheAsync(options, Running, transferUrl).ConfigureAwait(false);
            return (null, await TransferPerformer.SwitchToHttpsForHstsAsync(Hsts, EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.NetworkOf(options), http, transferUrl, fileSystem, events).ConfigureAwait(false));
        }
        catch (IOException)
        {
            return (TransferResult.Failure(CurlExitCode.ReadError, CurlEasyErrorText.Of(CurlExitCode.ReadError)), transferUrl);
        }
    }

    /// <summary>
    /// Finds the option value curl's <c>curl_easy_setopt</c> refuses: a <c>-U</c> with a NUL byte, a malformed <c>--interface</c> or <c>--ech</c>. curl sets the
    /// URL's query before it, so a URL that takes none is refused first; and <c>%{url_effective}</c> prints the URL only when
    /// it can be read with the scheme it was given (measured, curl 8.24.0, BL-7529).
    /// </summary>
    /// <returns>The failure, or <see langword="null" /> when curl takes every value.</returns>
    private async Task<TransferResult?> SetoptFailureAsync(
        ProtocolDispatcher dispatcher,
        CommandLineOptions options,
        UrlTransfer transfer,
        string givenUrl,
        string transferUrl,
        ITransferEvents events)
    {
        if (SetoptRefusalOf(options, NoTransferEvents.Instance) is not { } setoptFailure)
        {
            return null;
        }

        if (QueryRejectionOf(transferUrl, dispatcher, options) is { } queryRejection)
        {
            return await RefuseQueryAtSetUpAsync(options, transfer, Running, queryRejection).ConfigureAwait(false);
        }

        SetoptRefusalOf(options, events);
        Running.EndedBeforeBeingPerformed = true;
        Running.UrlWasRejected = SchemeWrittenIn(givenUrl) is null || !CurlUrl.TryParse(transferUrl, pathAsIs: false, out _);
        await OpenAltSvcCacheAsync(options, Running, transferUrl).ConfigureAwait(false);
        return setoptFailure;
    }

    private static TransferResult? SetoptRefusalOf(CommandLineOptions options, ITransferEvents events) =>
        TransferPerformer.RefuseMalformedSetopt(EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TransferSettingsOf(options), events);

    /// <summary>
    /// Gives an <c>http</c> or <c>https</c> transfer of a group with <c>--alt-svc</c> its alt-svc cache, its file
    /// read now (<see cref="TransferPerformer.OpenAltSvcCacheAsync" />), which the transfer's cleanup writes back.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="state">The transfer's state, which keeps the cache.</param>
    /// <param name="transferUrl">The URL transferred, or that would have been.</param>
    /// <returns>A task that completes when the file is read.</returns>
    private Task OpenAltSvcCacheAsync(CommandLineOptions options, RunningTransferState state, string transferUrl) =>
        transferPerformer.OpenAltSvcCacheAsync(state, EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.HttpOf(options), transferUrl, fileSystem, diagnosticLog, altSvcUsesOverHttp, hstsClock);

    // curl's -v line for a URL typed without a scheme that --proto-default gave one (STD-578).
    private static void ReportAppliedDefaultProtocol(CommandLineOptions options, string givenUrl, ITransferEvents eventsBeforeConnecting)
    {
        if (options.DefaultProtocol is { } scheme && UrlSchemeGuesser.AddScheme(givenUrl, scheme) != givenUrl)
        {
            eventsBeforeConnecting.ReportInfo($"Applied default protocol '{scheme}'");
        }
    }

    /// <summary>
    /// Gives a URL typed without a scheme the <c>--proto-default</c> scheme or the one
    /// <see cref="UrlSchemeGuesser" /> guesses and, for a <c>-T</c> upload, resolves it with
    /// <see cref="UploadTransferUrl" />.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="givenUrl">The URL as the glob expanded it, after any IPFS rewrite.</param>
    /// <param name="uploadFile">The transfer's <c>-T</c> file, or <see langword="null" /> when it uploads nothing.</param>
    /// <param name="transferUrl">The URL to transfer; for a <c>-T</c> URL that cannot be parsed, the empty string.</param>
    /// <returns><see langword="false" /> when a <c>-T</c> URL cannot be parsed.</returns>
    private static bool TryResolveTransferUrl(CommandLineOptions options, string givenUrl, string? uploadFile, out string transferUrl)
    {
        transferUrl = UrlSchemeGuesser.AddScheme(givenUrl, options.DefaultProtocol);
        return uploadFile is null || UploadTransferUrl.TryResolve(transferUrl, uploadFile, out transferUrl);
    }
}
