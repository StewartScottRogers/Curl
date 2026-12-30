using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Holds back the transfers of a <c>-Z</c> run that would talk to a busy host (BL-520): while
/// <c>--parallel-max-host</c> transfers to a host are running, and, without
/// <c>--parallel-immediate</c>, while no <c>http://</c> transfer to it has ended yet and no transfer of the
/// run has ended (CGR-172, ADR-0937) or sent a follow-up request (BL-7642, ADR-2045) since it began to wait, the next <c>http://</c> transfer to it waits. curl 8.21.0 waits there for the first connection to show whether
/// it can multiplex, which an HTTP/1.1 connection over plain TCP only shows once its transfer ends
/// (measured 2026-09-28, BL-520 Notes). A waiting transfer keeps its <c>--parallel-max</c> slot, as it
/// does in curl, and waiting transfers start in the order they began to wait, except that when a host's
/// first transfer succeeds, the first to wait for it (curl's pending transfer) starts after the others, as
/// curl 8.22.0 does against a server that closes each connection (ADR-0768); when that first connection stays
/// open the waiter reuses it and starts in URL order (ADR-0786), as the waiters do when it fails
/// (ADR-1515). The transfers a
/// <see cref="Leave" /> frees start only at <see cref="StartReleased" />, one after another, so that
/// they start in that order every run rather than racing.
/// </summary>
/// <param name="maxPerHost">The <c>--parallel-max-host</c> limit; zero for none.</param>
/// <param name="parallelImmediate">Whether <c>--parallel-immediate</c> was given.</param>
internal sealed class ParallelHostQueue(int maxPerHost, bool parallelImmediate)
{
    /// <summary>The transfers to each host, by <c>host:port</c>.</summary>
    private readonly Dictionary<string, HostTransfers> hosts = new(StringComparer.Ordinal);

    /// <summary>The transfers <see cref="Leave" /> freed that have not started yet, in the order they start.</summary>
    private readonly LinkedList<WaitingTransfer> released = [];

    /// <summary>
    /// Waits until the transfer of <paramref name="url" /> may start talking to its host, then counts it
    /// as running there until <see cref="Leave" />. A URL with no host, such as <c>file://</c>, never waits.
    /// </summary>
    /// <param name="url">The transfer's URL, with its scheme.</param>
    /// <param name="abortToken">Ends the wait, which then throws, without counting the transfer.</param>
    /// <returns>A task that completes when the transfer may start.</returns>
    internal Task WaitForHostAsync(string url, CancellationToken abortToken) =>
        WaitForHostAsync(url, speaksHttp2FromTheStart: false, abortToken);

    /// <summary>
    /// Waits as <see cref="WaitForHostAsync(string, CancellationToken)" /> does, except that a transfer
    /// that speaks HTTP/2 from its first byte (<c>--http2-prior-knowledge</c>) never waits for the host's
    /// first to end: its connection shows at once that it multiplexes, and the connection pool holds it
    /// until then instead (<c>PoolingConnector.WaitsForMultiplexing</c>, BL-717).
    /// </summary>
    /// <param name="url">The transfer's URL, with its scheme.</param>
    /// <param name="speaksHttp2FromTheStart">Whether the transfer speaks HTTP/2 with prior knowledge.</param>
    /// <param name="abortToken">Ends the wait, which then throws, without counting the transfer.</param>
    /// <returns>A task that completes when the transfer may start.</returns>
    internal Task WaitForHostAsync(string url, bool speaksHttp2FromTheStart, CancellationToken abortToken)
    {
        if (DestinationOf(url) is not { } destination)
        {
            return Task.CompletedTask;
        }

        lock (hosts)
        {
            HostTransfers transfers = TransfersTo(destination.Host);
            WaitingTransfer transfer = new(transfers, destination.WaitsForFirstToEnd && !speaksHttp2FromTheStart);
            if (transfers.MayStart(transfer, maxPerHost))
            {
                transfers.Running++;
                return Task.CompletedTask;
            }

            transfers.Waiting.AddLast(transfer);
            return WaitForTurnAsync(transfers, transfer, abortToken);
        }
    }

    /// <summary>
    /// Counts the transfer of <paramref name="url" /> as no longer running at its host, and frees the
    /// transfers waiting for it that may now start, and those waiting for another host's first transfer to end
    /// (CGR-172), for <see cref="StartReleased" /> to start. When it is the
    /// host's first to end, succeeding on a connection then closed, the first transfer to wait for the host is
    /// freed after the others (ADR-0768); when the connection stayed open (ADR-0786) or the transfer failed
    /// (ADR-1515) they are freed in the order they waited.
    /// </summary>
    /// <param name="url">The URL <see cref="WaitForHostAsync(string, CancellationToken)" /> was given.</param>
    /// <param name="connectionStayedOpen">Whether the ended transfer's connection was kept for reuse.</param>
    /// <param name="failed">Whether the transfer failed: the transfers its end frees at its host then start even
    /// when their wait is cancelled afterwards, as <c>--fail-early</c> does at once, because curl 8.22.0 has them in
    /// its multi handle and lets them connect until it aborts the run (BL-6163, ADR-1515).</param>
    internal void Leave(string url, bool connectionStayedOpen = false, bool failed = false)
    {
        lock (hosts)
        {
            if (DestinationOf(url) is { } destination)
            {
                HostTransfers transfers = hosts[destination.Host];
                transfers.Running--;
                WaitingTransfer? pending = transfers.FirstHasEnded || connectionStayedOpen || failed ? null : transfers.Waiting.First?.Value;
                transfers.FirstHasEnded = true;
                FreeWaiting(transfers, pending, outliveCancel: failed);
            }

            FreeWaitersForFirstToEnd();
        }
    }

