using Curl.Cli;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// Transfers refused at setup, before anything is performed.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The end a <c>-Z</c> run records for a <c>-T</c> upload refused because another request method is
    /// selected (<see cref="RefusedUploadRequestMethodAsync" />): exit 2, its warning already written.
    /// </summary>
    private static readonly TransferResult UploadRequestMethodConflictFailure =
        TransferResult.Failure(CurlExitCode.FailedInit, CurlEasyErrorText.Of(CurlExitCode.FailedInit));

    /// <summary>
    /// Refuses the URL at <paramref name="index" /> at its transfer's setup, as curl does: its
    /// <c>-T</c> upload with another request method selected (<see cref="RefusedUploadRequestMethodAsync" />),
    /// then the <c>--httpsig-*</c> checks (<see cref="RefusedHttpSignatureSetupAsync" />).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="index">The URL's index in the group.</param>
    /// <returns>The exit code the run ends with, or <see langword="null" /> when the URL was not refused.</returns>
    private async Task<CurlExitCode?> RefusedAtSetupAsync(CommandLineOptions options, int index)
    {
        if (await RefusedUploadRequestMethodAsync(options, index).ConfigureAwait(false))
        {
            return CurlExitCode.FailedInit;
        }

        return await RefusedHttpSignatureSetupAsync(options).ConfigureAwait(false);
    }

    /// <summary>
    /// Refuses the URL when the <c>--httpsig-*</c> options fail curl 8.22.0's setup checks
    /// (<see cref="HttpSignatureSetup.Of" />): the check's line, written as curl's <c>errorf</c>
    /// writes it, then, unless the exit code is 43, <c>curl: (N)</c> with libcurl's text for the code - neither under <c>-s</c> without <c>-S</c> -
    /// nothing sent, and the run ends with the check's exit code (BL-2182, BL-7205).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <returns>The exit code, or <see langword="null" /> when the checks pass.</returns>
    private async Task<CurlExitCode?> RefusedHttpSignatureSetupAsync(CommandLineOptions options)
    {
        HttpSignatureSetup setup = HttpSignatureSetup.Of(EasyOptionsFromCommandLine.AuthenticationOf(options));
        if (setup.ErrorLine is not { } line)
        {
            return null;
        }

        if (ShowsErrors(options))
        {
            // A check libcurl itself fails (exit 43) keeps its own line alone; the tool's checks (exit 2 and 26) add one.
            string[] lines = setup.ExitCode == CurlExitCode.BadFunctionArgument ? [line] : [line, $"curl: ({(int)setup.ExitCode}) {CurlEasyErrorText.Of(setup.ExitCode)}"];
            await WriteErrorLinesAsync(lines).ConfigureAwait(false);
        }

        await RecordParallelRunEndAsync(TransferResult.Failure(setup.ExitCode, CurlEasyErrorText.Of(setup.ExitCode))).ConfigureAwait(false);
        return setup.ExitCode;
    }

    /// <summary>
    /// Refuses the URL at <paramref name="index" /> when its <c>-T</c> upload finds another request method
    /// selected, as curl 8.21.0 does at that transfer's setup: <see cref="CommandLineWarning.PutRequestedWith" />'s
    /// line unless <c>-s</c>, nothing sent, and the run ends with exit 2 after the transfers before it
    /// (measured 2026-10-07, BL-1683 Notes).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="index">The URL's index in the group.</param>
    /// <returns>
    /// <see langword="true" /> when the URL was refused, its lines written and the run's end recorded;
    /// <see langword="false" /> when it has no upload or no other method is selected.
    /// </returns>
    private async Task<bool> RefusedUploadRequestMethodAsync(CommandLineOptions options, int index)
    {
        if (UploadFileOf(options, index) is null
            || CommandLineWarning.PutRequestedWith(options.HttpMethodBeforeUpload) is not { } conflictLines)
        {
            return false;
        }

        if (!options.Silent)
        {
            await WriteErrorLinesAsync(conflictLines).ConfigureAwait(false);
        }

        await RecordParallelRunEndAsync(UploadRequestMethodConflictFailure).ConfigureAwait(false);
        return true;
    }
}
