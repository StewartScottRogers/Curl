using System.Globalization;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1924.c</c> (case 1924): a multi handle limited to one connection in total holds a first transfer whose write
/// callback pauses, so it keeps the only connection busy, and queues a second with a <c>CURLOPT_CONNECTTIMEOUT_MS</c> of
/// 200 and no overall timeout. Up to 50 times the program performs, reads messages and polls for 100 ms; the queued
/// transfer's <c>CURLMSG_DONE</c> writes <c>queued transfer done: N</c>, and the program ends with
/// <see cref="CurlCode.Ok"/> when that code is <see cref="CurlCode.OperationTimedOut"/> and
/// <see cref="LibTestErrorCodes.Failure"/> otherwise. When no message comes, it writes <c>queued transfer did not time out</c>.
/// Cleanup: the queued, then the busy handle is removed from the multi handle, then the multi handle and both easy
/// handles are cleaned up.
/// </summary>
/// <param name="timeProvider">Where the program's hang timeout is measured from.</param>
public sealed class Lib1924(TimeProvider timeProvider) : ILibTest
{
    private const int Loops = 50;
    private const int PollMilliseconds = 100;

    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "lib1924";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var clock = new LibTestClock(timeProvider);
        clock.StartTestTiming();
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, clock, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="clock">The program's clock, started by <see cref="LibTestClock.StartTestTiming"/>.</param>
    /// <param name="cancellationToken">Stops the transfers.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, LibTestClock clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        await using StreamWriter output = LibTestRun.StandardOutputWriter(context);
        if (!steps.EasyInit(library, out CurlEasy? busy))
        {
            return;
        }

        await using (busy.ConfigureAwait(false))
        {
            if (!steps.EasyInit(library, out CurlEasy? queued))
            {
                return;
            }

            await using (queued.ConfigureAwait(false))
            {
                await WithMultiAsync(context, output, steps, library, busy, queued, clock, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static async ValueTask WithMultiAsync(LibTestContext context, StreamWriter output, LibTestSteps steps, CurlLibrary library, CurlEasy busy, CurlEasy queued, LibTestClock clock, CancellationToken cancellationToken)
    {
        // Libcurl takes these values without fail, so the easy_setopt macros' jumps to test_cleanup are left out.
        LibTestRun.SetOptionsUnchecked(busy, [(CurlOption.Url, context.Url), (CurlOption.Writefunction, (WriteCallback)(_ => WriteCallbackResult.Pause))]);
        LibTestRun.SetOptionsUnchecked(queued, [(CurlOption.Url, context.Url), (CurlOption.Verbose, 1L), (CurlOption.ConnecttimeoutMs, 200L)]);
        if (!steps.MultiInit(library, out CurlMulti? multi))
        {
            return;
        }

        await using (multi.ConfigureAwait(false))
        {
            // A long limit is always accepted, so the multi_setopt macro's jump to test_cleanup is left out.
            _ = multi.SetOption(CurlMultiOption.MaxTotalConnections, 1L);
            if (steps.MultiAddHandle(multi, busy) && steps.MultiAddHandle(multi, queued))
            {
                await WaitForTheQueuedTransferAsync(output, steps, multi, queued, clock, cancellationToken).ConfigureAwait(false);
            }

            _ = multi.RemoveHandle(queued);
            _ = multi.RemoveHandle(busy);
        }
    }

    /// <summary>The program's loop: the paused transfer never ends, so the queued one gets 5 seconds.</summary>
    private static async ValueTask WaitForTheQueuedTransferAsync(StreamWriter output, LibTestSteps steps, CurlMulti multi, CurlEasy queued, LibTestClock clock, CancellationToken cancellationToken)
    {
        for (int loops = 0; loops < Loops; loops++)
        {
            if (!(await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false)).GoesOn
                || !steps.AbortOnTestTimeout(clock))
            {
                return;
            }

            if (ReadQueuedTransferDone(output, steps, multi, queued))
            {
                return;
            }

            if (!(await steps.MultiPollAsync(multi, Memory<CurlWaitSocket>.Empty, PollMilliseconds, cancellationToken).ConfigureAwait(false)).GoesOn
                || !steps.AbortOnTestTimeout(clock))
            {
                return;
            }
        }

        output.Write("queued transfer did not time out\n");
    }

    /// <summary>Reads every message waiting; the done message of the queued transfer ends the program with its verdict.</summary>
    private static bool ReadQueuedTransferDone(StreamWriter output, LibTestSteps steps, CurlMulti multi, CurlEasy queued)
    {
        while (multi.InfoRead(out _) is { } message)
        {
            if (message.Type == CurlMultiMessageType.Done && ReferenceEquals(message.Easy, queued))
            {
                output.Write(string.Create(CultureInfo.InvariantCulture, $"queued transfer done: {(int)message.Result}\n"));
                steps.Result = message.Result == CurlCode.OperationTimedOut ? CurlCode.Ok : LibTestErrorCodes.Failure;
                return true;
            }
        }

        return false;
    }
}
