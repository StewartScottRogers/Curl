using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Extension.Composition;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -w / --write-out after a transfer.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Renders each transfer's <c>-w</c> template. It writes line feeds as they are; the
    /// runner decides which targets are in text mode. It writes its text as UTF-8 on every platform,
    /// as the Unicode Windows build and the Linux and macOS builds write their argument bytes (ADR-1542).
    /// </summary>
    private readonly WriteOutTemplateRenderer writeOutRenderer = CreateWriteOutRenderer(
        writeOutFileOpener, writeOutTimeDialect, DebugWriteOutStandIn.OrNone(debugWriteOut), timeProvider);

    /// <summary>
    /// Renders the <c>-w</c> template, when one was given, for the finished
    /// <paramref name="transfer" />, after taking its connection number: its standard output goes where the body does, or nowhere once
    /// standard output has failed, while the rest of the template still renders, as curl 8.21.0
    /// prints <c>-w "A%{exitcode}%{stderr}B%{exitcode}\n"</c> to a closed standard output as
    /// <c>B23</c> on standard error (measured 2026-09-26); and on Windows
    /// the line feeds written to standard error, and to standard output while it is in text mode,
    /// become CR LF.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">
    /// The transfer, whose command-line position <c>%{urlnum}</c> prints and whose number
    /// <c>%{xfer_id}</c> prints.
    /// </param>
    /// <param name="givenUrl">
    /// The URL as the glob expanded it, or the gateway URL of a rewritten IPFS URL, which <c>%{url}</c> prints
    /// unless a <c>-T</c> file name was appended to it (<see cref="WriteOutGivenUrl" />).
    /// </param>
    /// <param name="transferUrl">
    /// The URL transferred: with its guessed scheme, or for a <c>-T</c> upload as
    /// <see cref="UploadTransferUrl" /> resolved it, empty when it could not.
    /// </param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="standardOutputIsBinary">Whether standard output keeps its line feeds.</param>
    /// <returns>A task that completes when the template is rendered.</returns>
    /// <remarks>
    /// Every URL a glob expands to is a transfer of its own, so <c>%{xfer_id}</c> counts them while
    /// <c>%{urlnum}</c> counts command-line URLs, as curl 8.21.0 printed xfer_id <c>0 1 2</c> and
    /// urlnum <c>0 0 1</c> for <c>{a,b}</c> then a plain URL (measured 2026-09-27, BL-240 Notes).
    /// An IPFS URL that could not be rewritten never became a transfer, so its <c>%{xfer_id}</c> and
    /// <c>%{conn_id}</c> are <c>-1</c>.
    /// </remarks>
    private async Task WriteOutAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        string givenUrl,
        string transferUrl,
        TransferResult result,
        bool standardOutputIsBinary)
    {
        long connectionId = TakeConnectionId(result);
        if (options.WriteOut is not { } template)
        {
            return;
        }

        TransferWriteOutVariables variables = WriteOutVariables(options, transfer, givenUrl, transferUrl, result, connectionId);
        Stream liveStandardOutput = Running.StandardOutput.HasWriteFailed ? Stream.Null : Running.StandardOutput;
        Stream writeOutStandardOutput = standardOutputIsBinary
            ? liveStandardOutput
            : new LineFeedToCrLfStream(liveStandardOutput);
        Stream writeOutStandardError = runsOnWindows ? new LineFeedToCrLfStream(standardError) : standardError;
        await writeOutRenderer
            .RenderAsync(template, variables, writeOutStandardOutput, writeOutStandardError)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// The values <c>-w</c> prints for one transfer: the libcurl variables from the transfer's
    /// <see cref="Api.Info.TransferInfo" />, as curl's tool reads them with <c>curl_easy_getinfo</c>: its easy
    /// handle's answers as they are when they describe <paramref name="result" /> (ADR-0625, BL-2495), else
    /// <see cref="ReportWriteOutInfo" />'s; and the tool's own beside it.
    /// <c>%{referer}</c> is the <c>Referer</c> the last request was sent with - under
    /// <c>-e "...;auto" -L</c> the URL the last redirect came from, as the redirect follower reports
    /// it - else the <c>-e</c> text (BL-361 Notes). A transfer whose <c>-D</c> file cannot be opened has no URL:
    /// curl 8.22.0 prints <c>%{url}</c>, <c>%{url_effective}</c> and every URL part empty (BL-6157).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="givenUrl">The URL <c>%{url}</c> prints.</param>
    /// <param name="transferUrl">The URL transferred.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="connectionId">The transfer's <c>%{conn_id}</c>.</param>
    /// <returns>The variables the <c>-w</c> template renders from.</returns>
    private TransferWriteOutVariables WriteOutVariables(
        CommandLineOptions options,
        UrlTransfer transfer,
        string givenUrl,
        string transferUrl,
        TransferResult result,
        long connectionId)
    {
        (string heldGivenUrl, string heldTransferUrl) = Running.HeaderFileCouldNotBeOpened
            ? (string.Empty, string.Empty)
            : (givenUrl, transferUrl);
        Api.Info.TransferInfo info = Running.EasyWriteOutInfo is { } easyInfo && easyInfo.Describes(result)
            ? easyInfo.Info with { EffectiveMethod = EasyEffectiveMethodOf(easyInfo.Info, options, transfer, result) }
            : ReportWriteOutInfo(options, transfer, heldTransferUrl, result, connectionId);
        string urlAsCurlHoldsIt = UrlWithUploadFileName(heldGivenUrl, transfer.UploadFile, heldTransferUrl, options.DefaultProtocol);
        return new(WriteOutUrlCredentials.Strip(debugWriteOut.Apply(info), ExtensionListing.Schemes(EnvironmentVariables)), result, WriteOutGivenUrl(options, urlAsCurlHoldsIt, heldTransferUrl), transfer.UrlNumber)
        {
            GivenUrlWasNeverSet = Running.HeaderFileCouldNotBeOpened,
            EffectiveUrlWasNeverSet = Running.UrlWasRejected,
            PathAsIs = options.PathAsIs,
            OutputFileName = Running.OutputFileName,
            RetryCount = Running.RetryCount,
            LibraryVersion = debugWriteOut.LibraryVersionOr(TransferWriteOutVariables.FormatLibraryVersion(OperatingSystem.IsWindows(), OperatingSystem.IsMacOS())),
        };
    }

    /// <summary>
    /// The URL <c>%{url}</c> and <c>%{url.&lt;part&gt;}</c> read: <paramref name="givenUrl" /> as typed, unless
    /// <c>-G</c> or <c>--url-query</c> appends a query, which curl's tool does by rebuilding the URL with its URL API
    /// and storing the result in place of the typed one. That URL is normalised as <c>%{url_effective}</c> is, keeps
    /// no scheme the user did not type (curl 8.21.0 Schannel: <c>-G -d a=b 127.0.0.1:1/p</c> prints
    /// <c>127.0.0.1:1/p?a=b</c>), and keeps the query, otherwise as given, when curl rejects it (CGR-089, BL-3618, BL-4926).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="givenUrl">
    /// The URL as it was given, or as <see cref="UrlWithUploadFileName" /> rewrote it with a <c>-T</c> file name.
    /// </param>
    /// <param name="transferUrl">The URL transferred, with its guessed scheme.</param>
    /// <returns>The URL <c>%{url}</c> prints.</returns>
    private static string WriteOutGivenUrl(CommandLineOptions options, string givenUrl, string transferUrl)
    {
        string queriedUrl = QueryUrl.Append(transferUrl, options);
        if (queriedUrl == transferUrl || transferUrl.Length == 0)
        {
            return givenUrl;
        }

        string url = CurlUrl.TryParse(queriedUrl, pathAsIs: false, out _)
            ? UrlEffective.Normalize(queriedUrl, pathAsIs: false)
            : queriedUrl;
        return WithoutGuessedScheme(url, givenUrl, options.DefaultProtocol);
    }

    /// <summary><paramref name="url" />, without its scheme when <paramref name="givenUrl" /> was typed without one.</summary>
    private static string WithoutGuessedScheme(string url, string givenUrl, string? defaultProtocol) =>
        UrlSchemeGuesser.AddScheme(givenUrl, defaultProtocol) == givenUrl
            ? url
            : url[(url.IndexOf("://", StringComparison.Ordinal) + "://".Length)..];

    /// <summary>
    /// The URL curl's tool holds for a transfer once <c>add_file_name_to_url</c> has run: when a <c>-T</c> file
    /// name was appended to a URL whose path names no file, curl replaces its URL with the rewritten one,
    /// normalised but with no guessed scheme, which <c>%{url}</c> then prints (curl 8.24.0:
    /// <c>-w %{url} -T sub/f.txt 127.0.0.1:1/</c> prints <c>127.0.0.1:1/f.txt</c>, missing file or
    /// not; AF-0623, BL-4796, BL-7685). Otherwise, and for an upload from standard input or a URL curl could not parse,
    /// the URL stays as given.
    /// </summary>
    /// <param name="givenUrl">The URL as it was given.</param>
    /// <param name="uploadFile">The transfer's <c>-T</c> value, or <see langword="null" /> for none.</param>
    /// <param name="transferUrl">The URL <see cref="UploadTransferUrl" /> resolved, empty when it could not.</param>
    /// <param name="defaultProtocol">The <c>--proto-default</c> value, or <see langword="null" /> for none.</param>
    /// <returns>The URL curl's tool holds for the transfer.</returns>
    private static string UrlWithUploadFileName(string givenUrl, string? uploadFile, string transferUrl, string? defaultProtocol)
    {
        bool appendsFileName = uploadFile is not null
            && transferUrl.Length > 0
            && !UploadUrl.IsStandardInput(uploadFile)
            && UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile(givenUrl, uploadFile) != givenUrl;
        return appendsFileName ? WithoutGuessedScheme(transferUrl, givenUrl, defaultProtocol) : givenUrl;
    }

    /// <summary>
    /// The URL a transfer of <paramref name="transferUrl" /> requests, which <c>%{url_effective}</c> prints when the
    /// report names no other and whose scheme <c>%{scheme}</c> prints: with any <c>-G</c> / <c>--url-query</c> query,
    /// normalized; a URL curl rejects prints as it was given, before its scheme was guessed (BL-3173), and an empty
    /// transfer URL (an upload URL or IPFS gateway that could not be resolved) prints empty.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transferUrl">The URL transferred.</param>
    /// <param name="givenUrl">The URL as it was given, before a scheme was guessed for it.</param>
    /// <returns>The request URL.</returns>
    private static string WriteOutRequestUrl(CommandLineOptions options, string transferUrl, string givenUrl)
    {
        if (transferUrl.Length == 0)
        {
            return string.Empty;
        }

        string url = QueryUrl.Append(transferUrl, options);
        if (QueryRejected(transferUrl, url))
        {
            return string.Empty;
        }

        return UrlEffective.Normalize(url, QueryUrl.Append(givenUrl, options), QueryUrl.KeepsPathAsIs(options));
    }

    /// <summary>
    /// The URL <c>%{url_effective}</c> prints for a transfer its easy handle's answers do not describe: nothing for a
    /// URL curl rejected (<see cref="RunningTransferState.UrlWasRejected" />), and nothing for a transfer never
    /// performed (<see cref="RunningTransferState.HasNoConnectionSchemeOrReferer" />) whose URL was typed without a scheme,
    /// which curl 8.24.0 cannot read back (BL-7687); the URL as given for a transfer curl set
    /// up and never added, and <see cref="WriteOutRequestUrl" />'s otherwise.
    /// </summary>
    private string RequestUrlOf(CommandLineOptions options, UrlTransfer transfer, string transferUrl)
    {
        if (Running.UrlWasRejected || (Running.HasNoConnectionSchemeOrReferer && IsTypedWithoutScheme(transfer.Url, options)))
        {
            return string.Empty;
        }

        return Running.NeverAddedAfterEarlyFailure
            ? WriteOutGivenUrl(options, transfer.Url, transferUrl)
            : WriteOutRequestUrl(options, transferUrl, transfer.Url);
    }

    private static bool IsTypedWithoutScheme(string url, CommandLineOptions options) =>
        UrlSchemeGuesser.AddScheme(url, options.DefaultProtocol) != url;

    /// <summary>
    /// The libcurl values <c>-w</c> prints for a transfer its easy handle's answers do not describe - a <c>-Z</c>
    /// transfer, or one that never reached its handle: <see cref="WriteOutTransferInfo.FromReport" />'s, with the
    /// runner's own scheme, <c>Referer</c>, IDs, verify results and early data, as a tool-hooked handle answers them
    /// (BL-2495).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="transferUrl">The URL transferred.</param>
    /// <param name="result">The transfer's result.</param>
    /// <param name="connectionId">The transfer's <c>%{conn_id}</c>.</param>
    /// <returns>The info.</returns>
    private Api.Info.TransferInfo ReportWriteOutInfo(
        CommandLineOptions options,
        UrlTransfer transfer,
        string transferUrl,
        TransferResult result,
        long connectionId)
    {
        // A transfer curl set up and never added still holds the URL its tool gave it, with no guessed scheme.
        string requestUrl = RequestUrlOf(options, transfer, transferUrl);
        Api.Info.TransferInfo info = WriteOutTransferInfo.FromReport(result, requestUrl, timeProvider);
        Api.Info.TransferInfo reported = info with
        {
            EffectiveMethod = result.Report?.Method ?? FailedRequestMethodOf(options, transfer.UploadFile is not null, result),
            Scheme = TransferInfoFromReport.RequestSchemeOf(requestUrl, result),
            Referer = info.Referer ?? options.Referer,
            ConnectionId = connectionId,
            TransferId = ReportedTransferId(transfer, result),
            SslVerifyResult = Running.SslVerifyResult,
            ProxySslVerifyResult = Running.ProxySslVerifyResult,
            EarlyDataSent = Running.TlsEarlyDataSent,
        };

        // curl sets the scheme and the Referer only as it performs a transfer.
        return Running.HasNoConnectionSchemeOrReferer ? reported with { Scheme = null, Referer = null } : reported;
    }

    /// <summary>
    /// The <c>%{method}</c> of a transfer the easy handle performed: the handle's own answer, except that a transfer
    /// whose report names no method (a connect or resolve that failed before the HTTP handler built its request, or a
    /// mail transfer that downloads or sends a <c>-d</c> or <c>-I</c> request, STD-417) holds the method its options give, as <see cref="FailedRequestMethodOf" /> says (STD-387).
    /// </summary>
    /// <param name="handleInfo">The handle's answers.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns>The method.</returns>
    private string EasyEffectiveMethodOf(Api.Info.TransferInfo handleInfo, CommandLineOptions options, UrlTransfer transfer, TransferResult result) =>
        result.Report!.Method is not null // the caller reaches here only when the handle's info describes the result's report, so it has one
            ? handleInfo.EffectiveMethod
            : FailedRequestMethodOf(options, transfer.UploadFile is not null, result);

    /// <summary>
    /// The <c>%{method}</c> of a transfer whose report names none, because it failed before a request was sent:
    /// <c>-X</c>'s text, else <c>HEAD</c> for <c>-I</c>, <c>PUT</c> for an upload, <c>POST</c> for <c>-d</c> or
    /// <c>-F</c> and <c>GET</c> otherwise, as libcurl's <c>CURLINFO_EFFECTIVE_METHOD</c> answers (STD-387).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="uploads">Whether the transfer has a <c>-T</c> file.</param>
    /// <returns>The method.</returns>
    internal static string RequestMethodOf(CommandLineOptions options, bool uploads) =>
        options.RequestMethod ?? DefaultRequestMethodOf(options, uploads);

    /// <summary>
    /// The <c>%{method}</c> of a failed transfer whose report names none (STD-387, STD-391): the request method as
    /// libcurl holds it when the transfer failed. A transfer curl never performed because its <c>-T</c> or <c>-F</c>
    /// file could not be opened holds only <c>-X</c>'s text, else <c>GET</c>; an upload whose URL curl rejected
    /// as malformed (exit 3) holds <c>GET</c> whatever <c>-X</c> says, because libcurl turns an upload into <c>PUT</c>
    /// only as it starts the request, which a transfer that fails to connect, resolve or pass a check (exit 1, 6, 7,
    /// 67) did. <c>-d</c>, <c>-F</c>, <c>-I</c> and <c>-X</c> set the method in the options, so they hold on every
    /// failure. Measured against curl 8.23.0. A transfer <c>--skip-existing</c> skipped holds <c>-X</c>'s text, else
    /// <c>HEAD</c> for <c>-I</c> and <c>GET</c> otherwise, whatever <c>-d</c>, <c>-F</c> or <c>-T</c> say (curl 8.24.0, BL-7684).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="uploads">Whether the transfer has a <c>-T</c> file.</param>
    /// <param name="result">The transfer's failed result.</param>
    /// <returns>The method.</returns>
    private string FailedRequestMethodOf(CommandLineOptions options, bool uploads, TransferResult result) =>
        MethodOfATransferNeverPerformed(options)
            ?? (uploads && result.ExitCode == CurlExitCode.UrlMalformat ? "GET" : RequestMethodOf(options, uploads));

    /// <summary>
    /// The <c>%{method}</c> of a transfer curl never performed, as <see cref="FailedRequestMethodOf" /> says, or
    /// <see langword="null" /> for one it did.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <returns>The method, or <see langword="null" />.</returns>
    private string? MethodOfATransferNeverPerformed(CommandLineOptions options)
    {
        // -C past zero beside a -d or -F body is refused before libcurl sets any method, -X's too (curl 8.24.0, BL-7205).
        if (Running.RefusedBeforeItsMethodWasSet)
        {
            return "GET";
        }

        if (Running.NeverPerformedForASetupFailure)
        {
            return options.RequestMethod ?? "GET";
        }

        return Running.SkippedExistingOutputFile ? MethodOfASkippedTransfer(options) : null;
    }

    /// <summary>The <c>%{method}</c> of a transfer <c>--skip-existing</c> skipped: <c>-X</c>'s text, else <c>HEAD</c> or <c>GET</c>.</summary>
    private static string MethodOfASkippedTransfer(CommandLineOptions options) =>
        options.RequestMethod ?? (options.NoBody ? "HEAD" : "GET");

    /// <summary>The method libcurl picks when <c>-X</c> names none: <c>HEAD</c>, <c>PUT</c>, <c>POST</c> or <c>GET</c>.</summary>
    private static string DefaultRequestMethodOf(CommandLineOptions options, bool uploads)
    {
        if (options.NoBody)
        {
            return "HEAD";
        }

        if (uploads)
        {
            return "PUT";
        }

        return SendsBody(options) ? "POST" : "GET";
    }

    /// <summary>Whether <c>-d</c> (not turned into a query by <c>-G</c>) or <c>-F</c> gives the request a body.</summary>
    private static bool SendsBody(CommandLineOptions options) =>
        (options.PostData is not null && !options.DataInQuery) || options.FormParts.Count > 0;

    /// <summary>
    /// The running transfer's <c>%{xfer_id}</c>:<see cref="NoTransferId" /> when it never became a transfer,
    /// <see cref="WasRefusedAtSetUp" />, <see cref="LostItsTransferNumberToUnopenedFile" />, skipped under <c>--skip-existing</c> or
    /// <see cref="RunningTransferState.NeverAddedAfterEarlyFailure" />, else the number of its latest <c>--retry</c>
    /// attempt or its own.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns>The number <c>%{xfer_id}</c> prints.</returns>
    private long ReportedTransferId(UrlTransfer transfer, TransferResult result) =>
        HasNoTransferNumber(result) || WasRefusedAtSetUp(result) || LostItsTransferNumberToUnopenedFile || Running.WasNeverGivenToAHandle
            ? NoTransferId
            : Running.RetryTransferId ?? transfer.TransferId;

    /// <summary>
    /// The <c>%{conn_id}</c> of a transfer that used no connection, as curl 8.21.0 prints it.
    /// </summary>
    private const long NoConnectionId = -1;

    /// <summary>The <c>%{xfer_id}</c> of what never became a transfer.</summary>
    private const long NoTransferId = -1;

    /// <summary>
    /// Gets whether the running transfer's <c>%{xfer_id}</c> is <see cref="NoTransferId" /> because its <c>-D</c>,
    /// <c>-T</c> or <c>-F</c> file could not be opened, or whose form encoder curl refused. A transfer reported only because another's file abandoned a
    /// <c>-Z</c> run's first batch keeps its number (<see cref="stateWhoseSetupAbandonedFirstBatch" />).
    /// </summary>
    private bool LostItsTransferNumberToUnopenedFile =>
        Running.HeaderFileCouldNotBeOpened
        || Running.FormEncoderRefused
        || (Running.UploadFileCouldNotBeOpened
            && (stateWhoseSetupAbandonedFirstBatch is null || ReferenceEquals(Running, stateWhoseSetupAbandonedFirstBatch)));

    /// <summary>
    /// Tells whether curl's tool itself refused the transfer while setting it up, before <c>curl_easy_perform</c>, so it has
    /// neither a <c>%{xfer_id}</c> nor a <c>%{conn_id}</c> (measured on curl 8.24.0, BL-7502).
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns>
    /// <see langword="true" /> for one of <see cref="SetUpRefusals" />, but not for another transfer of a <c>-Z</c> run's first
    /// batch, never performed, which a query refusal abandoned.
    /// </returns>
    private bool WasRefusedAtSetUp(TransferResult result) =>
        Running.RefusedAtSetUp || (SetUpRefusals.Contains(result) && !(IsQueryRejection(result) && Running.EndedBeforeBeingPerformed));

    /// <summary>
    /// Tells whether a transfer got as far as a connection of its own: every transfer does
    /// but one curl refuses before connecting, for a rejected URL (exit 1, 3 or 67), a malformed
    /// <c>--resolve</c> entry (exit 49; <c>-1</c> measured on curl 8.22.0, BL-6022), a transfer skipped under
    /// <c>--skip-existing</c> (<c>-1</c>, BL-7672), a proxy curl cannot parse or a
    /// <c>file://</c> source that does not open (<c>-1</c> measured on curl 8.24.0, STD-640, STD-648, BL-7502). curl 8.21.0 printed
    /// <c>conn_id</c> <c>0</c> for a refused connection (exit 7) and <c>-1</c> for a rejected
    /// URL (exit 3); no connection is reused, so each transfer that connects takes the next number
    /// (measured 2026-09-26, BL-284 Notes). A transfer whose redirect led to such a URL keeps the number of the connection
    /// that answered it (measured on curl 8.24.0, BL-7502).
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when the transfer numbers a connection.</returns>
    private bool UsedAConnection(TransferResult result) =>
        result.Report is { RedirectCount: > 0 } || !WasRefusedBeforeConnecting(result);

    private bool WasRefusedBeforeConnecting(TransferResult result) =>
        Running.RefusedBeforeConnecting || Running.SkippedExistingOutputFile || EndsBeforeAnyConnection(result) || WasRefusedAtSetUp(result);

    // A POP3 or SMTP session refuses --login-options with exit 3 after it has connected, which keeps its number (BL-7673).
    private static bool EndsBeforeAnyConnection(TransferResult result) =>
        RefusesTheUrlOrSourceBeforeConnecting(result)
        || IsUnsupportedProtocolRejection(result)
        || IsMalformedResolveRejection(result)
        || IsIpfsGatewayFailure(result);

    private static bool RefusesTheUrlOrSourceBeforeConnecting(TransferResult result) =>
        result is { ExitCode: CurlExitCode.UrlMalformat, Report: not { ConnectionCount: > 0 } }
        || result.ExitCode is CurlExitCode.FileCouldntReadFile;

    /// <summary>Tells whether a result is the exit 49 refusal of a malformed <c>--resolve</c> entry, which happens before any connection.</summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> for that refusal; a <c>--connect-to</c> or <c>-t</c> exit 49 is not one.</returns>
    private static bool IsMalformedResolveRejection(TransferResult result) =>
        result.ErrorMessage?.StartsWith("Could not parse CURLOPT_RESOLVE entry ", StringComparison.Ordinal) == true;

    /// <summary>
    /// Tells whether a result is an exit 1 refusal of a URL's scheme, which happens before any connection;
    /// the one exit 1 failure that comes after a connection is a reply refused as HTTP/0.9 (STD-146).
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> for the unsupported-protocol refusal.</returns>
    private static bool IsUnsupportedProtocolRejection(TransferResult result) =>
        result.ExitCode == CurlExitCode.UnsupportedProtocol && result.ErrorMessage != "Received HTTP/0.9 when not allowed";
}
