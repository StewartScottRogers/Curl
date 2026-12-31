using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using Curl.Cli;
using Curl.Core;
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
    private bool TryCheckResolveEntriesAndParseUrl(string url, ProtocolDispatcher dispatcher, CommandLineOptions options, UrlTransfer transfer, [NotNullWhen(true)] out CurlUrl? transferUrl, [NotNullWhen(false)] out TransferResult? failure)
    {
        string queriedUrl = QueryUrl.Append(url, options);
        if (QueryRejectionOf(url, dispatcher, options) is { } queryRejection)
        {
            transferUrl = null;
            failure = queryRejection;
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
    /// <param name="rejection">The failure <see cref="QueryRejectionOf" /> gave, whose exit code the line names.</param>
    /// <returns>A task that completes when the line is written.</returns>
    private async Task WriteQueryRejectedLineAsync(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state, TransferResult rejection)
    {
        optionsWhoseQueryWasRejected = options;
        state.OutputFileName = NamedOutputFileOf(options, transfer);
        if (ShowsErrors(options))
        {
            await WriteErrorLineAsync($"curl: ({(int)rejection.ExitCode}) Could not parse the URL, failed to set query").ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The exit 49 failure for a malformed <c>--resolve</c> entry, or <see langword="null" /> when every entry parses: curl loads
    /// <c>CURLOPT_RESOLVE</c> as each transfer starts, so the entry fails the transfer before any connection is made or reused
    /// (STD-225, BL-6022) and ahead of a URL rejection (AF-0807), as an info line first (BL-5263). A <c>-G</c> query rejection comes before it: the tool fails that one itself (exit 1 or 3).
    /// </summary>
    private static TransferResult? MalformedResolveFailure(CommandLineOptions options, ITransferEvents events)
    {
        ResolveOverrides overrides = ResolveOverridesOf(options);
        if (overrides.ParseError is not { } parseError)
        {
            return null;
        }

        if (overrides.IllegalAddress is { } address)
        {
            events.ReportInfo($"Resolve IP address '{address}' found is illegal");
        }

        events.ReportInfo(parseError);
        return TransferResult.Failure(CurlExitCode.SetoptOptionSyntax, parseError);
    }

    /// <summary>curl's message for the first malformed <c>--resolve</c> entry, or <see langword="null" /> when every entry parses.</summary>
    private static string? ResolveParseErrorOf(CommandLineOptions options) => ResolveOverridesOf(options).ParseError;

    private static ResolveOverrides ResolveOverridesOf(CommandLineOptions options) =>
        ResolveOverrides.Parse(EasyOptionsFromCommandLine.NetworkOf(options).Resolve);

    /// <summary>
    /// The failure curl ends the run with when <c>-G</c> / <c>--url-query</c> asks for a query, even an empty one, and its URL
    /// API cannot set it: exit 1 for a URL of a scheme that is not served (BL-7268), exit 3 for one it cannot parse.
    /// </summary>
    /// <returns>The failure, or <see langword="null" /> when no query is asked for or the URL takes it.</returns>
    private TransferResult? QueryRejectionOf(string url, ProtocolDispatcher dispatcher, CommandLineOptions options)
    {
        if (!AsksForQuery(options))
        {
            return null;
        }

        if (SchemeWrittenIn(url) is { } scheme && !UrlHandleParts.IsSupportedScheme(scheme) && !dispatcher.Serves(scheme))
        {
            return QueryOnUnservedSchemeFailure;
        }

        return CurlUrl.TryParse(url, pathAsIs: false, out _) ? null : QueryRejectedFailure;
    }

    private static bool AsksForQuery(CommandLineOptions options) =>
        (options.DataInQuery && options.PostData is not null) || options.UrlQuery is not null;

    /// <summary>
    /// The scheme <paramref name="url" /> is written with, lowercase, as curl's <c>Curl_is_absolute_url</c> reads one while it
    /// guesses schemes: a letter, then letters, digits, <c>+</c>, <c>-</c> or <c>.</c>, at most 40 in all, then <c>:/</c>; on
    /// Windows a single letter is a drive, not a scheme.
    /// </summary>
    /// <returns>The scheme, or <see langword="null" /> when curl would guess one.</returns>
    private string? SchemeWrittenIn(string url)
    {
        int length = url.IndexOf(":/", StringComparison.Ordinal);
        if (length < (runsOnWindows ? 2 : 1) || length > 40 || !char.IsAsciiLetter(url[0]))
        {
            return null;
        }

        string scheme = url[..length];
        return scheme.AsSpan().ContainsAnyExcept(SchemeCharacters) ? null : scheme.ToLowerInvariant();
    }

    /// <summary>The characters a URL scheme may hold.</summary>
    private static readonly SearchValues<char> SchemeCharacters = SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789+-.");

    /// <summary>Whether <paramref name="result" /> is a query that could not be set, whose line is written at set-up.</summary>
    private static bool IsQueryRejection(TransferResult result) =>
        ReferenceEquals(result, QueryRejectedFailure) || ReferenceEquals(result, QueryOnUnservedSchemeFailure);

    /// <summary>
    /// Whether the query appended to <paramref name="url" /> leaves a URL curl does not parse, for which <c>-w</c> prints no
    /// <c>%{url_effective}</c> (CGR-190, BL-3719).
    /// </summary>
    private static bool QueryRejected(string url, string queriedUrl) =>
        queriedUrl != url && !CurlUrl.TryParse(url, pathAsIs: false, out _);
}
