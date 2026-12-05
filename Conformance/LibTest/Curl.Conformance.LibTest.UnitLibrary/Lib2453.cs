using System.Globalization;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib2453.c</c>: one transfer through a multi handle while <c>CURLMINFO_XFERS_DONE</c>, the unread completion messages,
/// is checked to be 0 before the transfer, 1 once it ended, and 0 again after <c>curl_multi_info_read</c> took the one
/// <c>CURLMSG_DONE</c> for the handle. A wrong count writes <c>Expected N unread completion messages, got M</c> on stderr and ends
/// with <see cref="LibTestErrorCodes.Failure"/>; a failing count or poll ends with <see cref="LibTestErrorCodes.Multi"/>.
/// After <c>curl_multi_remove_handle</c> a perform must leave nothing running. Cleanup: the handle is removed from the
/// multi handle, then the easy handle and the multi handle are cleaned up.
/// </summary>
/// <param name="timeProvider">Where the program's hang timeout is measured from.</param>
public sealed class Lib2453(TimeProvider timeProvider) : ILibTest
{
    private readonly TimeProvider timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <inheritdoc/>
    public string ProgramName => "lib2453";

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
        if (!steps.MultiInit(library, out CurlMulti? multi))
        {
            return;
        }

        await using (multi.ConfigureAwait(false))
        {
            if (!steps.EasyInit(library, out CurlEasy? easy))
            {
                return;
            }

            await using (easy.ConfigureAwait(false))
            {
                await TransferAsync(context, steps, multi, easy, clock, cancellationToken).ConfigureAwait(false);
                _ = multi.RemoveHandle(easy);
            }
        }
    }

    private static async ValueTask TransferAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy easy, LibTestClock clock, CancellationToken cancellationToken)
    {
        if (!AddWithNothingDone(context, steps, multi, easy)
            || !await PollUntilDoneAsync(context, steps, multi, clock, cancellationToken).ConfigureAwait(false)
            || !TakeTheCompletion(context, steps, multi, easy))
        {
            return;
        }

        var (goesOn, running) = await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false);
        if (goesOn && running != 0)
        {
            context.StandardError.Write("Completed transfer still counted as running\n");
            steps.Result = LibTestErrorCodes.Failure;
        }
    }

    private static bool AddWithNothingDone(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy easy)
    {
        if (!ExpectTransfersDone(context, steps, multi, 0))
        {
            return false;
        }

        // Libcurl takes any URL string without fail, so the easy_setopt macro's jump to test_cleanup is left out.
        LibTestRun.SetOptionsUnchecked(easy, [(CurlOption.Url, context.Url)]);
        return steps.MultiAddHandle(multi, easy);
    }

    private static bool TakeTheCompletion(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy easy) =>
        ExpectTransfersDone(context, steps, multi, 1)
        && ExpectOneCompletion(context, steps, multi, easy)
        && ExpectTransfersDone(context, steps, multi, 0)
        && steps.MultiRemoveHandle(multi, easy);

    private static async ValueTask<bool> PollUntilDoneAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, LibTestClock clock, CancellationToken cancellationToken)
    {
        while (true)
        {
            var (goesOn, running) = await steps.MultiPerformAsync(multi, cancellationToken).ConfigureAwait(false);
            if (!goesOn || running == 0)
            {
                return goesOn;
            }

            var (code, _) = await multi.PollAsync(Memory<CurlWaitSocket>.Empty, (int)LibTestClock.TestHangTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);
            if (code != CurlMultiCode.Ok)
            {
                context.StandardError.Write(string.Create(CultureInfo.InvariantCulture, $"curl_multi_poll() failed with code {(int)code}\n"));
                steps.Result = LibTestErrorCodes.Multi;
                return false;
            }

            if (!steps.AbortOnTestTimeout(clock))
            {
                return false;
            }
        }
    }

    private static bool ExpectTransfersDone(LibTestContext context, LibTestSteps steps, CurlMulti multi, long expected)
    {
        CurlMultiCode code = multi.GetInfo(CurlMultiInfo.TransfersDone, out long value);
        if (code != CurlMultiCode.Ok)
        {
            context.StandardError.Write(string.Create(CultureInfo.InvariantCulture, $"curl_multi_get_offt() failed with code {(int)code}\n"));
            steps.Result = LibTestErrorCodes.Multi;
            return false;
        }

        if (value != expected)
        {
            context.StandardError.Write(string.Create(CultureInfo.InvariantCulture, $"Expected {expected} unread completion messages, got {value}\n"));
            steps.Result = LibTestErrorCodes.Failure;
            return false;
        }

        return true;
    }

    /// <summary>The message check of <c>lib2453.c</c> and <c>lib3231.c</c>: a <c>CURLMSG_DONE</c> for <paramref name="easy"/> with <c>CURLE_OK</c> and no message left; one combined condition, as upstream's.</summary>
    /// <param name="message">What <c>curl_multi_info_read</c> gave, or <see langword="null"/> for none.</param>
    /// <param name="easy">The handle the message must be about.</param>
    /// <param name="messagesLeft">The messages still queued after it.</param>
    /// <returns>Whether it is the one completion of <paramref name="easy"/>.</returns>
    public static bool IsTheOneCompletionOf(CurlMessage? message, CurlEasy easy, int messagesLeft) =>
        (message is { Type: CurlMultiMessageType.Done, Result: CurlCode.Ok }) & ReferenceEquals(message?.Easy, easy) & (messagesLeft == 0);

    private static bool ExpectOneCompletion(LibTestContext context, LibTestSteps steps, CurlMulti multi, CurlEasy easy)
    {
        CurlMessage? message = multi.InfoRead(out int messagesLeft);
        if (IsTheOneCompletionOf(message, easy, messagesLeft))
        {
            return true;
        }

        context.StandardError.Write("Unexpected completion message\n");
        steps.Result = LibTestErrorCodes.Failure;
        return false;
    }
}
