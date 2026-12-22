using System.Diagnostics.CodeAnalysis;
using Curl.Cli;
using Curl.Engine;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Checking --resolve entries and parsing the URL.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Parses <paramref name="url" /> with any <c>-G</c> / <c>--url-query</c> query appended, or says why curl refuses the
    /// transfer before it connects, in curl's order: a URL curl cannot parse before the query goes on fails to set the query
    /// (CGR-190, BL-3719), then a malformed <c>--resolve</c> entry, then a URL curl cannot parse.
    /// </summary>
    private bool TryCheckResolveEntriesAndParseUrl(string url, CommandLineOptions options, UrlTransfer transfer, [NotNullWhen(true)] out CurlUrl? transferUrl, [NotNullWhen(false)] out TransferResult? failure)
    {
        string queriedUrl = QueryUrl.Append(url, options);
        if (QueryRejected(url, queriedUrl))
        {
            transferUrl = null;
            failure = QueryRejectedFailure;
            return false;
        }

        failure = MalformedResolveFailure(options, EventsBeforeConnecting(transfer));
        if (failure is not null)
        {
            transferUrl = null;
            return false;
        }

        if (TransferPerformer.TryParseTransferUrl(queriedUrl, options.DisallowUsernameInUrl, QueryUrl.KeepsPathAsIs(options), out transferUrl, out CurlUrlRejection rejection))
        {
            return true;
        }

        failure = TransferPerformer.ReportUrlRejected(rejection, EventsBeforeConnecting(transfer));
        return false;
    }

    /// <summary>
    /// Prints curl's <c>failed to set query</c> line unless <c>-s</c> was given without <c>-S</c>, as curl's
    /// <c>errorf</c> does, and names the <c>-o</c> file, which curl has done by then for <c>%{filename_effective}</c>.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer, which names its output.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>A task that completes when the line is written.</returns>
    private async Task WriteQueryRejectedLineAsync(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        state.OutputFileName = NamedOutputFileOf(options, transfer);
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync("curl: (3) Could not parse the URL, failed to set query").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The exit 49 failure for a malformed <c>--resolve</c> entry, or <see langword="null" /> when every entry parses: curl loads
    /// <c>CURLOPT_RESOLVE</c> as each transfer starts, so the entry fails the transfer before any connection is made or reused
    /// (STD-225, BL-6022) and ahead of a URL rejection (AF-0807), as an info line first (BL-5263). A <c>-G</c> query rejection comes before it: the tool fails that one itself (exit 3).
    /// </summary>
    private static TransferResult? MalformedResolveFailure(CommandLineOptions options, ITransferEvents events)
    {
        if (ResolveParseErrorOf(options) is not { } parseError)
        {
            return null;
        }

        events.ReportInfo(parseError);
        return TransferResult.Failure(CurlExitCode.SetoptOptionSyntax, parseError);
    }

    /// <summary>curl's message for the first malformed <c>--resolve</c> entry, or <see langword="null" /> when every entry parses.</summary>
    private static string? ResolveParseErrorOf(CommandLineOptions options) =>
        ResolveOverrides.Parse(EasyOptionsFromCommandLine.NetworkOf(options).Resolve).ParseError;

    /// <summary>
    /// Whether curl refuses the URL it was given when <c>-G</c> / <c>--url-query</c> has a query to append: its tool parses the URL
    /// with the URL API first, which fails on one with a space in it or a port past 65535 (CGR-190, BL-3719).
    /// </summary>
    private static bool QueryRejected(string url, string queriedUrl) =>
        queriedUrl != url && !CurlUrl.TryParse(url, pathAsIs: false, out _);
}
