using System.Collections.Concurrent;
using Curl.Conformance.Extended.Harness;

namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>
/// An <see cref="UnmovingClock" /> on which only the waits of <paramref name="wait" /> end, each when the case says so, so a
/// case about one of curl's own waits needs no other timer to hold still on a busy computer (BL-7324).
/// </summary>
/// <param name="wait">How long the waits that can end are, as curl asks for them.</param>
internal sealed class SelectedWaitClock(TimeSpan wait) : UnmovingClock(new(2026, 11, 2, 0, 0, 0, TimeSpan.Zero))
{
    private readonly ConcurrentQueue<Action> pendingWaits = [];

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime == wait)
        {
            pendingWaits.Enqueue(() => callback(state));
        }

        return base.CreateTimer(callback, state, dueTime, period);
    }

    /// <summary>Returns once curl is in its next such wait, or <paramref name="run" /> has ended.</summary>
    /// <param name="run">The curl run.</param>
    /// <returns>A task that ends then.</returns>
    public async Task UntilCurlWaitsAsync(Task run)
    {
        while (pendingWaits.IsEmpty && !run.IsCompleted)
        {
            await Task.Delay(1);
        }
    }

    /// <summary>Ends curl's next such wait as soon as curl is in it; does nothing once <paramref name="run" /> has ended.</summary>
    /// <param name="run">The curl run.</param>
    /// <returns>A task that ends once the wait has.</returns>
    public async Task EndNextWaitAsync(Task run)
    {
        await UntilCurlWaitsAsync(run);
        if (pendingWaits.TryDequeue(out Action? end))
        {
            end();
        }
    }

    /// <summary>Ends every such wait as soon as curl is in it, until <paramref name="run" /> ends.</summary>
    /// <param name="run">The curl run, on this clock.</param>
    /// <param name="arguments">The run's command line, which the failure of a run that never ends repeats.</param>
    /// <returns>What the run ended with.</returns>
    public async Task<CurlRunResult> EndingEachWaitAsync(Task<CurlRunResult> run, IReadOnlyList<string> arguments)
    {
        Task<CurlRunResult> ending = UnmovingClockRun.EndingAsync(run, arguments, UnmovingClockRun.HangLimit);
        while (!ending.IsCompleted)
        {
            await EndNextWaitAsync(ending);
        }

        return await ending;
    }
}
