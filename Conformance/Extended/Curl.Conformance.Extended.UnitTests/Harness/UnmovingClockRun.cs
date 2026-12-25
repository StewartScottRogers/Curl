using Curl.Conformance.Extended.Harness;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.Extended.UnitTests.Harness;

/// <summary>
/// Runs <see cref="ExtendedConformanceHarness" /> on an <see cref="UnmovingClock" />, so no time limit of curl's, given or
/// built in, can end a case because the computer is busy (BL-7324). A run that would never end fails with the name of its test.
/// </summary>
internal static class UnmovingClockRun
{
    private static readonly DateTimeOffset Now = new(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);

    /// <summary>How long, on the computer's own clock, a run may take before it counts as one that never ends.</summary>
    internal static readonly TimeSpan HangLimit = TimeSpan.FromMinutes(5);

    /// <summary>Runs <paramref name="arguments" /> against <paramref name="routes" />.</summary>
    /// <param name="curl">The curl entry point.</param>
    /// <param name="routes">The reference servers.</param>
    /// <param name="arguments">The command line, without the program name.</param>
    /// <param name="environment">The whole environment curl sees; none when <see langword="null" />.</param>
    /// <param name="clock">The clock to run on, when the case needs a given instant.</param>
    /// <returns>What the run ended with.</returns>
    public static Task<CurlRunResult> RunAsync(
        InProcessCurlRunner curl,
        IReadOnlyList<ReferenceRoute> routes,
        IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string>? environment = null,
        UnmovingClock? clock = null) =>
        EndingAsync(ExtendedConformanceHarness.RunAsync(curl, routes, arguments, environment, clock ?? new UnmovingClock(Now)), arguments, HangLimit);

    /// <summary>Runs <paramref name="arguments" /> against <paramref name="routes" />, starting programs with <paramref name="processStarter" />.</summary>
    /// <param name="curl">The curl entry point.</param>
    /// <param name="routes">The reference servers.</param>
    /// <param name="arguments">The command line, without the program name.</param>
    /// <param name="processStarter">The stand-in that starts the programs the extension handlers run.</param>
    /// <param name="environment">The whole environment curl sees; none when <see langword="null" />.</param>
    /// <returns>What the run ended with.</returns>
    public static Task<CurlRunResult> RunAsync(
        InProcessCurlProcessRunner curl,
        IReadOnlyList<ReferenceRoute> routes,
        IReadOnlyList<string> arguments,
        IExtensionProcessStarter processStarter,
        IReadOnlyDictionary<string, string>? environment = null) =>
        EndingAsync(ExtendedConformanceHarness.RunAsync(curl, routes, arguments, processStarter, environment, new UnmovingClock(Now)), arguments, HangLimit);

    /// <summary>Waits for <paramref name="run" />, and fails naming the running test when it takes longer than <paramref name="limit" />.</summary>
    /// <param name="run">The run.</param>
    /// <param name="arguments">The run's command line, which the failure repeats.</param>
    /// <param name="limit">The longest wait, on the computer's own clock.</param>
    /// <returns>What the run ended with.</returns>
    /// <exception cref="TimeoutException">The run did not end in time.</exception>
    internal static async Task<CurlRunResult> EndingAsync(Task<CurlRunResult> run, IReadOnlyList<string> arguments, TimeSpan limit)
    {
        try
        {
            return await run.WaitAsync(limit).ConfigureAwait(false);
        }
        catch (TimeoutException) when (!run.IsCompleted)
        {
#pragma warning disable MSTESTEXP // MSTest's ambient context, as Curl.Kerberos.UnitTests uses it: a helper is not handed the running test's.
            throw new TimeoutException($"{TestContext.Current?.TestDisplayName}: \"curl {string.Join(' ', arguments)}\" had not ended after {limit}.");
#pragma warning restore MSTESTEXP
        }
    }
}
