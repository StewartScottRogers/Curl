using System.Text;
using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z: creating the parallel run, its progress meter and its end.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Makes the state of a <c>-Z</c> run from its first option group, with the combined progress meter
    /// curl 8.21.0 draws in place of each transfer's own (<see cref="ParallelProgressMeter" />, BL-521)
    /// unless this runner writes no meter or <c>-s</c> or <c>--no-progress-meter</c> hides it; <c>-#</c>
    /// changes nothing, as curl ignores it under <c>-Z</c>.
    /// </summary>
    /// <param name="options">The first option group.</param>
    /// <returns>The run.</returns>
    private ParallelRun NewParallelRun(CommandLineOptions options)
    {
        ParallelRun run = new(options.ParallelMax, options.ParallelMaxHost, options.ParallelImmediate, timeProvider)
        {
            Transfers = new ParallelTransferMulti(engine.MultiInit()),
            ProgressMeter = writesProgressMeter && !options.Silent && !options.ProgressMeterOff
                ? new ParallelProgressMeter(timeProvider, writeGate, WriteParallelProgressMeter)
                : null,
        };
        return run;
    }

    /// <summary>
    /// Writes text of a <c>-Z</c> run's combined progress meter to standard error and flushes it, holding
    /// the run's <see cref="writeGate" />.
    /// </summary>
    /// <param name="text">The text.</param>
    private void WriteParallelProgressMeter(string text)
    {
        standardError.Write(Encoding.UTF8.GetBytes(text));
        standardError.Flush();
    }

    /// <summary>
    /// Ends a <c>-Z</c> run once every transfer has been started: waits for the running ones, writes
    /// what <c>--fail-early</c> left to report, in command-line order, closes the dispatches and then each
    /// <c>-D</c> and <c>-T</c> file kept open from set-up that no transfer took
    /// (<see cref="CloseSetUpStreamsNoTransferTookAsync" />).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="exitCode">
    /// What <see cref="TransferGroupsInOrderAsync" /> returned: <see langword="null" /> for a group whose
    /// request methods conflict.
    /// </param>
    /// <returns>
    /// <see langword="null" /> when <paramref name="exitCode" /> is; otherwise the code of the first
    /// transfer to fail, in completion order, or <see cref="CurlExitCode.Ok" /> (ADR-0127, decision 3).
    /// </returns>
    private async Task<CurlExitCode?> EndParallelRunAsync(ParallelRun run, CurlExitCode? exitCode)
    {
        // A first batch that ran out of URLs before it was complete starts now (BL-3699).
        await run.StartHeldAsync().ConfigureAwait(false);
        await run.EndAsync().ConfigureAwait(false);
        await CloseSetUpStreamsNoTransferTookAsync().ConfigureAwait(false);

        return exitCode is null ? null : run.ExitCode;
    }
}
