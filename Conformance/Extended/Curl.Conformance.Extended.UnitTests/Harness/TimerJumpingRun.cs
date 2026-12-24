using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.UnitTests.Coap.Messaging;

namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>
/// Runs <see cref="ExtendedConformanceHarness" /> for a case that ends by a time limit: the clock stands still until curl
/// waits in vain and then jumps from timer to timer, so the limit passes at once and never early (BL-7324).
/// </summary>
internal static class TimerJumpingRun
{
    /// <summary>Runs <paramref name="arguments" /> against <paramref name="route" />.</summary>
    /// <param name="curl">The curl entry point.</param>
    /// <param name="route">The reference server.</param>
    /// <param name="arguments">The command line, without the program name.</param>
    /// <param name="curlWaitsInVain">Whether the server has all that curl sends before it waits, so time may pass.</param>
    /// <returns>What the run ended with.</returns>
    public static async Task<CurlRunResult> RunAsync(InProcessCurlRunner curl, ReferenceRoute route, IReadOnlyList<string> arguments, Func<bool> curlWaitsInVain)
    {
        TimerJumpingClock clock = new();
        Task<CurlRunResult> run = ExtendedConformanceHarness.RunAsync(curl, [route], arguments, timeProvider: clock);
        long deadline = Environment.TickCount64 + (long)UnmovingClockRun.HangLimit.TotalMilliseconds;
        while (!run.IsCompleted && Environment.TickCount64 < deadline)
        {
            if (!curlWaitsInVain() || !clock.JumpToNextTimer())
            {
                await Task.Delay(1);
            }
        }

        return await UnmovingClockRun.EndingAsync(run, arguments, TimeSpan.Zero);
    }
}