    /// <summary>
    /// Notes the end of a transfer that never counted at a host, one curl fails before it looks for a connection:
    /// frees the transfers waiting for a host's first transfer to end (CGR-172, BL-6040), for
    /// <see cref="StartReleased" /> to start.
    /// </summary>
    internal void EndWithoutHost()
    {
        lock (hosts)
        {
            FreeWaitersForFirstToEnd();
        }
    }

    /// <summary>
    /// Notes that a transfer has sent a follow-up request, answering a challenge or following a redirect: curl 8.24.0
    /// then retries its pending transfers while that connection is busy, so those held for a host's first transfer
    /// are freed, for <see cref="StartReleased" /> to start, and open connections of their own (BL-7642).
    /// </summary>
    internal void NoteFollowUpRequestSent()
    {
        lock (hosts)
        {
            FreeWaitersForFirstToEnd();
        }
    }

    /// <summary>
    /// Frees the transfers still waiting for another host's first transfer to end: curl 8.22.0 retries its
    /// pending transfers whenever any transfer ends, at any host or with a failed connect, and by then that
    /// host's first connection shows it does not multiplex, so the retried transfer opens a connection of its
    /// own (CGR-172, ADR-0937). Each host's transfers are freed in the order they waited.
    /// </summary>
    private void FreeWaitersForFirstToEnd()
    {
        foreach (HostTransfers transfers in hosts.Values.Where(transfers => !transfers.FirstHasEnded && transfers.Waiting.Count > 0))
        {
            transfers.FirstHasEnded = true;
            FreeWaiting(transfers, pending: null, outliveCancel: false);
        }
    }

    /// <summary>
    /// Tells whether the connection of a transfer that ended with <paramref name="result" /> stayed open for
    /// reuse: it succeeded over HTTP and its response did not close the connection (<c>Connection: close</c>,
    /// or HTTP/1.0 without <c>Connection: keep-alive</c>).
    /// </summary>
    /// <param name="result">The ended transfer's result.</param>
    /// <returns><see langword="true" /> when the connection was kept open.</returns>
    internal static bool ConnectionStayedOpen(TransferResult result)
    {
        if (result.ExitCode != CurlExitCode.Ok || result.Report is not { HttpVersion: { } version } report)
        {
            return false;
        }

        bool Names(string token) => report.ResponseHeaders.Any(header =>
            header.Key.Equals("Connection", StringComparison.OrdinalIgnoreCase)
            && header.Value.Contains(token, StringComparison.OrdinalIgnoreCase));

        return version.Major >= 2 || (version >= new Version(1, 1) ? !Names("close") : Names("keep-alive"));
    }

    /// <summary>
    /// Frees, in the order they waited, the transfers waiting at a host that may now start, except that
    /// <paramref name="pending" />, when freed, goes behind the others freed in this step (ADR-0768).
    /// </summary>
    /// <param name="transfers">The host's transfers.</param>
    /// <param name="pending">The first transfer to wait for the host, when its first transfer just ended.</param>
    /// <param name="outliveCancel">Whether the freed transfers start even when their wait is cancelled afterwards.</param>
    private void FreeWaiting(HostTransfers transfers, WaitingTransfer? pending, bool outliveCancel)
    {
        LinkedListNode<WaitingTransfer>? pendingNode = null;
        while (transfers.Waiting.First is { } next && transfers.MayStart(next.Value, maxPerHost))
        {
            next.Value.OutlivesCancel = outliveCancel;
            transfers.Waiting.RemoveFirst();
            transfers.Running++;
            released.AddLast(next);
            pendingNode = ReferenceEquals(next.Value, pending) ? next : pendingNode;
        }

        if (pendingNode is not null)
        {
            released.Remove(pendingNode);
            released.AddLast(pendingNode);
        }
    }

    /// <summary>
    /// Starts the transfers <see cref="Leave" /> freed, one after another in the order it freed them: each
    /// runs on this thread until its first wait, such as for its connection, before the next is started.
    /// </summary>
    /// <param name="afterEachTake">Called after each transfer is taken and before it starts, which is where an abort can land; tests use it to land one.</param>
    internal void StartReleased(Action? afterEachTake = null)
    {
        while (TakeReleased() is { } next)
        {
            afterEachTake?.Invoke();
            GiveBackCountIfAborted(next);
        }
    }

