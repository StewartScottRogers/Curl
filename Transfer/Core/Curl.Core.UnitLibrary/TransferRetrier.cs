using Curl.Protocol.Abstractions;

namespace Curl.Core;

/// <summary>
/// Runs a transfer and, under <c>--retry</c>, runs it again after curl 8.21.0's transient
/// failures, waiting curl's backoff or the server's <c>Retry-After</c> on the transfer's
/// <see cref="ITransferContext.TimeProvider" />.
/// </summary>
/// <remarks>
/// <para>
/// A transfer is retried when it failed with exit 28, 6, 5 or 12
/// (<see cref="TransferRetryReason.Timeout" />); under <c>--retry-connrefused</c>, when it
/// failed with exit 7 because the peer refused the connect
/// (<see cref="TransferRetryReason.ConnectionRefused" />); when an http:// or https:// transfer,
/// or an extension's over HTTP (<see cref="TransferReport.AnsweredOverHttp" />, EXT-285),
/// succeeded, or failed with exit 22 as under <c>-f</c> (or 8 for an extension's refused status,
/// EXT-327), with status 408, 429, 500, 502, 503, 504, 522 or 524 (<see cref="TransferRetryReason.HttpError" />); when any other failure of
/// an ftp:// or ftps:// transfer carries a 4xx <see cref="TransferReport.ResponseCode" />
/// (<see cref="TransferRetryReason.FtpError" />); and, under <c>--retry-all-errors</c>, when
/// it failed in any other way (<see cref="TransferRetryReason.AllErrors" />). The scheme is
/// that of the last URL requested, so a redirect chain's last hop decides. Every other
/// result is final, and so is the result of the last retry.
/// </para>
/// <para>
/// Under <c>--retry-max-time</c> no retry follows an attempt that ends that long after the
/// first began, and a <c>Retry-After</c> that would wait past it ends the retries with
/// <see cref="TransferRetryWarning.RetryAfterExceedsMaxTime" />; a backoff or
/// <c>--retry-delay</c> wait may run past it. Measured with curl 8.21.0 on 2026-09-27; the
/// commands are in BL-317's notes.
/// </para>
/// <para>
/// The wait before a retry is the <c>Retry-After</c> of an HTTP error, read by
/// <see cref="RetryAfterHeader" />, when it asks for one; otherwise the fixed
/// <see cref="RetryPolicy.Delay" />; otherwise curl's backoff, one second before the first
/// backoff wait and double the last before each later one, capped at ten minutes. A
/// <c>Retry-After</c> wait does not advance the backoff: <c>Retry-After: 5</c> on the first
/// failure and none after waits 5, 1, 2 seconds. Measured with curl 8.21.0 (mingw, Schannel)
/// on 2026-09-26; the commands are in BL-208's notes.
/// </para>
/// </remarks>
/// <param name="transfer">Performs one attempt of the transfer.</param>
public sealed class TransferRetrier(Func<ITransferContext, ValueTask<TransferResult>> transfer)
{
    /// <summary>curl's first backoff wait: one second.</summary>
    public static readonly TimeSpan FirstBackoff = TimeSpan.FromSeconds(1);

    /// <summary>curl's longest backoff wait: ten minutes.</summary>
    public static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(10);

    private static readonly HashSet<CurlExitCode> TimeoutFailures =
    [
        CurlExitCode.OperationTimedOut,
        CurlExitCode.CouldntResolveHost,
        CurlExitCode.CouldntResolveProxy,
        CurlExitCode.FtpAcceptTimeout,
    ];

    private static readonly HashSet<int> TransientHttpStatuses = [408, 429, 500, 502, 503, 504, 522, 524];

