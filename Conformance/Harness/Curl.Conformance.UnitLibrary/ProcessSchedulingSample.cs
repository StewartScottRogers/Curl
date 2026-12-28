using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Curl.Conformance;

/// <summary>
/// How the machine was scheduling at one moment of a late test case, so that a process starved of processors can be
/// told from one whose threads are blocked (BL-7535).
/// </summary>
/// <param name="PriorityClass">This process's priority class, or <c>unreadable</c>.</param>
/// <param name="ThreadStates">This process's threads counted by state, and by wait reason for a waiting one, most first.</param>
/// <param name="ProcessorTimes">The processor time each process that may be read has used, by process ID.</param>
/// <param name="Taken">When it was taken, counted from the start of the case.</param>
/// <param name="MachineBusy">
/// The share of all processors that the processes read used since the sample before, from 0 to 1; <see langword="null"/>
/// for a first sample.
/// </param>
internal sealed record ProcessSchedulingSample(
    string PriorityClass,
    string ThreadStates,
    IReadOnlyDictionary<int, TimeSpan> ProcessorTimes,
    TimeSpan Taken,
    double? MachineBusy)
{
    private const string Unreadable = "unreadable";

    /// <summary>Reads the figures now, on the calling thread.</summary>
    /// <param name="taken">The time since the case started.</param>
    /// <param name="before">The sample to measure the machine's processor use from, or <see langword="null"/>.</param>
    /// <returns>The sample.</returns>
    public static ProcessSchedulingSample TakeNow(TimeSpan taken, ProcessSchedulingSample? before)
    {
        using Process current = Process.GetCurrentProcess();
        Dictionary<int, TimeSpan> processorTimes = ReadProcessorTimes();
        return new ProcessSchedulingSample(
            Read(() => current.PriorityClass.ToString(), Unreadable),
            CountThreadStates(current),
            processorTimes,
            taken,
            before is null ? null : BusyShare(before.ProcessorTimes, processorTimes, taken - before.Taken, Environment.ProcessorCount));
    }

    /// <summary>Writes the sample as part of a sample's line.</summary>
    /// <returns>Such as <c>priority Normal, threads 21 Wait/UserRequest and 2 Running, machine processors 35 % busy (210 processes read)</c>.</returns>
    public override string ToString()
    {
        string busy = MachineBusy is { } share
            ? string.Create(CultureInfo.InvariantCulture, $"{share * 100:F0} % busy since the sample before")
            : "use not yet measured";
        return string.Create(CultureInfo.InvariantCulture, $"priority {PriorityClass}, threads {ThreadStates}, machine processors {busy} ({ProcessorTimes.Count} processes read)");
    }

    // Only processes in both readings count: one that started or ended in between is left out.
    internal static double BusyShare(IReadOnlyDictionary<int, TimeSpan> before, IReadOnlyDictionary<int, TimeSpan> after, TimeSpan window, int processors)
    {
        double used = after.Sum(process => before.TryGetValue(process.Key, out TimeSpan earlier) ? (process.Value - earlier).TotalSeconds : 0);
        return window > TimeSpan.Zero ? used / (window.TotalSeconds * processors) : 0;
    }

    // A figure the platform does not give, or a process that may not be opened or has ended, is the fallback.
    internal static T Read<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
        {
            return fallback;
        }
    }

    internal static string DescribeThreadState(System.Diagnostics.ThreadState state, Func<ThreadWaitReason> waitReason) =>
        state == System.Diagnostics.ThreadState.Wait ? $"Wait/{waitReason()}" : state.ToString();

    private static string CountThreadStates(Process process) =>
        string.Join(
            " and ",
            process.Threads.Cast<ProcessThread>()
                .Select(thread => Read(() => DescribeThreadState(thread.ThreadState, () => thread.WaitReason), Unreadable))
                .GroupBy(state => state)
                .OrderByDescending(states => states.Count())
                .Select(states => string.Create(CultureInfo.InvariantCulture, $"{states.Count()} {states.Key}")));

    // Process 0 is left out: on Windows its processor time is the processors' idle time. A process that may not be
    // read is left out too.
    internal static void AddProcessorTime(Dictionary<int, TimeSpan> times, int processId, Func<TimeSpan> read)
    {
        if (processId != 0 && Read<TimeSpan?>(() => read(), null) is { } time)
        {
            times[processId] = time;
        }
    }

    private static Dictionary<int, TimeSpan> ReadProcessorTimes()
    {
        Dictionary<int, TimeSpan> times = [];
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                AddProcessorTime(times, process.Id, () => process.TotalProcessorTime);
            }
        }

        return times;
    }
}