    /// <summary>
    /// Lets a taken transfer start; when an abort cancelled its wait after it was taken, so the abort found it
    /// in neither queue, gives back the count <see cref="Leave" /> gave it.
    /// </summary>
    private void GiveBackCountIfAborted(WaitingTransfer transfer)
    {
        bool aborted = !transfer.Turn.TrySetResult();
        lock (hosts)
        {
            transfer.Host.Running -= Convert.ToInt32(aborted);
        }
    }

    /// <summary>Takes the next transfer <see cref="Leave" /> freed, or <see langword="null" /> when none is left.</summary>
    private WaitingTransfer? TakeReleased()
    {
        lock (hosts)
        {
            if (released.First is not { } next)
            {
                return null;
            }

            released.RemoveFirst();
            return next.Value;
        }
    }

    /// <summary>
    /// Waits for a queued transfer's turn; when <paramref name="abortToken" /> is cancelled first, the
    /// transfer leaves the queue, or gives back its count at the host when it was freed and not yet
    /// started, and the wait throws. The bookkeeping is done, under the lock, before the wait is cancelled,
    /// and the cancelled transfer's code runs outside the lock. A transfer a failed one's end freed at its
    /// host is not cancelled (<see cref="Leave" />).
    /// </summary>
    private async Task WaitForTurnAsync(HostTransfers transfers, WaitingTransfer transfer, CancellationToken abortToken)
    {
        using CancellationTokenRegistration withdrawal = abortToken.Register(() =>
        {
            if (TryWithdraw(transfers, transfer))
            {
                transfer.Turn.TrySetCanceled(abortToken);
            }
        });
        await transfer.Turn.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// Takes a transfer whose wait was cancelled out of the queues, giving back its count at the host when it
    /// was freed and not yet started, unless it <see cref="WaitingTransfer.OutlivesCancel" />.
    /// </summary>
    /// <returns><see langword="true" /> when its wait is to be cancelled.</returns>
    private bool TryWithdraw(HostTransfers transfers, WaitingTransfer transfer)
    {
        lock (hosts)
        {
            if (transfer.OutlivesCancel)
            {
                return false;
            }

            transfers.Waiting.Remove(transfer);
            transfers.Running -= Convert.ToInt32(released.Remove(transfer));
            return true;
        }
    }

    /// <summary>
    /// Gets the host a URL talks to, as <c>host:port</c>, and whether its transfer waits for the host's
    /// first to end: an <c>http://</c> URL without <c>--parallel-immediate</c>.
    /// </summary>
    private (string Host, bool WaitsForFirstToEnd)? DestinationOf(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) && uri.Host.Length > 0
            ? ($"{uri.Host}:{uri.Port}", !parallelImmediate && uri.Scheme == Uri.UriSchemeHttp)
            : null;

    /// <summary>Gets the transfers to a host, creating the entry for its first.</summary>
    private HostTransfers TransfersTo(string host)
    {
        if (!hosts.TryGetValue(host, out HostTransfers? transfers))
        {
            transfers = new HostTransfers();
            hosts.Add(host, transfers);
        }

        return transfers;
    }

    /// <summary>The transfers to one host: how many run, whether one has ended, and which wait.</summary>
    private sealed class HostTransfers
    {
        /// <summary>Gets or sets how many transfers to the host are running.</summary>
        internal int Running { get; set; }

        /// <summary>Gets or sets a value indicating whether a transfer to the host has ended.</summary>
        internal bool FirstHasEnded { get; set; }

        /// <summary>Gets the transfers waiting for the host, in the order they began to wait.</summary>
        internal LinkedList<WaitingTransfer> Waiting { get; } = [];

        /// <summary>
        /// Tells whether <paramref name="transfer" /> may start: fewer than one transfer runs while it
        /// waits for the host's first to end, and fewer than <paramref name="maxPerHost" />, unless zero,
        /// otherwise.
        /// </summary>
        internal bool MayStart(WaitingTransfer transfer, int maxPerHost)
        {
            int limit = transfer.WaitsForFirstToEnd && !FirstHasEnded ? 1 : maxPerHost;

            return limit == 0 || Running < limit;
        }
    }

    /// <summary>A transfer waiting for its host, and the signal that it may start.</summary>
    /// <param name="host">The transfers to the host it waits for.</param>
    /// <param name="waitsForFirstToEnd">Whether it waits for the host's first transfer to end.</param>
    private sealed class WaitingTransfer(HostTransfers host, bool waitsForFirstToEnd)
    {
        /// <summary>Gets the transfers to the host it waits for.</summary>
        internal HostTransfers Host { get; } = host;

        /// <summary>Gets a value indicating whether it waits for the host's first transfer to end.</summary>
        internal bool WaitsForFirstToEnd { get; } = waitsForFirstToEnd;

        /// <summary>Gets or sets a value indicating whether cancelling its wait no longer stops it starting.</summary>
        internal bool OutlivesCancel { get; set; }

        /// <summary>
        /// Gets the signal set when it may start, or cancelled when its wait is abandoned. Its waiter resumes
        /// on the thread that sets it, so <see cref="StartReleased" /> starts one transfer at a time.
        /// </summary>
        internal TaskCompletionSource Turn { get; } = new();
    }
}