    /// <summary>
    /// Runs the transfer, retrying it under <paramref name="policy" />.
    /// </summary>
    /// <param name="context">The transfer; every attempt runs it unchanged.</param>
    /// <param name="policy">The retry options.</param>
    /// <param name="retrying">
    /// Called with each attempt that will be retried and the warning line curl prints for it
    /// (<see cref="TransferRetryWarning" />), before the wait; the caller reports the attempt's
    /// failure, prints the warning unless silenced, and readies the output for the next attempt.
    /// </param>
    /// <param name="retriesAbandoned">
    /// Called with the attempt that is returned instead of retried and
    /// <see cref="TransferRetryWarning.RetryAfterExceedsMaxTime" />, when its
    /// <c>Retry-After</c> would wait past <see cref="RetryPolicy.MaxTime" />; the caller prints
    /// the warning unless silenced.
    /// </param>
    /// <returns>The result of the first attempt not retried.</returns>
    /// <exception cref="OperationCanceledException">
    /// <see cref="ITransferContext.CancellationToken" /> was cancelled during a wait.
    /// </exception>
    public async ValueTask<TransferResult> RunAsync(
        ITransferContext context,
        RetryPolicy policy,
        Action<TransferResult, string> retrying,
        Action<TransferResult, string> retriesAbandoned)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(retrying);
        ArgumentNullException.ThrowIfNull(retriesAbandoned);

