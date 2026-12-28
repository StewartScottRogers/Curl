using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// --retry: a transfer curl refuses as it begins, before it has a connection.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The URL a refused transfer's retries are judged by: a refusal has no report, so only its exit code decides
    /// whether <c>--retry</c> runs it again, and its own URL may not parse.
    /// </summary>
    private static readonly CurlUrl RefusedTransferUrl = CurlUrl.Parse("http://refused.invalid/");

    /// <summary>
    /// Runs a transfer refused as it began again under <c>--retry</c>, as curl 8.24.0 does: its URL, a
    /// <c>--resolve</c> entry, its proxy or its credentials are read inside <c>curl_easy_perform</c>, so
    /// <c>--retry-all-errors</c> retries them, and a proxy curl cannot parse (exit 5) is retried without it. Every attempt is
    /// refused alike and takes a <c>%{xfer_id}</c> but no <c>%{conn_id}</c> (measured, STD-640, BL-7502, ADR-2010).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="refusal">The first attempt's refusal, already reported to the transfer's events.</param>
    /// <param name="refuseAgain">Makes the checks that refused the transfer again, which reports the refusal's <c>-v</c> line.</param>
    /// <returns>The last attempt's refusal, whose lines are the caller's to write.</returns>
    private async Task<TransferResult> RetryRefusalAsync(CommandLineOptions options, TransferResult refusal, Action refuseAgain)
    {
        Running.RefusedBeforeConnecting = true;
        bool retried = false;
        Task retryLinesWritten = Task.CompletedTask;
        TransferContext transfer = new()
        {
            Url = RefusedTransferUrl,
            Output = Stream.Null,
            TimeProvider = timeProvider,
            DiagnosticLog = diagnosticLog,
            CancellationToken = Running.AbortToken,
        };
        TransferRetrier retrier = new(async _ =>
        {
            await retryLinesWritten.ConfigureAwait(false);
            if (retried)
            {
                transferPerformer.RecordSerialAttemptStart(runsInParallel: parallelRun is not null);
                refuseAgain();
            }

            return refusal;
        });

        // The retrier gives up for a Retry-After alone, which a refusal never has, so the second use is never called.
        return await retrier.RunAsync(transfer, RetryPolicyMapping.FromCommandLine(options), Retrying, Retrying).ConfigureAwait(false);

        void Retrying(TransferResult attempt, string warning)
        {
            retried = true;
            Running.RetryCount++;
            transferPerformer.TakeNextAttemptIds(Running, retriedUsedAConnection: false);
            retryLinesWritten = WriteRefusedAttemptLinesAsync(options, attempt, warning);
        }
    }

    /// <summary>Gives a proxy or credentials refusal back when <see cref="IsMadeByTheTool" />, and else runs it again under <c>--retry</c> (<see cref="RetryRefusalAsync" />).</summary>
    private Task<TransferResult> RetryRefusalUnlessMadeByTheToolAsync(CommandLineOptions options, TransferResult refusal, Action refuseAgain) =>
        IsMadeByTheTool(refusal) ? Task.FromResult(refusal) : RetryRefusalAsync(options, refusal, refuseAgain);

    /// <summary>
    /// Writes the <c>-w</c> line of a query refusal, which curl never retries, or runs a URL or <c>--resolve</c> refusal again
    /// under <c>--retry</c> (<see cref="RetryRefusalAsync" />).
    /// </summary>
    private Task WriteOrRetryUrlRefusalAsync(CommandLineOptions options, UrlTransfer transfer, TransferResult refusal, Action refuseAgain) =>
        IsQueryRejection(refusal) ? WriteQueryRejectedLineAsync(options, transfer, Running, refusal) : RetryRefusalAsync(options, refusal, refuseAgain);

    /// <summary>
    /// Tells whether curl's tool makes a proxy refusal itself as it sets the transfer up, so <c>--retry-all-errors</c> does not
    /// retry it: a proxy in a build without proxies, or a <c>-U</c> user with a NUL byte.
    /// </summary>
    private static bool IsMadeByTheTool(TransferResult refusal) =>
        ReferenceEquals(refusal, TransferPerformer.ProxyNotBuiltInFailure) || SetUpRefusals.Contains(refusal);

    /// <summary>
    /// Writes what curl prints for a refused attempt <c>--retry</c> runs again: its failure line unless <c>-s</c> was given
    /// without <c>-S</c>, then the retry warning unless <c>-s</c> was given. It never drew a progress meter.
    /// </summary>
    private async Task WriteRefusedAttemptLinesAsync(CommandLineOptions options, TransferResult refusal, string warning)
    {
        if (ShowsErrors(options))
        {
            await WriteFailureLinesAsync(refusal).ConfigureAwait(false);
        }

        await WriteWarningUnlessSilentAsync(options, warning).ConfigureAwait(false);
    }
}
