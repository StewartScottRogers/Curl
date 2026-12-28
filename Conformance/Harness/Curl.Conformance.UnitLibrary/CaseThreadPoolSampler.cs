namespace Curl.Conformance;

/// <summary>
/// Samples the thread pool while one test case runs, at each time it is given, and adds the samples to the failure of
/// a case that ran past the first of them (BL-7071, ADR-1709), or gives them for one that passed late (BL-7535). The samples are taken on a thread of its own, never
/// through a timer, whose callback needs a pool thread: a pool with none to spare is what it is there to show.
/// </summary>
internal sealed class CaseThreadPoolSampler : IDisposable
{
    // A plain object rather than a Lock: Dispose ends the sampling thread's wait through Monitor.
    private readonly object gate = new();
    private readonly List<ThreadPoolSample> samples = [];
    private readonly TimeProvider timeProvider;
    private readonly long started;
    private bool stopped;

    /// <summary>Starts sampling; the case starts now.</summary>
    /// <param name="timeProvider">The clock each sample's time is read from.</param>
    /// <param name="sampleTimes">When to sample, counted from now, earliest first.</param>
    public CaseThreadPoolSampler(TimeProvider timeProvider, params TimeSpan[] sampleTimes)
    {
        this.timeProvider = timeProvider;
        started = timeProvider.GetTimestamp();
        SamplingThread = new Thread(() => SampleAtEach(sampleTimes)) { IsBackground = true, Name = "Conformance case thread pool sampler" };
        SamplingThread.Start();
    }

    /// <summary>Gets the thread the timed samples are taken on.</summary>
    internal Thread SamplingThread { get; }

    /// <summary>
    /// Adds the samples taken so far, and one taken now on the calling thread, to a failure's detail. The last one
    /// shows how late the failure reached the caller.
    /// </summary>
    /// <param name="outcome">How the case ended.</param>
    /// <returns>
    /// <paramref name="outcome"/> itself when the case did not fail or ended before the first sample; otherwise the
    /// failure with the samples after its detail.
    /// </returns>
    public UpstreamCaseOutcome AddSamplesTo(UpstreamCaseOutcome outcome)
    {
        return outcome.Kind == UpstreamCaseOutcomeKind.Failed && DescribeSamples() is { } described
            ? UpstreamCaseOutcome.Failed($"{outcome.Detail}\n{described}")
            : outcome;
    }

    /// <summary>Writes the samples taken so far, and one taken now on the calling thread, for a case that ran late.</summary>
    /// <returns>The text, or <see langword="null"/> when the case ended before the first sample.</returns>
    public string? DescribeSamples()
    {
        lock (gate)
        {
            return samples.Count > 0
                ? $"Thread pool while the case ran:\n  {string.Join("\n  ", [.. samples, TakeSample(due: null)])}"
                : null;
        }
    }

    /// <summary>Ends the sampling; a sample not yet due is never taken.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            stopped = true;
            Monitor.PulseAll(gate);
        }
    }

    private void SampleAtEach(TimeSpan[] sampleTimes)
    {
        lock (gate)
        {
            foreach (TimeSpan due in sampleTimes)
            {
                if (StopsBefore(due))
                {
                    return;
                }

                samples.Add(TakeSample(due));
            }
        }
    }

    // Monitor.Wait lets the gate go while it waits, and answers true only when Dispose pulsed it.
    private bool StopsBefore(TimeSpan due)
    {
        TimeSpan left = due - timeProvider.GetElapsedTime(started);
        return stopped || Monitor.Wait(gate, left > TimeSpan.Zero ? left : TimeSpan.Zero);
    }

    private ThreadPoolSample TakeSample(TimeSpan? due) =>
        ThreadPoolSample.TakeNow(due, timeProvider.GetElapsedTime(started), samples.Count > 0 ? samples[^1].Scheduling : null);
}
