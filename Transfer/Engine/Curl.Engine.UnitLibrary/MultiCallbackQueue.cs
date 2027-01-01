using System.Runtime.ExceptionServices;

namespace Curl.Engine;

/// <summary>
/// The callbacks a multi handle's transfers have asked to run, which the thread calling the handle's
/// <c>curl_multi_perform</c> or <c>curl_multi_socket_action</c> runs inside the call (<see cref="RunQueued" />), as
/// libcurl calls every callback of a multi-driven transfer from inside those calls and on their thread
/// (CGR-033). A transfer's own thread waits on <see cref="Run{T}" /> until its callback has run; a callback asked
/// for on the performing thread itself (<see cref="EnterPerform" />) runs at once.
/// </summary>
internal sealed class MultiCallbackQueue
{
    private readonly Lock gate = new();
    private readonly Queue<QueuedCallback> queued = new();
    private readonly ManualResetEventSlim queuedEvent = new();
    private TaskCompletionSource arrived = NewArrivedSignal();
    private readonly Lock whereRaisedGate = new();
    private int performingThread;

    /// <summary>Gets whether a callback waits for the next perform.</summary>
    /// <summary>
    /// Gets or sets whether <see cref="Run{T}" /> runs every callback on the thread that raises it, one at a time, and
    /// queues none (<c>MultiOptions.CallbacksRunWhereRaised</c>, ADR-2046).
    /// </summary>
    public bool RunsWhereRaised { get; set; }

    public bool HasQueued => QueuedCount > 0;

    /// <summary>Gets how many callbacks wait for the next perform.</summary>
    public int QueuedCount
    {
        get
        {
            lock (gate)
            {
                return queued.Count;
            }
        }
    }

    /// <summary>Gets a task that completes when a callback is queued, or at once while one is.</summary>
    public Task Arrived
    {
        get
        {
            lock (gate)
            {
                return queued.Count > 0 ? Task.CompletedTask : arrived.Task;
            }
        }
    }

    /// <summary>Marks the calling thread as the one inside the handle's perform, until <see cref="LeavePerform" />.</summary>
    /// <returns>The thread marked before, which <see cref="LeavePerform" /> puts back.</returns>
    public int EnterPerform()
    {
        int previous = performingThread;
        performingThread = Environment.CurrentManagedThreadId;
        return previous;
    }

    /// <summary>Puts back the thread <see cref="EnterPerform" /> replaced.</summary>
    /// <param name="previous">What <see cref="EnterPerform" /> returned.</param>
    public void LeavePerform(int previous) => performingThread = previous;

    /// <summary>
    /// Gets how long <see cref="RunQueued" /> waits, after running a callback, for the transfer to ask for its next
    /// one: libcurl's perform hands a transfer every chunk its socket already holds in one call, and a transfer
    /// given its callback's answer asks for the next chunk's callback at once, so the call goes on until the
    /// transfer waits on the network.
    /// </summary>
    internal static TimeSpan FollowUpWait { get; } = TimeSpan.FromMilliseconds(20);

    /// <summary>
    /// Runs every callback queued, oldest first, on the calling thread, and each one queued within
    /// <see cref="FollowUpWait" /> of the last one run.
    /// </summary>
    public void RunQueued()
    {
        while (TryDequeue() is { } callback)
        {
            callback.RunWhenTaken();
            queuedEvent.Wait(FollowUpWait);
        }
    }

    /// <summary>
    /// Runs <paramref name="callback" /> on the performing thread: at once when the calling thread is it, else
    /// queued until the next perform runs it, the calling thread waiting. Once <paramref name="cancellationToken" />
    /// is cancelled (the transfer removed or the handle cleaned up) a callback not yet taken runs on the calling
    /// thread, so a transfer being torn down never waits for a perform that may not come.
    /// </summary>
    /// <typeparam name="T">The callback's result.</typeparam>
    /// <param name="callback">The callback.</param>
    /// <param name="cancellationToken">The transfer's token.</param>
    /// <returns>What the callback returned; an exception it threw is thrown again here.</returns>
    public T Run<T>(Func<T> callback, CancellationToken cancellationToken)
    {
        if (RunsWhereRaised)
        {
            lock (whereRaisedGate)
            {
                return callback();
            }
        }

        if (Environment.CurrentManagedThreadId == performingThread || cancellationToken.IsCancellationRequested)
        {
            return callback();
        }

        T result = default!;
        QueuedCallback queuedCallback = new(() => result = callback());
        Enqueue(queuedCallback);
        if (!queuedCallback.WaitUntilRun(cancellationToken))
        {
            return callback();
        }

        queuedCallback.Failure?.Throw();
        return result;
    }

    private static TaskCompletionSource NewArrivedSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private void Enqueue(QueuedCallback callback)
    {
        TaskCompletionSource waiting;
        lock (gate)
        {
            queued.Enqueue(callback);
            queuedEvent.Set();
            waiting = arrived;
            arrived = NewArrivedSignal();
        }

        // Completed through the pool's shared queue, never here: the calling thread blocks next, and a waiter put
        // on its own work queue resumes only once an idle thread takes it from there, which none does while the
        // shared queue has work, so a multi wait ran to its whole timeout on a loaded machine (BL-6090).
        ThreadPool.UnsafeQueueUserWorkItem(static signal => signal.SetResult(), waiting, preferLocal: false);
    }

    private QueuedCallback? TryDequeue()
    {
        lock (gate)
        {
            QueuedCallback? next = queued.TryDequeue(out QueuedCallback? callback) ? callback : null;
            if (queued.Count == 0)
            {
                queuedEvent.Reset();
            }

            return next;
        }
    }

    /// <summary>
    /// One queued callback, taken once: by the perform that runs it, or by its own thread when cancelled. Its thread
    /// waits on a task, not on an event: that thread is usually a thread-pool thread, and the perform that runs the
    /// callback usually needs one too, so the pool must see the wait as blocking and add a thread for it. Blocked on
    /// a <see cref="ManualResetEventSlim" /> it saw nothing and added a thread only every half second or slower, and
    /// the HTTP/2 multi upstream cases stalled past 20 seconds on a four-core runner (BL-6294).
    /// </summary>
    private sealed class QueuedCallback(Action run)
    {
        // Continuations run on the perform's thread: completing them through the pool would wait for a thread too.
        private readonly TaskCompletionSource ran = new();
        private int taken;

        public ExceptionDispatchInfo? Failure { get; private set; }

        public void RunWhenTaken()
        {
            if (!TryTake())
            {
                return;
            }

            try
            {
                run();
            }
            catch (Exception exception)
            {
                Failure = ExceptionDispatchInfo.Capture(exception);
            }
            finally
            {
                ran.SetResult();
            }
        }

        /// <summary>Waits until a perform has run the callback; false when cancelled before one took it.</summary>
        public bool WaitUntilRun(CancellationToken cancellationToken)
        {
            try
            {
                ran.Task.WaitAsync(cancellationToken).GetAwaiter().GetResult();
                return true;
            }
            catch (OperationCanceledException)
            {
                if (TryTake())
                {
                    return false;
                }

                ran.Task.GetAwaiter().GetResult();
                return true;
            }
        }

        private bool TryTake() => Interlocked.Exchange(ref taken, 1) == 0;
    }
}
