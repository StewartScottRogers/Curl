using Curl.Cli;
using Curl.Engine;

namespace Curl.Console;

// The cookie jar and other files written when transfers are cleaned up.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Writes the <c>-c</c> jar and the <c>--alt-svc</c> and <c>--hsts</c> files after a transfer's report, as far as
    /// curl 8.21.0 writes them (measured 2026-11-28, BL-6109). A transfer that
    /// <see cref="RunningTransferState.EndedBeforeLibcurlWasSetUp" /> writes none of them. One that
    /// <see cref="RunningTransferState.EndedBeforeBeingPerformed" />, or that <c>--skip-existing</c> skipped, writes no
    /// jar, so the cookies already in it stay.
    /// </summary>
    /// <param name="dispatch">What the transfer went through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="transferUrl">The URL transferred.</param>
    /// <param name="standardOutputIsBinary">Whether <c>-c -</c> prints its line feeds as they are.</param>
    /// <returns>A task that completes when the files are written.</returns>
    private Task WriteCleanupFilesAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        RunningTransferState state,
        string transferUrl,
        bool standardOutputIsBinary)
    {
        if (state.EndedBeforeLibcurlWasSetUp)
        {
            return Task.CompletedTask;
        }

        CookieEngine? cookies = state.EndedBeforeBeingPerformed || state.SkippedExistingOutputFile ? null : dispatch.Cookies;
        return transferPerformer.WriteCookieJarAltSvcAndHstsFilesAsync(
            cookies, EasyOptionsFromCommandLine.TransferSettingsOf(options), EasyOptionsFromCommandLine.HttpOf(options), transferUrl, () => CookieJarStandardOutput(standardOutputIsBinary), state, Hsts, fileSystem, runsOnWindows);
    }

    /// <summary>
    /// Where <c>-c -</c> prints the jar: standard output in the mode it is in, or nowhere once it
    /// has failed (BL-237 Notes).
    /// </summary>
    /// <param name="standardOutputIsBinary">Whether standard output keeps its line feeds.</param>
    /// <returns>The stream the jar is printed to.</returns>
    private Stream CookieJarStandardOutput(bool standardOutputIsBinary)
    {
        Stream liveStandardOutput = Running.StandardOutput.HasWriteFailed ? Stream.Null : Running.StandardOutput;
        return standardOutputIsBinary ? liveStandardOutput : new LineFeedToCrLfStream(liveStandardOutput);
    }
}
