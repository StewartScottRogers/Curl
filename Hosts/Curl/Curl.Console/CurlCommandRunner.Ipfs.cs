using System.Diagnostics.CodeAnalysis;
using System.Text;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// ipfs:// and ipns:// URLs: the gateway rewrite and its refusals.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The line curl 8.21.0 prints, after <c>curl: </c>, when <c>-O</c> or <c>--remote-name-all</c>
    /// asks for the remote name of an <c>ipfs://</c> or <c>ipns://</c> URL (measured 2026-09-27,
    /// BL-372 Notes).
    /// </summary>
    private const string IpfsRemoteNameMessage = "Failed to extract a filename from the URL to use for storage";

    /// <summary>
    /// The line curl 8.21.0 prints when <c>-G</c> or <c>--url-query</c> asks for a query on an
    /// <c>ipfs://</c> or <c>ipns://</c> URL (measured 2026-10-26, CGR-161, BL-3690 Notes).
    /// </summary>
    private const string IpfsQueryMessage = "curl: (1) Could not parse the URL, failed to set query";

    /// <summary>
    /// Tells whether <paramref name="transfer" /> saves its body under the remote name of an
    /// <c>ipfs://</c> or <c>ipns://</c> URL, which curl 8.21.0 takes from the URL before the IPFS
    /// rewrite and cannot (measured 2026-09-27, BL-372 Notes).
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <returns><see langword="true" /> for <c>-O</c> or <c>--remote-name-all</c> on an IPFS URL with no <c>-o</c> name.</returns>
    private static bool TakesRemoteNameFromIpfsUrl(UrlTransfer transfer) =>
        transfer is { UsesRemoteName: true, OutputFileName: null }
        && CurlUrl.TryParse(transfer.Url, pathAsIs: false, out CurlUrl? parsed)
        && IpfsGatewayRewriter.IsIpfsUrl(parsed);

    /// <summary>
    /// Prints curl's <see cref="IpfsRemoteNameMessage" /> line unless <c>-s</c> was given without
    /// <c>-S</c>; the <c>curl: (1)</c> line follows as any failure's does.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <returns><see cref="IpfsRemoteNameFailure" />.</returns>
    private async Task<TransferResult> RefuseIpfsRemoteNameAsync(CommandLineOptions options)
    {
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync("curl: " + IpfsRemoteNameMessage).ConfigureAwait(false);
        }

        return IpfsRemoteNameFailure;
    }

    /// <summary>
    /// Tells which failure ends the run when <c>-O</c> or <c>--remote-name-all</c> cannot take a file
    /// name from the URL: curl's tool asks the URL API for the path before it names the file, so a URL
    /// the API rejects ends the run with exit 3 and one whose scheme it does not support with exit 1.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="transferUrl">The URL, with its guessed scheme.</param>
    /// <param name="dispatcher">The dispatcher, whose handlers (extensions included) serve schemes the URL API does not list.</param>
    /// <returns>
    /// <see cref="RemoteNameUrlMalformedFailure" />, <see cref="RemoteNameUnsupportedSchemeFailure" />, or
    /// <see langword="null" /> when the transfer names no remote file or its name can be taken.
    /// </returns>
    private static TransferResult? RemoteNameExtractionFailureOf(ProtocolDispatcher dispatcher, CommandLineOptions options, UrlTransfer transfer, string transferUrl)
    {
        if (transfer.OutputFileName is not null || !transfer.UsesRemoteName)
        {
            return null;
        }

        if (!TransferPerformer.TryParseTransferUrl(QueryUrl.Append(transferUrl, options), options.DisallowUsernameInUrl, QueryUrl.KeepsPathAsIs(options), out CurlUrl? parsed, out _))
        {
            return RemoteNameUrlMalformedFailure;
        }

        return UrlHandleParts.IsSupportedScheme(parsed.Scheme) || dispatcher.Serves(parsed.Scheme) ? null : RemoteNameUnsupportedSchemeFailure;
    }

    /// <summary>
    /// Prints curl's <see cref="IpfsRemoteNameMessage" /> line unless <c>-s</c> was given without
    /// <c>-S</c>; the <c>curl: (N)</c> line follows as any failure's does. curl has not given its handle the URL by then
    /// (<see cref="RunningTransferState.UrlWasRejected" />, BL-7529).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="failure">The failure that ends the run.</param>
    /// <returns><paramref name="failure" />.</returns>
    private async Task<TransferResult> RefuseRemoteNameExtractionAsync(CommandLineOptions options, TransferResult failure)
    {
        Running.UrlWasRejected = true;
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync("curl: " + IpfsRemoteNameMessage).ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Tells whether <c>-G</c> with a <c>-d</c> body, or <c>--url-query</c>, asks for a query on an
    /// <c>ipfs://</c> or <c>ipns://</c> URL, which curl 8.21.0 appends with <c>curl_url_set</c> before
    /// the IPFS rewrite and cannot, as libcurl's URL API knows no such scheme (CGR-161, BL-3690).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns><see langword="true" /> when a query, even an empty one, is to be appended to an IPFS URL.</returns>
    private static bool AppendsQueryToIpfsUrl(CommandLineOptions options, UrlTransfer transfer) =>
        AsksForQuery(options)
        && CurlUrl.TryParse(transfer.Url, pathAsIs: false, out CurlUrl? parsed)
        && IpfsGatewayRewriter.IsIpfsUrl(parsed);

    /// <summary>
    /// Prints curl's <see cref="IpfsQueryMessage" /> line unless <c>-s</c> was given without
    /// <c>-S</c>, as curl 8.21.0's <c>errorf</c> does, before any gateway is looked up. curl has
    /// named the <c>-o</c> file by then, so <c>%{filename_effective}</c> prints it, though
    /// nothing is opened.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <returns><see cref="IpfsQueryFailure" />.</returns>
    private async Task<TransferResult> RefuseQueryOnIpfsUrlAsync(CommandLineOptions options, UrlTransfer transfer)
    {
        Running.OutputFileName = transfer.OutputFileName is { } fileName ? InOutputDirectory(options, fileName) : null;
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync(IpfsQueryMessage).ConfigureAwait(false);
        }

        return IpfsQueryFailure;
    }

    /// <summary>
    /// Rewrites <paramref name="url" /> to its IPFS gateway URL when it is an <c>ipfs://</c> or
    /// <c>ipns://</c> URL, with <see cref="IpfsGatewayRewriter" />. A <c>-T</c> file's name is appended to an IPFS
    /// URL that names no file before the rewrite, as curl 8.24.0 does (<c>setup_transfer_upload</c> runs before
    /// <c>ipfs_url_rewrite</c>): the rewrite drops a path of <c>/</c>, so afterwards the URL would look to name one
    /// (BL-7019).
    /// </summary>
    /// <param name="options">The accepted command line, whose <c>--ipfs-gateway</c> comes first.</param>
    /// <param name="url">The URL as the glob expanded it.</param>
    /// <param name="uploadFile">The transfer's <c>-T</c> file, or <see langword="null" />.</param>
    /// <param name="rewrittenUrl">The gateway URL, or <paramref name="url" /> when it is not an IPFS URL or cannot be rewritten.</param>
    /// <param name="failure">Why an IPFS URL could not be rewritten; <see langword="null" /> otherwise.</param>
    /// <returns><see langword="false" /> only for an IPFS URL that could not be rewritten.</returns>
    private bool TryRewriteIpfsUrl(
        CommandLineOptions options,
        string url,
        string? uploadFile,
        out string rewrittenUrl,
        [NotNullWhen(false)] out IpfsGatewayFailure? failure)
    {
        rewrittenUrl = url;
        failure = null;
        if (!CurlUrl.TryParse(url, pathAsIs: false, out CurlUrl? parsed) || !IpfsGatewayRewriter.IsIpfsUrl(parsed))
        {
            return true;
        }

        if (uploadFile is not null)
        {
            parsed = CurlUrl.Parse(UploadUrl.AppendLocalFileNameWhenUrlNamesNoFile(url, uploadFile));
        }

        IpfsGatewayRewriter rewriter = new(EnvironmentVariables, ReadGatewayFileText);
        if (!rewriter.TryRewrite(parsed, options.IpfsGateway, out string? gatewayUrl, out failure))
        {
            return false;
        }

        rewrittenUrl = gatewayUrl;
        return true;
    }

    /// <summary>
    /// Reads an IPFS gateway file as UTF-8 through <see cref="DataFileReader" />.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <returns>The file's text, or <see langword="null" /> when it cannot be read.</returns>
    private string? ReadGatewayFileText(string path) =>
        DataFileReader.TryReadFile(path, out byte[] contents) ? Encoding.UTF8.GetString(contents) : null;

    /// <summary>
    /// Reads the environment when the runner was given no function for it: no variable is set,
    /// which keeps tests off the real environment.
    /// </summary>
    /// <param name="name">The variable's name.</param>
    /// <returns>Always <see langword="null" />.</returns>
    private static string? ReadNoEnvironmentVariable(string name) => null;

    /// <summary>
    /// Prints curl's lines for an IPFS URL that could not be rewritten, <c>curl: </c> and the
    /// message, then the try-help line, whether or not <c>-s</c> was given, as curl 8.21.0 does
    /// (measured 2026-09-27, BL-240 Notes). curl has named the <c>-o</c> file by then, so
    /// <c>%{filename_effective}</c> prints it, under <c>--output-dir</c>, though nothing is opened.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="failure">Why the URL could not be rewritten.</param>
    /// <returns>
    /// <see cref="IpfsGatewayDetectionFailure" />, <see cref="IpfsMalformedGatewayOptionFailure" /> or
    /// <see cref="IpfsMalformedTargetUrlFailure" />.
    /// </returns>
    private async Task<TransferResult> ReportIpfsGatewayFailureAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        IpfsGatewayFailure failure)
    {
        Running.OutputFileName = transfer.OutputFileName is { } fileName ? InOutputDirectory(options, fileName) : null;
        await WriteErrorLinesAsync(["curl: " + failure.Message, CommandLineRefusal.TryHelpLine]).ConfigureAwait(false);

        if (failure == IpfsGatewayFailure.GatewayDetectionFailed)
        {
            return IpfsGatewayDetectionFailure;
        }

        return failure == IpfsGatewayFailure.MalformedGatewayOption
            ? IpfsMalformedGatewayOptionFailure
            : IpfsMalformedTargetUrlFailure;
    }

    /// <summary>
    /// Tells whether <paramref name="result" /> is an IPFS URL's failure to be rewritten, which
    /// prints its own lines, uses no connection and has no transfer number.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns>
    /// <see langword="true" /> for <see cref="IpfsGatewayDetectionFailure" />,
    /// <see cref="IpfsMalformedGatewayOptionFailure" /> and <see cref="IpfsMalformedTargetUrlFailure" />.
    /// </returns>
    private static bool IsIpfsGatewayFailure(TransferResult result) =>
        ReferenceEquals(result, IpfsGatewayDetectionFailure)
        || ReferenceEquals(result, IpfsMalformedGatewayOptionFailure)
        || ReferenceEquals(result, IpfsMalformedTargetUrlFailure);
}
