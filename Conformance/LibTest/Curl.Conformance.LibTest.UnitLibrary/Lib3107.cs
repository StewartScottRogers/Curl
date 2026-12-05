using System.Globalization;
using Curl.Api.Codes;
using Curl.Api.EngineContracts.Multi;
using Libcurl.Easy;
using Libcurl.Global;
using Libcurl.Misc.ErrorText;
using Libcurl.Multi;
using Libcurl.Options;

namespace Curl.Conformance.LibTest;

/// <summary>
/// <c>lib3107.c</c>: <c>CURLMNOTIFY_INFO_READ</c> hands <c>CURLMOPT_NOTIFYFUNCTION</c> the multi handle's own internal easy handle, which
/// the callback must find refused everywhere: <c>curl_multi_remove_handle</c> answers <see cref="CurlMultiCode.BadEasyHandle"/>,
/// <c>curl_easy_setopt</c> answers <see cref="CurlCode.BadFunctionArgument"/>, and <c>curl_easy_cleanup</c> does nothing (the transfer goes on
/// to its end all the same). One transfer runs through <c>curl_multi_perform</c> and <c>curl_multi_poll</c>; no notification, or a
/// different answer, ends with <see cref="LibTestErrorCodes.MajorBad"/>, a failing multi call with <see cref="LibTestErrorCodes.Multi"/>.
/// Cleanup: the handle is removed, then the multi handle and the easy handle are cleaned up.
/// </summary>
public sealed class Lib3107 : ILibTest
{
    /// <inheritdoc/>
    public string ProgramName => "lib3107";

    /// <inheritdoc/>
    public Task<LibTestResult> RunAsync(LibTestContext context, CancellationToken cancellationToken) =>
        LibTestRun.WithMacroLibraryAsync(context, (steps, library) => TestAsync(context, steps, library, cancellationToken));

    /// <summary>The program's body after <c>global_init</c>.</summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="library">The initialized library.</param>
    /// <param name="cancellationToken">Stops the transfer.</param>
    /// <returns>A task that completes when the program reaches <c>curl_global_cleanup</c>.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async ValueTask TestAsync(LibTestContext context, LibTestSteps steps, CurlLibrary library, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        var notified = new NotifiedHandle();
        if (!steps.MultiInit(library, out CurlMulti? multi))
        {
            return;
        }

        await using (multi.ConfigureAwait(false))
        {
            // A notify function is always accepted, so the multi_setopt macro's jump to test_cleanup is left out.
            _ = multi.SetOption(CurlMultiOption.NotifyFunction, (CurlMultiNotifyCallback)notified.OnNotification);
            if (!EnableInfoRead(context, steps, multi) || !steps.EasyInit(library, out CurlEasy? easy))
            {
                return;
            }

            await using (easy.ConfigureAwait(false))
            {
                // Libcurl takes any URL string without fail, so the easy_setopt macro's jump to test_cleanup is left out.
                LibTestRun.SetOptionsUnchecked(easy, [(CurlOption.Url, context.Url)]);
                if (steps.MultiAddHandle(multi, easy)
                    && await RunToTheEndAsync(context, steps, multi, cancellationToken).ConfigureAwait(false))
                {
                    CheckAnswers(context, steps, notified.Notified, notified.MultiAnswer, notified.EasyAnswer);
                }

                _ = multi.RemoveHandle(easy);
                await multi.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private static bool EnableInfoRead(LibTestContext context, LibTestSteps steps, CurlMulti multi)
    {
        if (multi.NotifyEnable(CurlMultiNotification.InfoRead) == CurlMultiCode.Ok)
        {
            return true;
        }

        context.StandardError.Write("curl_multi_notify_enable() failed\n");
        steps.Result = LibTestErrorCodes.MajorBad;
        return false;
    }

    /// <summary>Performs and polls until nothing runs, then reads every message; a failing multi call writes its line and ends with <see cref="LibTestErrorCodes.Multi"/>.</summary>
    private static async ValueTask<bool> RunToTheEndAsync(LibTestContext context, LibTestSteps steps, CurlMulti multi, CancellationToken cancellationToken)
    {
        int running = 1;
        while (running > 0)
        {
            (CurlMultiCode code, running) = await multi.PerformAsync(cancellationToken).ConfigureAwait(false);
            if (code == CurlMultiCode.Ok && running > 0)
            {
                (code, _) = await multi.PollAsync(Memory<CurlWaitSocket>.Empty, 1000, cancellationToken).ConfigureAwait(false);
            }

            if (code != CurlMultiCode.Ok)
            {
                context.StandardError.Write(string.Create(CultureInfo.InvariantCulture, $"curl_multi failed, with code {(int)code} ({CurlErrorText.Multi(code)})\n"));
                steps.Result = LibTestErrorCodes.Multi;
                return false;
            }
        }

        while (multi.InfoRead(out _) is not null)
        {
        }

        return true;
    }

    /// <summary>
    /// The program's check of what its notify callback saw: no notification, a removal that did not answer
    /// <see cref="CurlMultiCode.BadEasyHandle"/> or a <c>curl_easy_setopt</c> that did not answer <see cref="CurlCode.BadFunctionArgument"/>
    /// writes its line on stderr and sets <see cref="LibTestErrorCodes.MajorBad"/>.
    /// </summary>
    /// <param name="context">The program's context.</param>
    /// <param name="steps">The program's steps, carrying its <c>result</c>.</param>
    /// <param name="notified">How many <c>CURLMNOTIFY_INFO_READ</c> notifications the callback saw.</param>
    /// <param name="multiAnswer">What <c>curl_multi_remove_handle</c> answered in the callback.</param>
    /// <param name="easyAnswer">What <c>curl_easy_setopt</c> answered in the callback.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> or <paramref name="steps"/> is <see langword="null"/>.</exception>
    public static void CheckAnswers(LibTestContext context, LibTestSteps steps, int notified, CurlMultiCode multiAnswer, CurlCode easyAnswer)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(steps);
        string? failure = notified == 0
            ? "no CURLMNOTIFY_INFO_READ notification\n"
            : multiAnswer != CurlMultiCode.BadEasyHandle
                ? string.Create(CultureInfo.InvariantCulture, $"curl_multi_remove_handle() returned {(int)multiAnswer}\n")
                : easyAnswer != CurlCode.BadFunctionArgument
                    ? string.Create(CultureInfo.InvariantCulture, $"curl_easy_setopt() returned {(int)easyAnswer}\n")
                    : null;
        if (failure is null)
        {
            return;
        }

        context.StandardError.Write(failure);
        steps.Result = LibTestErrorCodes.MajorBad;
    }

    /// <summary>The program's <c>t3107_notified</c>, <c>t3107_mres</c> and <c>t3107_eres</c>, and its <c>t3107_notify_cb</c>.</summary>
    private sealed class NotifiedHandle
    {
        public int Notified { get; private set; }

        public CurlMultiCode MultiAnswer { get; private set; }

        public CurlCode EasyAnswer { get; private set; }

        public void OnNotification(CurlMulti multi, CurlMultiNotification notification, CurlEasy easy)
        {
            if (notification != CurlMultiNotification.InfoRead)
            {
                return;
            }

            Notified++;
            MultiAnswer = multi.RemoveHandle(easy);
            EasyAnswer = easy.SetOption(CurlOption.Verbose, 1L);
            easy.Dispose();
        }
    }
}
