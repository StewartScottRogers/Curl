using Curl.Cli;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Transferring to standard output.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Performs one transfer whose output is standard output, and flushes it.
    /// </summary>
    /// <param name="follower">Performs the transfer with the handler for its scheme, following redirects under <c>-L</c>.</param>
    /// <param name="options">The accepted command line, whose redirect options the follower applies.</param>
    /// <param name="attempt">What each attempt, whose output is standard output, is built from.</param>
    /// <param name="terminalGuard">
    /// The guard the body is written through when standard output is a terminal and <c>--output -</c> was not
    /// given (<see cref="TerminalBinaryOutputGuardOf" />), or <see langword="null" />.
    /// </param>
    /// <returns>
    /// <see cref="TerminalBinaryOutputRefusal" />, after <see cref="TerminalBinaryOutputRefusingStream.RefusalWarning" />
    /// unless <c>-s</c>, when <paramref name="terminalGuard" /> refused binary bytes;
    /// the handler's result with <see cref="StandardOutputWriteFailure" />'s exit code and message when the handler
    /// succeeded but standard output failed, which is curl's failed flush at the end of the transfer; otherwise the
    /// handler's result, including its own write failure when curl's stdio buffer would have
    /// filled (see <see cref="StandardOutputFailureDeferringStream" />).
    /// </returns>
    private async Task<TransferResult> TransferToStandardOutputAsync(
        RedirectFollower follower,
        CommandLineOptions options,
        TransferAttemptPieces attempt,
        TerminalBinaryOutputRefusingStream? terminalGuard)
    {
        RunningTransferState state = Running;
        state.StandardOutput.ClearWriteFailure();
        state.StandardOutput.IsUnbuffered = options.NoBuffer;
        // No output file: every attempt's body stays on standard output, so no retried bytes are kept or cut back.
        TransferResult result = await FollowRetryingAsync(follower, options, attempt, options.ResumeFrom, null)
            .ConfigureAwait(false);
        await state.GatedStandardOutput.FlushAsync().ConfigureAwait(false);
        if (terminalGuard is { HasRefused: true })
        {
            await WriteWarningUnlessSilentAsync(options, TerminalBinaryOutputRefusingStream.RefusalWarning).ConfigureAwait(false);
            return TerminalBinaryOutputRefusal;
        }

        return result.IsSuccess && state.StandardOutput.HasWriteFailed
            ? WithStandardOutputFailure(result, state.StandardOutput)
            : result;
    }

    // Under -N curl flushes each write in its write callback, so the write that could not be flushed is the failure;
    // otherwise the bytes sit in stdio's buffer until the flush after the transfer (STD-642).
    private static TransferResult WithStandardOutputFailure(TransferResult result, StandardOutputFailureDeferringStream output) =>
        output.IsUnbuffered
            ? result with { ExitCode = CurlExitCode.WriteError, ErrorMessage = $"client returned ERROR on write of {output.FirstFailedWriteLength} bytes" }
            : result with
            {
                ExitCode = StandardOutputWriteFailure.ExitCode,
                ErrorMessage = StandardOutputWriteFailure.ErrorMessage,
                WriteOutErrorMessage = WriteErrorDescription,
            };

    /// <summary>
    /// The result of a transfer whose binary body <see cref="TerminalBinaryOutputRefusingStream" /> refused:
    /// exit 23 with no error text, as curl 8.22.0's <c>tool_write_cb</c> marks the write error synthetic once it
    /// has warned, so no <c>curl: (23)</c> line follows.
    /// </summary>
    private static readonly TransferResult TerminalBinaryOutputRefusal = new(CurlExitCode.WriteError, 0);

    /// <summary>
    /// The guard a body written to standard output goes through, as curl 8.22.0's <c>tool_write_cb</c> checks it:
    /// only when standard output is a terminal and the option group did not give <c>--output -</c>.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <returns>A guard over the running transfer's standard output, or <see langword="null" /> for none.</returns>
    private TerminalBinaryOutputRefusingStream? TerminalBinaryOutputGuardOf(CommandLineOptions options) =>
        standardOutputIsTerminal && !options.UrlOutputs.Any(output => output.FileName == UrlTransfer.StandardOutputFileName)
            ? new TerminalBinaryOutputRefusingStream(Running.GatedStandardOutput)
            : null;

    /// <summary>The stream a body to standard output is written through: <paramref name="terminalGuard" />, or the running transfer's standard output when there is none.</summary>
    /// <param name="terminalGuard">The guard <see cref="TerminalBinaryOutputGuardOf" /> gave, or <see langword="null" />.</param>
    /// <returns>The stream.</returns>
    private Stream GuardedStandardOutput(TerminalBinaryOutputRefusingStream? terminalGuard) =>
        terminalGuard ?? Running.GatedStandardOutput;
}