        TimeProvider clock = context.TimeProvider;
        RetryDiagnosticLog log = new(context.DiagnosticLog);
        long started = clock.GetTimestamp();
        RetryWaits waits = new(policy.Delay);
        long retriesLeft = policy.Retries;
        for (int attempt = 1; ; attempt++)
        {
            TransferResult result = await transfer(context).ConfigureAwait(false);
            TimeSpan elapsed = clock.GetElapsedTime(started);
            log.AttemptEnded(attempt, result, retriesLeft, elapsed);
            if (RetryReason(policy, context.Url, result) is not { } reason || IsFinal(policy, retriesLeft, elapsed, attempt, result, log))
            {
                return result;
            }

            TimeSpan retryAfter = RetryAfter(reason, result.Report, clock);
            if (RetryAfterPassesMaxTime(policy.MaxTime, elapsed, retryAfter))
            {
                log.MaxTimeReached(attempt, policy.MaxTime);
                retriesAbandoned(result, TransferRetryWarning.RetryAfterExceedsMaxTime);
                return result;
            }

            TimeSpan wait = waits.Next(retryAfter);
            log.Retrying(attempt, reason, wait, retriesLeft);
            retrying(result, TransferRetryWarning.For(reason, wait, retriesLeft));
            retriesLeft--;
            await Task.Delay(wait, clock, context.CancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Whether an attempt that could be retried is final all the same, because no retries are left
    /// or <c>--retry-max-time</c> has passed, logging which.
    /// </summary>
    private static bool IsFinal(RetryPolicy policy, long retriesLeft, TimeSpan elapsed, int attempt, TransferResult result, RetryDiagnosticLog log)
    {
        if (retriesLeft <= 0)
        {
            log.RetriesExhausted(policy.Retries, attempt, result);
            return true;
        }

        if (HasReached(policy.MaxTime, elapsed))
        {
            log.MaxTimeReached(attempt, policy.MaxTime);
            return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="elapsed" /> has reached a set <c>--retry-max-time</c>.</summary>
    private static bool HasReached(TimeSpan maxTime, TimeSpan elapsed) =>
        maxTime != TimeSpan.Zero && elapsed >= maxTime;

    /// <summary>
    /// Whether a <c>Retry-After</c> wait, begun at <paramref name="elapsed" />, would end after
    /// a set <c>--retry-max-time</c>.
    /// </summary>
    private static bool RetryAfterPassesMaxTime(TimeSpan maxTime, TimeSpan elapsed, TimeSpan retryAfter) =>
        maxTime != TimeSpan.Zero && retryAfter != TimeSpan.Zero && elapsed + retryAfter > maxTime;

    private static TransferRetryReason? RetryReason(RetryPolicy policy, CurlUrl url, TransferResult result) =>
        TransientReason(policy, url, result)
        ?? (policy.RetryAllErrors && !result.IsSuccess ? TransferRetryReason.AllErrors : null);

    private static TransferRetryReason? TransientReason(RetryPolicy policy, CurlUrl url, TransferResult result)
    {
        if (TimeoutFailures.Contains(result.ExitCode))
        {
            return TransferRetryReason.Timeout;
        }

        return IsRetriedRefusal(policy, result) ? TransferRetryReason.ConnectionRefused : ProtocolErrorReason(url, result);
    }

    /// <summary>
    /// Whether the transfer failed with exit 7 because the peer refused the connect and
    /// <c>--retry-connrefused</c> was given; any other exit 7 is left to <c>--retry-all-errors</c>.
    /// </summary>
    private static bool IsRetriedRefusal(RetryPolicy policy, TransferResult result) =>
        policy.RetryConnectionRefused
        && result.ExitCode == CurlExitCode.CouldntConnect
        && result.IsConnectionRefused;

    private static TransferRetryReason? ProtocolErrorReason(CurlUrl url, TransferResult result)
    {
        if (IsJudgedByHttpStatus(result))
        {
            return IsTransientHttpError(url, result.Report) ? TransferRetryReason.HttpError : null;
        }

        return IsTransientFtpError(url, result.Report) ? TransferRetryReason.FtpError : null;
    }

    // mcp and signalr end a refused HTTP status with exit 8, not 22 (EXT-327).
    private static bool IsJudgedByHttpStatus(TransferResult result) =>
        result.ExitCode is CurlExitCode.Ok or CurlExitCode.HttpReturnedError
        || (result.ExitCode == CurlExitCode.WeirdServerReply && result.Report is { AnsweredOverHttp: true });

    private static bool IsTransientFtpError(CurlUrl url, TransferReport? report) =>
        report is not null
        && report.ResponseCode / 100 == 4
        && LastScheme(url, report) is "ftp" or "ftps";

    private static bool IsTransientHttpError(CurlUrl url, TransferReport? report) =>
        report is not null
        && TransientHttpStatuses.Contains(report.ResponseCode)
        && (report.AnsweredOverHttp || LastScheme(url, report) is "http" or "https");

    private static string LastScheme(CurlUrl url, TransferReport report) =>
        report.EffectiveUrl is { } effective && CurlUrl.TryParse(effective, pathAsIs: false, out CurlUrl? last)
            ? last.Scheme
            : url.Scheme;

    private static TimeSpan RetryAfter(TransferRetryReason reason, TransferReport? report, TimeProvider timeProvider)
    {
        if (reason != TransferRetryReason.HttpError)
        {
            return TimeSpan.Zero;
        }

        // An HTTP error was only found in a report, so the report is set.
        string? value = report!.ResponseHeaders
            .LastOrDefault(header => string.Equals(header.Key, "Retry-After", StringComparison.OrdinalIgnoreCase))
            .Value;
        return value is null
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(RetryAfterHeader.ParseSeconds(value, timeProvider.GetUtcNow()));
    }

    /// <summary>
    /// The waits of one run: a <c>Retry-After</c> when there is one, else the fixed delay,
    /// else curl's doubling backoff, which only advances when it is used.
    /// </summary>
    /// <param name="delay">The fixed <c>--retry-delay</c>, or zero for the backoff.</param>
    private sealed class RetryWaits(TimeSpan delay)
    {
        private TimeSpan backoff;

        public TimeSpan Next(TimeSpan retryAfter)
        {
            if (retryAfter != TimeSpan.Zero)
            {
                return retryAfter;
            }

            if (delay != TimeSpan.Zero)
            {
                return delay;
            }

            backoff = backoff == TimeSpan.Zero ? FirstBackoff : TimeSpan.FromTicks(Math.Min(backoff.Ticks * 2, MaxBackoff.Ticks));
            return backoff;
        }
    }
}
