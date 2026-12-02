namespace Curl.Console;

/// <summary>
/// One <c>-Z</c> transfer's part in the <c>--fail-early</c> abort: the abort reaches it at once unless it is
/// connecting, and one that is connecting is aborted only once it has connected. curl 8.22.0 leaves a transfer
/// in its TCP connect, TLS handshake or SOCKS handshake to end by itself, with its own result (measured
/// 2026-11-29, BL-6167, ADR-1517). One that connects after the run has failed early is aborted as it connects,
/// without waiting for the run's abort, so it sends no request (BL-6182, ADR-1525).
/// </summary>
internal sealed class ParallelTransferAbort
{
    private readonly Lock gate = new();

    private readonly CancellationTokenSource abort = new();

    private readonly CancellationToken runFailedEarly;

    private readonly RunningTransferState transfer;

    private bool isRunAborted;

    private bool isConnecting;

    private bool hasConnectedAfterEarlyFailure;

    /// <summary>
    /// Makes the abort of a transfer of the run that fails early through <paramref name="runFailedEarly" /> and is
    /// aborted through <paramref name="runAbort" />.
    /// </summary>
    /// <param name="runFailedEarly">The token the first failure of a <c>--fail-early</c> run cancels.</param>
    /// <param name="runAbort">The token the run's <c>--fail-early</c> abort cancels.</param>
    /// <param name="transfer">The transfer, told when it connected after the run failed early (BL-6186).</param>
    internal ParallelTransferAbort(CancellationToken runFailedEarly, CancellationToken runAbort, RunningTransferState transfer)
    {
        this.runFailedEarly = runFailedEarly;
        this.transfer = transfer;
        runAbort.UnsafeRegister(static state => ((ParallelTransferAbort)state!).NoteRunAborted(), this);
    }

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

    /// <summary>
    /// Records that the transfer has connected, and aborts it if the run has been aborted, or if this ends a
    /// connect and the run has failed early.
    /// </summary>
    internal void NoteConnected()
    {
        lock (gate)
        {
            hasConnectedAfterEarlyFailure |= isConnecting && runFailedEarly.IsCancellationRequested;
            transfer.ConnectedAfterEarlyFailure |= hasConnectedAfterEarlyFailure;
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
            isReached = hasConnectedAfterEarlyFailure || (isRunAborted && !isConnecting);
        }

        if (isReached)
        {
            abort.Cancel();
        }
    }
}
