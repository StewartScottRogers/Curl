namespace Curl.Console;

/// <summary>
/// One <c>-Z</c> transfer's part in the <c>--fail-early</c> abort: the abort reaches it at once unless it is
/// connecting, and one that is connecting is aborted only once it has connected. curl 8.22.0 leaves a transfer
/// in its TCP connect, TLS handshake or SOCKS handshake to end by itself, with its own result (measured
/// 2026-11-29, BL-6167, ADR-1517).
/// </summary>
internal sealed class ParallelTransferAbort
{
    private readonly Lock gate = new();

    private readonly CancellationTokenSource abort = new();

    private bool isRunAborted;

    private bool isConnecting;

    /// <summary>Makes the abort of a transfer of the run aborted through <paramref name="runAbort" />.</summary>
    /// <param name="runAbort">The token the run's <c>--fail-early</c> abort cancels.</param>
    internal ParallelTransferAbort(CancellationToken runAbort) => runAbort.UnsafeRegister(
        static state => ((ParallelTransferAbort)state!).NoteRunAborted(),
        this);

    /// <summary>Gets the token cancelled when the abort reaches the transfer.</summary>
    internal CancellationToken Token => abort.Token;

    /// <summary>Gets a value indicating whether the transfer is connecting, out of the abort's reach.</summary>
    internal bool IsConnecting
    {
        get
        {
            lock (gate)
            {
                return isConnecting;
            }
        }
    }

    /// <summary>Records that the transfer has started connecting.</summary>
    internal void NoteConnecting()
    {
        lock (gate)
        {
            isConnecting = true;
        }
    }

    /// <summary>Records that the transfer has connected, and aborts it if the run has been aborted.</summary>
    internal void NoteConnected()
    {
        lock (gate)
        {
            isConnecting = false;
        }

        CancelWhenReached();
    }

    private void NoteRunAborted()
    {
        lock (gate)
        {
            isRunAborted = true;
        }

        CancelWhenReached();
    }

    // Cancels outside the gate, as the cancellation runs the transfer's continuations on this thread.
    private void CancelWhenReached()
    {
        bool isReached;
        lock (gate)
        {
            isReached = isRunAborted && !isConnecting;
        }

        if (isReached)
        {
            abort.Cancel();
        }
    }
}
