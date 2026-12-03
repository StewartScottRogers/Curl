using System.Diagnostics.Tracing;
using System.Runtime.ExceptionServices;

namespace Curl.Engine;

[TestClass]
public sealed class MultiCallbackQueueTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    [TestMethod]
    public void Run_OnThePerformingThread_RunsAtOnce()
    {
        MultiCallbackQueue queue = new();
        int previous = queue.EnterPerform();

        int result = queue.Run(() => 7, CancellationToken.None);
        queue.LeavePerform(previous);

        Assert.AreEqual(7, result);
        Assert.IsFalse(queue.HasQueued);
    }

    [TestMethod]
    public void Run_TokenAlreadyCancelled_RunsAtOnceOnTheCallingThread()
    {
        MultiCallbackQueue queue = new();

        int result = queue.Run(() => Environment.CurrentManagedThreadId, new CancellationToken(canceled: true));

        Assert.AreEqual(Environment.CurrentManagedThreadId, result);
    }

    [TestMethod]
    public async Task Run_FromAnotherThread_WaitsUntilRunQueuedRunsItOnTheRunningThread()
    {
        MultiCallbackQueue queue = new();
        Task<int>[] callers = [Task.Run(() => queue.Run(() => Environment.CurrentManagedThreadId, CancellationToken.None)), Task.Run(() => queue.Run(() => Environment.CurrentManagedThreadId, CancellationToken.None))];
        await WaitUntilQueuedAsync(queue);
        Task arrived = queue.Arrived;

        while (!Task.WhenAll(callers).IsCompleted)
        {
            queue.RunQueued();
        }

        Assert.IsTrue(arrived.IsCompleted);
        CollectionAssert.AreEqual(new[] { Environment.CurrentManagedThreadId, Environment.CurrentManagedThreadId }, await Task.WhenAll(callers));
        Assert.IsFalse(queue.HasQueued);
        Assert.IsFalse(queue.Arrived.IsCompleted);
    }

    [TestMethod]
    public async Task RunQueued_TakingOneCallbackWhileAnotherIsQueued_KeepsTheArrivedSignalCompleted()
    {
        MultiCallbackQueue queue = new();
        bool? arrivedWhileFirstRuns = null;
        Task[] callers =
        [
            Task.Run(() => queue.Run(() => arrivedWhileFirstRuns ??= queue.Arrived.IsCompleted, CancellationToken.None)),
            Task.Run(() => queue.Run(() => arrivedWhileFirstRuns ??= queue.Arrived.IsCompleted, CancellationToken.None)),
        ];
        DateTime deadline = DateTime.UtcNow + Limit;
        while (queue.QueuedCount < 2 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(1);
        }

        Assert.AreEqual(2, queue.QueuedCount);

        while (!Task.WhenAll(callers).IsCompleted)
        {
            queue.RunQueued();
        }

        Assert.IsTrue(arrivedWhileFirstRuns);
    }

    [TestMethod]
    public async Task Run_CallbackThrows_ThrowsOnTheCallingThread()
    {
        MultiCallbackQueue queue = new();
        Task<int> caller = Task.Run(() => queue.Run<int>(() => throw new InvalidOperationException("from the callback"), CancellationToken.None));
        await WaitUntilQueuedAsync(queue);

        queue.RunQueued();

        InvalidOperationException thrown = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => caller);
        Assert.AreEqual("from the callback", thrown.Message);
    }

    [TestMethod]
    public async Task Run_CancelledWhileQueued_RunsOnTheCallingThreadAndNotAgainOnThePerform()
    {
        MultiCallbackQueue queue = new();
        using CancellationTokenSource cancellation = new();
        int runs = 0;
        Task<int> caller = Task.Run(() => queue.Run(() => Interlocked.Increment(ref runs), cancellation.Token));
        await WaitUntilQueuedAsync(queue);

        await cancellation.CancelAsync();
        int result = await caller.WaitAsync(Limit);
        queue.RunQueued();

        Assert.AreEqual(1, result);
        Assert.AreEqual(1, runs);
    }

    [TestMethod]
    public async Task Run_CancelledWhileThePerformRunsIt_WaitsForThatRun()
    {
        MultiCallbackQueue queue = new();
        using CancellationTokenSource cancellation = new();
        using ManualResetEventSlim started = new();
        using ManualResetEventSlim callerCancelled = new();
        int runs = 0;

        // The callback must not finish before the caller's wait has thrown, or the caller wakes to a run
        // already done and never reaches the cancelled-after-taken path; the throw is the event it waits for.
        void SignalCallerCancelled(object? sender, FirstChanceExceptionEventArgs e)
        {
            if (e.Exception is OperationCanceledException thrown && thrown.CancellationToken == cancellation.Token)
            {
                callerCancelled.Set();
            }
        }

        AppDomain.CurrentDomain.FirstChanceException += SignalCallerCancelled;
        try
        {
            Task<int> caller = Task.Run(() => queue.Run(
                () =>
                {
                    started.Set();
                    callerCancelled.Wait(Limit);
                    return Interlocked.Increment(ref runs);
                },
                cancellation.Token));
            await WaitUntilQueuedAsync(queue);
            Task perform = Task.Run(queue.RunQueued);
            Assert.IsTrue(started.Wait(Limit));

            await cancellation.CancelAsync();
            int result = await caller.WaitAsync(Limit);
            await perform.WaitAsync(Limit);

            Assert.IsTrue(callerCancelled.IsSet);
            Assert.AreEqual(1, result);
            Assert.AreEqual(1, runs);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= SignalCallerCancelled;
        }
    }

    [TestMethod]
    public async Task Run_CancelledByTheCallbackAfterThePerformTookIt_WaitsForThatRun()
    {
        MultiCallbackQueue queue = new();
        using CancellationTokenSource cancellation = new();
        int runs = 0;
        Task<int> caller = Task.Run(() => queue.Run(
            () =>
            {
                cancellation.Cancel();
                return Interlocked.Increment(ref runs);
            },
            cancellation.Token));
        await WaitUntilQueuedAsync(queue);

        queue.RunQueued();
        int result = await caller.WaitAsync(Limit);

        Assert.AreEqual(1, result);
        Assert.AreEqual(1, runs);
    }

    [TestMethod]
    public async Task Run_CancelledByTheCallbackWhileTheCallerWaits_WaitsForThatRun()
    {
        MultiCallbackQueue queue = new();
        using CancellationTokenSource cancellation = new();
        int runs = 0;
        int result = 0;
        Thread caller = new(() => result = queue.Run(() => Interlocked.Increment(ref runs), cancellation.Token));
        caller.Start();
        await WaitUntilQueuedAsync(queue);
        DateTime deadline = DateTime.UtcNow + Limit;
        while (!caller.ThreadState.HasFlag(ThreadState.WaitSleepJoin) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(1);
        }

        await cancellation.CancelAsync();
        queue.RunQueued();
        Assert.IsTrue(caller.Join(Limit));

        Assert.AreEqual(1, result);
        Assert.AreEqual(1, runs);
    }

    [TestMethod]
    public async Task RunQueued_CallbackQueuedWhileAnotherRuns_ResetsArrivedOnlyOnceTheQueueIsEmpty()
    {
        MultiCallbackQueue queue = new();
        Task<int>? second = null;
        bool arrivedWhileSecondQueued = false;
        Task<int> first = Task.Run(() => queue.Run(
            () =>
            {
                second = Task.Run(() => queue.Run(() => 2, CancellationToken.None));
                DateTime deadline = DateTime.UtcNow + Limit;
                while (!queue.HasQueued && DateTime.UtcNow < deadline)
                {
                    Thread.Yield();
                }

                arrivedWhileSecondQueued = queue.Arrived.IsCompleted;
                return 1;
            },
            CancellationToken.None));
        await WaitUntilQueuedAsync(queue);

        queue.RunQueued();

        Assert.AreEqual(1, await first.WaitAsync(Limit));
        Assert.IsNotNull(second);
        Assert.AreEqual(2, await second.WaitAsync(Limit));
        Assert.IsTrue(arrivedWhileSecondQueued);
        Assert.IsFalse(queue.HasQueued);
        Assert.IsFalse(queue.Arrived.IsCompleted);
    }

    // The thread asking for a callback blocks until a perform runs it, so a waiter woken through that thread's
    // own work queue resumes only when an idle pool thread takes it from there, which none does while the
    // shared queue has work: a multi wait then ran to its whole timeout on a loaded machine (BL-6090).
    [TestMethod]
    [DoNotParallelize]
    public async Task Arrived_CallbackAskedForOnAThreadPoolThreadWhileThePoolIsBusy_ResumesItsWaiter()
    {
        MultiCallbackQueue queue = new();
        using CancellationTokenSource busy = new(TimeSpan.FromSeconds(10));
        Task<bool> resumedWhileBusy = ResumesWhileBusyAsync(queue.Arrived, busy.Token);
        for (int item = 0; item < Environment.ProcessorCount * 4; item++)
        {
            KeepThePoolBusy(busy.Token);
        }

        Task<int> caller = Task.Run(() => queue.Run(() => 1, CancellationToken.None));
        bool resumed = await resumedWhileBusy;
        await busy.CancelAsync();
        queue.RunQueued();

        Assert.AreEqual(1, await caller.WaitAsync(Limit));
        Assert.IsTrue(resumed, "the waiter resumed only once the thread pool had no other work");
    }

    private static async Task<bool> ResumesWhileBusyAsync(Task arrived, CancellationToken busy)
    {
        await arrived.ConfigureAwait(false);
        return !busy.IsCancellationRequested;
    }

    // A transfer asking for a callback blocks its thread-pool thread until a perform runs the callback, and the
    // perform runs on the pool too. Blocked on an event the pool could not see, more callers than it had threads
    // were started only as its starvation check added one thread every half second or slower, so the HTTP/2 multi
    // upstream cases stalled past 20 seconds on a four-core runner (BL-6294). Seen as blocking, the pool adds threads
    // for them at once. The check is which of the pool's two ways added the threads - its runtime events name a
    // cooperative-blocking adjustment only for a wait it saw - not how long they took, which depends on the
    // machine's load (BL-6298). The pool adds threads for a wait it sees only below the GC's high-memory load, so the
    // project file tells it to ignore memory load. The perform starts only once every caller is blocked in the queue.
    [TestMethod]
    [DoNotParallelize]
    public async Task Run_MoreCallersOnThePoolThanItHasThreads_ThePoolAddsThreadsBecauseItSeesThemBlockedAndThePerformRunsEach()
    {
        using ThreadPoolAdjustmentListener adjustments = new();
        MultiCallbackQueue queue = new();
        ThreadPool.GetMinThreads(out int startedAtOnce, out _);
        int callerCount = Math.Max(ThreadPool.ThreadCount, startedAtOnce) + StarvedCallers;
        Task<int>[] callers = [.. Enumerable.Range(0, callerCount).Select(_ => Task.Run(() => queue.Run(() => 1, CancellationToken.None)))];

        bool allBlockedAtOnce = SpinWait.SpinUntil(() => queue.QueuedCount == callerCount, Limit);
        Task<int[]> allRun = Task.WhenAll(callers);
        while (allBlockedAtOnce && !allRun.IsCompleted)
        {
            queue.RunQueued();
        }

        Assert.IsTrue(allBlockedAtOnce, $"only {queue.QueuedCount} of {callerCount} callers were blocked in the queue at once");
        Assert.AreEqual(callerCount, (await allRun.WaitAsync(Limit)).Sum());
        Assert.IsTrue(
            SpinWait.SpinUntil(() => adjustments.CooperativeBlockingAdjustments > 0, Limit),
            "the thread pool added no thread because it saw a caller blocked: only its starvation check started them");
    }

    // Callers beyond the threads the pool has or starts without waiting, so the pool must add threads to start them.
    private const int StarvedCallers = 16;

    /// <summary>
    /// Counts the thread pool's thread-count adjustments made because a pool thread blocked in a wait the pool can see
    /// (reason <c>CooperativeBlocking</c> of the runtime's <c>ThreadPoolWorkerThreadAdjustmentAdjustment</c> event), as
    /// opposed to those its starvation check or hill climbing makes.
    /// </summary>
    private sealed class ThreadPoolAdjustmentListener : EventListener
    {
        private const string RuntimeEventSourceName = "Microsoft-Windows-DotNETRuntime";
        private const EventKeywords ThreadingKeyword = (EventKeywords)0x10000;
        private const uint CooperativeBlockingReason = 8;
        private int cooperativeBlockingAdjustments;

        public int CooperativeBlockingAdjustments => Volatile.Read(ref cooperativeBlockingAdjustments);

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == RuntimeEventSourceName)
            {
                EnableEvents(eventSource, EventLevel.Informational, ThreadingKeyword);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            if (eventData.EventName == "ThreadPoolWorkerThreadAdjustmentAdjustment"
                && eventData.PayloadNames?.IndexOf("Reason") is int reasonIndex and >= 0
                && Convert.ToUInt32(eventData.Payload![reasonIndex], System.Globalization.CultureInfo.InvariantCulture) == CooperativeBlockingReason)
            {
                Interlocked.Increment(ref cooperativeBlockingAdjustments);
            }
        }
    }

    // One work item that queues itself again on the pool's shared queue until the load is cancelled.
    private static void KeepThePoolBusy(CancellationToken busy) => ThreadPool.UnsafeQueueUserWorkItem(
        static token =>
        {
            Thread.SpinWait(2000);
            if (!token.IsCancellationRequested)
            {
                KeepThePoolBusy(token);
            }
        },
        busy,
        preferLocal: false);

    private static async Task WaitUntilQueuedAsync(MultiCallbackQueue queue)
    {
        DateTime deadline = DateTime.UtcNow + Limit;
        while (!queue.HasQueued && DateTime.UtcNow < deadline)
        {
            await Task.Delay(1);
        }
    }
}
