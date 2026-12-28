namespace Curl.Original.Protocol.Http;

/// <summary>
/// Lets the response be read and delivered while the request body is still being sent (BL-7363). From
/// <see cref="HandOver" /> on, the upload and the reading of the response take turns: one of them runs at a time, and
/// gives up its turn only while it waits for the network, the body's source or the clock. So what they report comes
/// from one of them at a time, as it does from curl, which does both in one loop.
/// </summary>
internal sealed class HttpUploadTurns
{
    private readonly SemaphoreSlim turn = new(0, 1);

    private readonly TaskCompletionSource handedOver = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a value indicating whether the response is read while the upload goes on.</summary>
    internal bool AreTaken { get; private set; }

    /// <summary>Gets the task that completes once the response is to be read while the upload goes on.</summary>
    internal Task HandedOver => handedOver.Task;

    /// <summary>
    /// Has the response read from here on. The upload calls it, and keeps its turn until it next waits.
    /// </summary>
    internal void HandOver()
    {
        AreTaken = true;
        handedOver.TrySetResult();
    }

    /// <summary>Waits for the other side to give up its turn.</summary>
    /// <returns>A task that completes when the caller has the turn.</returns>
    internal Task TakeAsync() => turn.WaitAsync();

    /// <summary>Gives up the caller's turn.</summary>
    internal void GiveUp() => turn.Release();

    /// <summary>Waits for <paramref name="task" /> and gives up the caller's turn meanwhile, once turns are taken.</summary>
    /// <param name="task">What to wait for.</param>
    /// <returns>A task that ends as <paramref name="task" /> does, with the turn the caller's again.</returns>
    internal async ValueTask AwaitOutOfTurnAsync(Task task)
    {
        if (!AreTaken || task.IsCompleted)
        {
            await task.ConfigureAwait(false);
            return;
        }

        GiveUp();
        await Task.WhenAny(task).ConfigureAwait(false);
        await TakeAsync().ConfigureAwait(false);
        await task.ConfigureAwait(false);
    }

    private readonly TaskCompletionSource uploadFailed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Ends a wait for the response (<see cref="AwaitResponseAsync" />) with the failure that stopped the upload.</summary>
    /// <param name="failure">Why the body could not be sent.</param>
    internal void FailResponseWait(HttpTransferException failure) => uploadFailed.TrySetException(failure);

    /// <summary>
    /// Waits for a read of an HTTP/2 or HTTP/3 stream's response as <see cref="AwaitOutOfTurnAsync" /> does, ending also
    /// when the upload beside it fails (<see cref="FailResponseWait" />).
    /// </summary>
    /// <param name="read">The read waited for.</param>
    /// <param name="isUploadToLookAgain">
    /// Whether the upload has to look at what has arrived before a later read can wait. The turn is then given up even when
    /// <paramref name="read" /> has completed, as else the reads would keep it and complete at once for ever.
    /// </param>
    /// <returns>A task that ends as <paramref name="read" /> does, or with the upload's failure.</returns>
    /// <exception cref="HttpTransferException">The upload failed.</exception>
    internal async ValueTask AwaitResponseAsync(Task read, bool isUploadToLookAgain)
    {
        if (isUploadToLookAgain && read.IsCompleted)
        {
            GiveUp();
            await Task.Yield();
            await TakeAsync().ConfigureAwait(false);
        }

        await AwaitOutOfTurnAsync(Task.WhenAny(read, uploadFailed.Task)).ConfigureAwait(false);
        await (uploadFailed.Task.IsCompleted ? uploadFailed.Task : read).ConfigureAwait(false);
    }
}
