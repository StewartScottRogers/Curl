using System.Globalization;
using Curl.Api.Callbacks;
using Curl.Api.Codes;
using Curl.Api.EngineContracts;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib1925.c</c> (case 1925, curl 8.24.0): a WebSocket upgrade of the program's URL, whose server never answers,
/// on a multi handle with <c>CURLOPT_CONNECTTIMEOUT_MS</c> of 200 and no overall timeout. A debug callback notes the
/// moment the upgrade request is out (<see cref="CurlInfoType.HeaderOut"/>); the loop then pauses receiving once, before
/// any response is read, and the connect timeout must still fail the transfer. Up to 50 times the program performs,
/// pauses when the request is out, reads messages and polls for 100 ms; the transfer's <c>CURLMSG_DONE</c> writes
/// <c>transfer done: N</c>, and the program ends with <see cref="CurlCode.Ok"/> when that code is
/// <see cref="CurlCode.OperationTimedOut"/> and <see cref="LibTestErrorCodes.Failure"/> otherwise. When no message
/// comes, it writes <c>transfer did not time out</c>. Cleanup: the handle is removed from the multi handle, then the
/// multi handle and the easy handle are cleaned up.
/// </summary>
/// <param name="timeProvider">Where the program's hang timeout is measured from.</param>
public sealed class Lib1925(TimeProvider timeProvider) : ILibTest
{
    private const int Loops = 50;
    private const int PollMilliseconds = 100;

    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "lib1925";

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
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, LibTestClock clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        await using StreamWriter output = LibTestRun.StandardOutputWriter(context);
        steps.Result = LibTestErrorCodes.Failure;
        if (!steps.EasyInit(library, out CurlEasy? easy))
        {
            return;
        }

        await using (easy.ConfigureAwait(false))
        {
            var upgradeRequest = new UpgradeRequestWatch();
            // Libcurl takes these values without fail, so the easy_setopt macros' jumps to test_cleanup are left out.
            LibTestRun.SetOptionsUnchecked(easy, [(CurlOption.Url, context.Url), (CurlOption.Verbose, 1L), (CurlOption.Debugfunction, (DebugCallback)upgradeRequest.Watch), (CurlOption.ConnecttimeoutMs, 200L)]);
            if (!steps.MultiInit(library, out CurlMulti? multi))
            {
                return;
            }

            await using (multi.ConfigureAwait(false))
            {
                if (steps.MultiAddHandle(multi, easy))
                {
                    await WaitForTheTransferAsync(output, steps, multi, easy, upgradeRequest, clock, cancellationToken).ConfigureAwait(false);
                }

                _ = multi.RemoveHandle(easy);
            }
        }
    }

    /// <summary>The program's loop: the server never answers, so the connect timeout gets 5 seconds to trigger.</summary>
    private static async ValueTask WaitForTheTransferAsync(StreamWriter output, LibTestSteps steps, CurlMulti multi, CurlEasy easy, UpgradeRequestWatch upgradeRequest, LibTestClock clock, CancellationToken cancellationToken)
    {
        bool paused = false;
        for (int loops = 0; loops < Loops; loops++)
        {
            if (!(await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false)).GoesOn
                || !steps.AbortOnTestTimeout(clock))
            {
                return;
            }

            if (upgradeRequest.IsOut && !paused)
            {
                // The server never responds, so stop reading.
                _ = easy.Pause(CurlPause.Receive);
                paused = true;
            }

            if (ReadTransferDone(output, steps, multi))
            {
                return;
            }

            if (!(await steps.MultiPollAsync(multi, Memory<CurlWaitSocket>.Empty, PollMilliseconds, cancellationToken).ConfigureAwait(false)).GoesOn
                || !steps.AbortOnTestTimeout(clock))
            {
                return;
            }
        }

        output.Write("transfer did not time out\n");
    }

    /// <summary>Reads the first message waiting; a done message ends the program with its verdict.</summary>
    private static bool ReadTransferDone(StreamWriter output, LibTestSteps steps, CurlMulti multi)
    {
        if (multi.InfoRead(out _) is { Type: CurlMultiMessageType.Done } message)
        {
            output.Write(string.Create(CultureInfo.InvariantCulture, $"transfer done: {(int)message.Result}\n"));
            steps.Result = message.Result == CurlCode.OperationTimedOut ? CurlCode.Ok : LibTestErrorCodes.Failure;
            return true;
        }

        return false;
    }

    /// <summary>The program's <c>t1925_debug</c>: notes that the upgrade request is out.</summary>
    private sealed class UpgradeRequestWatch
    {
        public bool IsOut { get; private set; }

        public int Watch(CurlInfoType type, ReadOnlySpan<byte> data)
        {
            if (type == CurlInfoType.HeaderOut)
            {
                IsOut = true;
            }

            return 0;
        }
    }
}
