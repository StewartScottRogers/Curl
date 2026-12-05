namespace Curl.Console;

/// <summary>
/// A <c>-Z</c> transfer's place at its host in the run's <see cref="ParallelHostQueue" />, held from the moment it may
/// start until it ends, except across the wait <c>--retry</c> makes between attempts: curl takes the transfer out of its
/// multi handle for that wait, so it holds no connection at the host and the transfers waiting for the host's first to
/// end start at once instead of after the retries (STD-295, BL-6401, measured 2026-12-05 with curl 8.23.0:
/// <c>-Z --retry 1 --retry-delay 2</c> beside a transfer of 1 second ends the failing transfer last, after the wait).
/// </summary>
/// <param name="hosts">The run's host queue.</param>
/// <param name="url">The transfer's URL, with its scheme.</param>
/// <param name="speaksHttp2FromTheStart">Whether the transfer speaks HTTP/2 with prior knowledge.</param>
/// <param name="abortToken">Ends a wait for the host when <c>--fail-early</c> aborts the run.</param>
internal sealed class ParallelHostSlot(ParallelHostQueue hosts, string url, bool speaksHttp2FromTheStart, CancellationToken abortToken)
{
    /// <summary>Whether the transfer counts at its host now.</summary>
    private bool isHeld = true;

    /// <summary>
    /// Gives the place up for the wait before a retry, and starts the transfers that gives a turn to, as curl's multi
    /// handle does when the failed attempt's handle leaves it. Only a transfer that holds its place retries.
    /// </summary>
    internal void LeaveForRetry()
    {
        isHeld = false;
        hosts.Leave(url, connectionStayedOpen: false, failed: true);
        hosts.StartReleased();
    }

    /// <summary>Waits for the host again after a retry wait; does nothing when the place was never given up.</summary>
    /// <returns>A task that completes once the transfer counts at its host again.</returns>
    internal async Task ReenterAsync()
    {
        if (isHeld)
        {
            return;
        }

        await hosts.WaitForHostAsync(url, speaksHttp2FromTheStart, abortToken).ConfigureAwait(false);
        isHeld = true;
    }

    /// <summary>Gives the place up for good as the transfer ends; does nothing when a retry wait ended it first.</summary>
    /// <param name="connectionStayedOpen">Whether the transfer's connection was kept for reuse.</param>
    /// <param name="failed">Whether the transfer failed.</param>
    internal void Leave(bool connectionStayedOpen, bool failed)
    {
        if (!isHeld)
        {
            return;
        }

        isHeld = false;
        hosts.Leave(url, connectionStayedOpen, failed);
    }
}
