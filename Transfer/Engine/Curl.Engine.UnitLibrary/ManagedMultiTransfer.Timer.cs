using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Curl.Api.Options.Http;
using Curl.Networking;

namespace Curl.Engine;

internal sealed partial class ManagedMultiTransfer
{
    /// <summary>
    /// Tells the timer callback the next timeout when it changed, or, with <paramref name="tellsAgain" />, whenever
    /// it is not -1: after <see cref="CurlMultiSockets.Timeout" />, whose timer is spent, and on each add, as
    /// curl 8.22.0's <c>curl_multi_add_handle</c> tells 0 for every handle it adds (CGR-034 C_21). The clock is read
    /// once, so the due time of a deadline that has not moved stays within the millisecond the value is rounded up by,
    /// however long the thread is paused between working the value out and telling it (BL-4897).
    /// </summary>
    private CurlMultiCode UpdateTimer(bool tellsAgain)
    {
        MultiTimerCallback? callback = Options.Timer;
        if (callback is null)
        {
            return CurlMultiCode.Ok;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        long timer = TimerMilliseconds(now);
        DateTimeOffset due = now.AddMilliseconds(timer);
        if (IsTimerUnchanged(timer, due) && !(tellsAgain && timer >= 0))
        {
            return CurlMultiCode.Ok;
        }

        reportedTimerMilliseconds = timer;
        reportedTimerDue = due;
        if (callback(timer) != -1)
        {
            return CurlMultiCode.Ok;
        }

        abortedByCallback = true;
        return CurlMultiCode.AbortedByCallback;
    }

    /// <summary>
    /// Whether the timer callback was told this already: the same value, or a positive one ending within a
    /// millisecond of the one told, so a deadline that has not moved is not told again as time passes.
    /// </summary>
    private bool IsTimerUnchanged(long timer, DateTimeOffset due) =>
        timer == reportedTimerMilliseconds || (timer > 0 && reportedTimerMilliseconds > 0 && (due - reportedTimerDue).Duration() <= TimeSpan.FromMilliseconds(1));

    /// <summary>
    /// The timer callback's value: the handle's timeout with no transfer running or no socket callback set, the
    /// earliest deadline of the transfers when every running one waits on its real socket (-1 when none has one,
    /// as libcurl's, ADR-0973; at most <see cref="SocketWaitSettleLimit" /> while one awaits its data), else 0, as libcurl's <c>Curl_expire(data, 0)</c> for a transfer that can run on: one
    /// on a socket wait still computing, waiting on nothing after <see cref="SocketWaitSettleLimit" /> (ADR-0986), or
    /// one with no socket the application can poll (ADR-0998).
    /// </summary>
    private long TimerMilliseconds(DateTimeOffset now)
    {
        long handleTimeout = TimeoutMilliseconds();
        List<MultiEntry> running = entries.FindAll(entry => !entry.Done);
        return running.Count == 0 || Options.Socket is null ? handleTimeout : RunningTimerMilliseconds(handleTimeout, running, now);
    }

    // A handle timeout other than 0 means no transfer waits to start or to be reported (TimeoutMilliseconds), so
    // every running one has a perform in progress.
    private long RunningTimerMilliseconds(long handleTimeout, List<MultiEntry> running, DateTimeOffset now) =>
        handleTimeout != 0 && running.TrueForAll(IsWaitingOnItsSocket) ? MillisecondsUntil(running.Min(entry => EarliestDeadlineOf(entry, now)), now) : 0;

    /// <summary>
    /// The transfer's earliest deadline; for a read waiting for its connection's data, no later than
    /// <see cref="SocketWaitSettleLimit" /> from now, since a protocol's own reply timer (the FTP server response
    /// timeout) can end it with no deadline the engine knows, and the application must come back to collect that end
    /// (BL-6548).
    /// </summary>
    private DateTimeOffset? EarliestDeadlineOf(MultiEntry entry, DateTimeOffset now)
    {
        TransferSocketWait wait = entry.SocketWait!;
        DateTimeOffset? deadline = wait.EarliestDeadline;
        DateTimeOffset recheck = now + SocketWaitSettleLimit;
        return wait.IsAwaitingData && !(deadline < recheck) ? recheck : deadline;
    }

    private static long MillisecondsUntil(DateTimeOffset? deadline, DateTimeOffset now) =>
        deadline is { } due ? Math.Max(0, (long)Math.Ceiling((due - now).TotalMilliseconds)) : -1;

}
