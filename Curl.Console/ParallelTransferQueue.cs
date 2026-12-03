using System.Threading.Channels;

namespace Curl.Console;

/// <summary>
/// Keeps at most <c>--parallel-max</c> transfers running under <c>-Z</c>: the runner waits for a free
/// slot before it starts the next transfer in command-line order, and a slot frees as any running
/// transfer ends (ADR-0127, decision 1). Each time before it waits for a transfer to end, it runs
/// <see cref="BeforeEachWait" />, so that the transfers the run's host queue freed start after any the
/// freed slot started (ADR-0768).
/// </summary>
/// <param name="maxRunning">The most transfers running at once, at least 1.</param>
internal sealed class ParallelTransferQueue(int maxRunning)
{
    /// <summary>The transfers started and not yet seen to end.</summary>
    private readonly List<Task> running = [];

    /// <summary>The transfers started, ended or not.</summary>
    private readonly List<Task> started = [];

    /// <summary>The added transfer held until the next one is set up; <see langword="null" /> while none is.</summary>
    private TaskCompletionSource? heldAddedTransfer;

    /// <summary>The added transfers held until the queue polls (<see cref="HoldAddedTransferUntilPolled" />), oldest first.</summary>
    private readonly Queue<TaskCompletionSource> heldUntilPolled = new();

    /// <summary>The ended transfers waiting for their turn to report (<see cref="WaitForReportTurnAsync" />), in the order they ended.</summary>
    private readonly Channel<TaskCompletionSource> awaitingReportTurn = Channel.CreateUnbounded<TaskCompletionSource>();

    /// <summary>
    /// Gets a value indicating whether fewer than the maximum transfers are counted as running, a
    /// transfer that ended and was not yet seen to end included.
    /// </summary>
    internal bool HasFreeSlot => running.Count < maxRunning;

    /// <summary>Gets a value indicating whether any transfer has been started.</summary>
    internal bool HasStartedAny => started.Count > 0;

    /// <summary>
    /// Gets or sets what runs each time before the queue waits for a transfer to end, once the caller has
    /// started every transfer it can for now: the run starts the transfers its host queue freed there
    /// (<see cref="ParallelHostQueue.StartReleased" />).
    /// </summary>
    internal Action BeforeEachWait { get; set; } = static () => { };

    /// <summary>
    /// Gets or sets the timestamp at which the run last began adding transfers: when it started its first,
    /// or when a slot came free after a wait. curl adds every transfer of such a batch at once and runs each
    /// one's <c>-m</c> from there, so a transfer that waits for its host counts its <c>-m</c> from this
    /// moment rather than from when its wait began (CGR-109, BL-3638).
    /// </summary>
    internal long BatchAddedTimestamp { get; set; }

    /// <summary>Waits until fewer than the maximum transfers are running.</summary>
    /// <returns>A task that completes when a transfer may start.</returns>
    internal async Task WaitForFreeSlotAsync()
    {
        while (running.Count >= maxRunning)
        {
            await WaitForOneToEndAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Counts a started transfer as running until it ends.</summary>
    /// <param name="transfer">The running transfer.</param>
    internal void Add(Task transfer)
    {
        running.Add(transfer);
        started.Add(transfer);
    }

    /// <summary>
    /// Holds the transfer about to be added until <see cref="ReleaseAddedTransfer" />, which each wait for a
    /// transfer to end also calls, as curl 8.22.0 sets the next transfer up before it performs the one it has
    /// just added (BL-6166).
    /// </summary>
    /// <returns>A task the transfer awaits before it is performed.</returns>
    internal Task HoldAddedTransfer()
    {
        heldAddedTransfer = new TaskCompletionSource();
        return heldAddedTransfer.Task;
    }

    /// <summary>
    /// Holds the transfer about to be added until the queue next waits for a transfer to end, when the oldest
    /// transfer so held is performed. curl 8.23.0 adds transfers, and sets each next one up, without performing any
    /// until it polls, and what it polls ends one transfer at a time in the order they were added, so a transfer
    /// that is not yet performed has written nothing when the next one's set-up truncates a shared <c>-D</c> file
    /// (BL-6248).
    /// </summary>
    /// <returns>A task the transfer awaits before it is performed.</returns>
    internal Task HoldAddedTransferUntilPolled()
    {
        TaskCompletionSource held = new();
        heldUntilPolled.Enqueue(held);
        return held.Task;
    }

    /// <summary>
    /// Lets the transfer <see cref="HoldAddedTransfer" /> holds, if any, be performed, running it until it first
    /// waits before this returns.
    /// </summary>
    internal void ReleaseAddedTransfer()
    {
        TaskCompletionSource? held = heldAddedTransfer;
        heldAddedTransfer = null;
        held?.SetResult();
    }

    /// <summary>
    /// Asks, for a transfer <see cref="HoldAddedTransfer" /> held that has now ended, for its turn to report. The
    /// queue gives one turn each time it waits for a transfer to end, to the one that ended first, as curl 8.22.0
    /// handles one ended transfer, adds the next and sets up the one after before it handles another, so the next
    /// transfer's setup warning is not preceded by more reports than curl writes (BL-6176, ADR-1522).
    /// </summary>
    /// <returns>A task the ended transfer awaits before it reports; it then ends.</returns>
    internal Task WaitForReportTurnAsync()
    {
        TaskCompletionSource turn = new();
        awaitingReportTurn.Writer.TryWrite(turn);
        return turn.Task;
    }

    /// <summary>Waits for every started transfer to end.</summary>
    /// <returns>A task that completes when they have, faulted if one did.</returns>
    internal async Task WhenAllEndedAsync()
    {
        while (running.Count > 0)
        {
            await WaitForOneToEndAsync().ConfigureAwait(false);
        }

        await Task.WhenAll(started).ConfigureAwait(false);
    }

    /// <summary>
    /// Releases any held transfer and runs <see cref="BeforeEachWait" />, then waits for a running transfer to
    /// end, giving a report turn if need be, and stops counting it.
    /// </summary>
    private async Task WaitForOneToEndAsync()
    {
        ReleaseAddedTransfer();
        if (heldUntilPolled.TryDequeue(out TaskCompletionSource? polled))
        {
            polled.SetResult();
        }

        BeforeEachWait();
        Task<Task> oneEnded = Task.WhenAny(running);
        await GiveReportTurnUnlessOneEndsFirstAsync(oneEnded).ConfigureAwait(false);
        running.Remove(await oneEnded.ConfigureAwait(false));
    }

    /// <summary>
    /// Waits until a running transfer has ended or one asks for its report turn, and in the second case gives the
    /// turn to the first that asked, whose report then ends it.
    /// </summary>
    /// <param name="oneEnded">Completes when a running transfer has ended.</param>
    /// <returns>A task that completes when a transfer has ended or a turn is given.</returns>
    private async Task GiveReportTurnUnlessOneEndsFirstAsync(Task oneEnded)
    {
        using CancellationTokenSource stopListening = new();
        Task turnAsked = awaitingReportTurn.Reader.WaitToReadAsync(stopListening.Token).AsTask();
        await Task.WhenAny(oneEnded, turnAsked).ConfigureAwait(false);
        if (!oneEnded.IsCompleted)
        {
            TaskCompletionSource turn = await awaitingReportTurn.Reader.ReadAsync(CancellationToken.None).ConfigureAwait(false);
            turn.SetResult();
        }

        await stopListening.CancelAsync().ConfigureAwait(false);
    }
}
