using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Info;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3231.c</c> (cases 3231 and 3232): a <c>CURLOPT_CONNECT_ONLY</c> transfer through a multi handle limited to one
/// connection per host (case 3232: one connection in total) must keep its socket while an HTTP transfer to the same
/// server waits for a connection slot, and must let that transfer go on once the connect-only handle is removed and cleaned up.
/// Each failed check writes its line on stderr and ends with <see cref="LibTestErrorCodes.Failure"/>.
/// Cleanup: each handle still held is removed from the multi handle, then both easy handles and the multi handle are cleaned up.
/// </summary>
/// <param name="timeProvider">Where the program's hang timeout is measured from.</param>
public sealed class Lib3231(TimeProvider timeProvider) : ILibTest
{
    private const long SocketBad = -1;

    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "lib3231";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var clock = new LibTestClock(timeProvider);
        clock.StartTestTiming();
        return LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, clock, cancellationToken));
    }

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context; its <see cref="LibTestContext.TestNumber"/> 3232 picks the total limit.</param>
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
        if (!steps.MultiInit(library, out CurlMulti? multi))
        {
            return;
        }

        await using (multi.ConfigureAwait(false))
        {
            // A long limit is always accepted, so the multi_setopt macro's jump to test_cleanup is left out.
            _ = multi.SetOption(context.TestNumber == 3232 ? CurlMultiOption.MaxTotalConnections : CurlMultiOption.MaxHostConnections, 1L);
            await WithHandlesAsync(context, steps, library, multi, clock, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async ValueTask WithHandlesAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CurlMulti multi, LibTestClock clock, CancellationToken cancellationToken)
    {
        if (!steps.EasyInit(library, out CurlEasy? connectOnly))
        {
            return;
        }

        await using (connectOnly.ConfigureAwait(false))
        {
            if (!steps.EasyInit(library, out CurlEasy? http))
            {
                return;
            }

            await using (http.ConfigureAwait(false))
            {
                await TransfersAsync(context, steps, multi, connectOnly, http, clock, cancellationToken).ConfigureAwait(false);
                _ = multi.RemoveHandle(connectOnly);
                _ = multi.RemoveHandle(http);
            }
        }
    }

    private static async ValueTask TransfersAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy connectOnly, CurlEasy http, LibTestClock clock, CancellationToken cancellationToken)
    {
        // Libcurl takes these values without fail, so the easy_setopt macros' jumps to test_cleanup are left out.
        LibTestRun.SetOptionsUnchecked(connectOnly, [(CurlOption.Url, context.Url), (CurlOption.ConnectOnly, 1L), (CurlOption.Verbose, 1L)]);
        if (!steps.MultiAddHandle(multi, connectOnly)
            || !await CompleteAsync(context, steps, multi, connectOnly, clock, cancellationToken).ConfigureAwait(false)
            || !HoldsSocket(context, steps, connectOnly, "CONNECT_ONLY did not retain its socket\n")
            || !await CompeteForSlotAsync(context, steps, multi, connectOnly, http, cancellationToken).ConfigureAwait(false)
            || !steps.MultiRemoveHandle(multi, connectOnly))
        {
            return;
        }

        await connectOnly.DisposeAsync().ConfigureAwait(false);
        _ = await CompleteAsync(context, steps, multi, http, clock, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Adds the HTTP transfer beside the connect-only handle, which the application still owns, and checks it kept its socket while the HTTP transfer waited.</summary>
    private static async ValueTask<bool> CompeteForSlotAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy connectOnly, CurlEasy http, CancellationToken cancellationToken)
    {
        LibTestRun.SetOptionsUnchecked(http, [(CurlOption.Url, context.Url), (CurlOption.Verbose, 1L)]);
        if (!steps.MultiAddHandle(multi, http))
        {
            return false;
        }

        var (goesOn, _) = await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false);
        return goesOn
            && HoldsSocket(context, steps, connectOnly, "Connection limit evicted the CONNECT_ONLY socket\n")
            && IsWaitingForSlot(context, steps, multi);
    }

    /// <summary><c>connect_only_complete</c>: performs and polls until nothing runs, then takes the one <c>CURLMSG_DONE</c> for <paramref name="easy"/>.</summary>
    private static async ValueTask<bool> CompleteAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy easy, LibTestClock clock, CancellationToken cancellationToken)
    {
        while (true)
        {
            var (goesOn, running) = await steps.PerformAndCheckTimeoutAsync(multi, clock, cancellationToken).ConfigureAwait(false);
            if (!goesOn)
            {
                return false;
            }

            if (running == 0)
            {
                break;
            }

            if (!(await steps.MultiPollAsync(multi, Memory<CurlWaitSocket>.Empty, 1000, cancellationToken).ConfigureAwait(false)).GoesOn)
            {
                return false;
            }
        }

        CurlMessage? message = multi.InfoRead(out int messagesLeft);
        if (Lib2453.IsTheOneCompletionOf(message, easy, messagesLeft))
        {
            return true;
        }

        context.StandardError.Write("Unexpected transfer completion\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }

    private static bool HoldsSocket(LibTestContext context, LibTestSteps steps, CurlEasy easy, string failureLine)
    {
        // curl_easy_getinfo answers Ok for CURLINFO_ACTIVESOCKET, so the call's jump to test_cleanup is left out.
        _ = easy.GetInfo(CurlInfo.Activesocket, out long socket);
        if (socket != SocketBad)
        {
            return true;
        }

        context.StandardError.Write(failureLine);
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }

    private static bool IsWaitingForSlot(LibTestContext context, LibTestSteps steps, CurlMulti multi)
    {
        if (multi.GetInfo(CurlMultiInfo.TransfersPending, out long pending) == CurlMultiCode.Ok && pending == 1)
        {
            return true;
        }

        context.StandardError.Write("HTTP transfer did not wait for a connection slot\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }
}
