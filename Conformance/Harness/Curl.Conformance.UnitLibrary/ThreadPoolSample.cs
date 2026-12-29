using System.Globalization;

namespace Curl.Conformance;

/// <summary>
/// What the process's thread pool, processor time and memory were at one moment of a test case, so a case that ran
/// past a time limit says whether the pool had work waiting (BL-7071, ADR-1709) and how the machine was scheduling (BL-7535).
/// </summary>
/// <param name="Due">When the sample was to be taken, counted from the start of the case; <see langword="null"/> for one taken when the failure was reported.</param>
/// <param name="Taken">When it was taken. Long after <paramref name="Due"/>, the sampling thread itself was held up, so more than the pool was slow.</param>
/// <param name="Threads">The pool's threads.</param>
/// <param name="MinimumThreads">The worker threads the pool starts on demand; above that it adds them slowly.</param>
/// <param name="PendingWorkItems">Work items queued and not started.</param>
/// <param name="CompletedWorkItems">Work items finished since the process began.</param>
/// <param name="ProcessorTime">The processor time the process has used.</param>
/// <param name="Processors">The processors the process may use.</param>
/// <param name="MemoryLoadBytes">The machine's memory in use at the last garbage collection; 0 before the first.</param>
/// <param name="HighMemoryLoadBytes">The load above which the garbage collector counts memory as short; 0 before the first collection.</param>
/// <param name="Scheduling">The process's priority and thread states and the machine's processor use, or <see langword="null"/> when not read.</param>
internal sealed record ThreadPoolSample(
    TimeSpan? Due,
    TimeSpan Taken,
    int Threads,
    int MinimumThreads,
    long PendingWorkItems,
    long CompletedWorkItems,
    TimeSpan ProcessorTime,
    int Processors,
    long MemoryLoadBytes,
    long HighMemoryLoadBytes,
    ProcessSchedulingSample? Scheduling = null)
{
    private const double BytesPerMebibyte = 1024 * 1024;

    /// <summary>Reads this process's figures now, on the calling thread; it queues nothing to the pool.</summary>
    /// <param name="due">When the sample was to be taken, or <see langword="null"/>.</param>
    /// <param name="taken">The time since the case started.</param>
    /// <param name="before">The scheduling figures of the sample before, or <see langword="null"/>.</param>
    /// <returns>The sample.</returns>
    public static ThreadPoolSample TakeNow(TimeSpan? due, TimeSpan taken, ProcessSchedulingSample? before = null)
    {
        ThreadPool.GetMinThreads(out int minimumThreads, out _);
        GCMemoryInfo memory = GC.GetGCMemoryInfo();
        return new ThreadPoolSample(
            due,
            taken,
            ThreadPool.ThreadCount,
            minimumThreads,
            ThreadPool.PendingWorkItemCount,
            ThreadPool.CompletedWorkItemCount,
            Environment.CpuUsage.TotalTime,
            Environment.ProcessorCount,
            memory.MemoryLoadBytes,
            memory.HighMemoryLoadThresholdBytes,
            ProcessSchedulingSample.TakeNow(taken, before));
    }

    /// <summary>Writes the sample as one line of a failure's text.</summary>
    /// <returns>Such as <c>at 30.0 s (due at 30 s): 4 pool threads (minimum 4), 61 work items pending, ...</c>.</returns>
    public override string ToString()
    {
        string due = Due is { } time ? string.Create(CultureInfo.InvariantCulture, $"due at {time.TotalSeconds} s") : "when reported";
        string scheduling = Scheduling is null ? string.Empty : $", {Scheduling}";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"at {Taken.TotalSeconds:F1} s ({due}): {Threads} pool threads (minimum {MinimumThreads}), {PendingWorkItems} work items pending, {CompletedWorkItems} completed, {ProcessorTime.TotalSeconds:F1} s of processor time on {Processors} processors, memory load {MemoryLoadBytes / BytesPerMebibyte:F0} MiB (high above {HighMemoryLoadBytes / BytesPerMebibyte:F0} MiB){scheduling}");
    }
}
