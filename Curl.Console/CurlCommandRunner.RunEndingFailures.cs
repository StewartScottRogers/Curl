using Curl.Cli;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// Which setup failures end the whole run, and the result of an upload file that cannot be opened.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Tells whether a transfer's result stops the URLs after it: a resumed transfer whose
    /// <c>-o</c> file cannot be opened, a transfer whose <c>-D</c> or <c>-T</c> file cannot be
    /// opened or whose <c>--create-dirs</c> directory cannot be created, an IPFS URL that cannot
    /// be rewritten or asked for its remote name, and, under <c>--fail-early</c>, any failed
    /// transfer, as curl 8.21.0 does.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when no further URL is transferred.</returns>
    private bool EndsTheRun(CommandLineOptions options, TransferResult result) =>
        IsRunEndingSetupFailure(result)
        || IsFatalFailure(result)
        || (options.FailEarly && !result.IsSuccess);

    /// <summary>
    /// Tells whether a result is one of the setup failures that end the run whatever the options.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> for a run-ending setup failure.</returns>
    private bool IsRunEndingSetupFailure(TransferResult result) =>
        RunEndingFailures.Contains(result)
        || setoptFailures.ContainsKey(result)
        || ReferenceEquals(result, transferPerformer.KnownHostsFileMissingFailure)
        || ReferenceEquals(result, cannotOpenUploadFileAfterFailure);

    /// <summary>
    /// Tells whether a result carries one of the codes curl's <c>is_fatal_error()</c> names (curl 8.21.0,
    /// <c>tool_operate.c</c>): 2 (failed init), 27 (out of memory), 43 (bad function argument) or 48
    /// (unknown option), after which the whole run stops.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> for a fatal failure.</returns>
    private static bool IsFatalFailure(TransferResult result) =>
        result.ExitCode is CurlExitCode.FailedInit or CurlExitCode.OutOfMemory or CurlExitCode.BadFunctionArgument or CurlExitCode.UnknownOption;

    /// <summary>
    /// The result of a transfer whose <c>-T</c> file cannot be opened. curl 8.21.0 does not set
    /// one of its own: it reports the run's previous transfer's code, with the text
    /// <see cref="CurlEasyErrorText" /> gives it, when that transfer failed, and exit 26 when it
    /// succeeded or there was none. <c>-T '{local.txt,nosuch}' http://127.0.0.1:1/g/</c> printed
    /// <c>curl: (7) Could not connect to server</c> for <c>nosuch</c> and exited 7 (measured
    /// 2026-09-27, BL-440 Notes). Either way the run ends. Under <c>-Z</c> curl 8.22.0 sets the
    /// transfer up apart from the others and reports exit 26 whatever failed before it (BL-3699 Notes).
    /// </summary>
    /// <returns>
    /// <see cref="CannotOpenUploadFileFailure" />, or the previous transfer's failure code with
    /// curl's text for it, kept in <see cref="cannotOpenUploadFileAfterFailure" />.
    /// </returns>
    private TransferResult CannotOpenUploadFileResult()
    {
        if (parallelRun is not null || previousTransferResult is not { IsSuccess: false } previous)
        {
            return CannotOpenUploadFileFailure;
        }

        cannotOpenUploadFileAfterFailure = TransferResult.Failure(previous.ExitCode, CurlEasyErrorText.Of(previous.ExitCode));
        return cannotOpenUploadFileAfterFailure;
    }

    /// <summary>
    /// <see cref="CurlEasyErrorText.Of" /> as one delegate made once, so no call site re-checks a
    /// compiler-cached method-group delegate (BL-2291).
    /// </summary>
    private static readonly Func<CurlExitCode, string> EasyErrorText = new(CurlEasyErrorText.Of);
}
