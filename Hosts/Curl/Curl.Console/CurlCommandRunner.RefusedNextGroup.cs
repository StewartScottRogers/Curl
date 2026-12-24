using Curl.Cli;
using Curl.Core.Globbing;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;

namespace Curl.Console;

// A -:/--next group refused once the groups before it are set up (BL-7204, ADR-1901; BL-7321, ADR-1911).
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Whether a failure stopped a run without <c>-Z</c> before its last group, so that curl 8.24.0 never reaches a
    /// later, refused group.
    /// </summary>
    private bool runStoppedByFailure;

    /// <summary>
    /// Runs a command line whose later group is refused, as curl 8.24.0 does: without <c>-Z</c> the groups before it
    /// run, and the refusal follows unless a failure stopped them; under <c>-Z</c> none of their transfers is
    /// performed (<see cref="TransfersLeftUnperformedBy" />), the refusal is written, then each of those transfers
    /// fails with <see cref="CurlExitCode.FailedInit" />.
    /// </summary>
    /// <param name="parsed">The parse result.</param>
    /// <param name="refusal">The later group's refusal.</param>
    /// <returns>The process exit code.</returns>
    private async Task<int> RunBeforeRefusedGroupAsync(CommandLineParseResult parsed, CommandLineRefusal refusal)
    {
        if (TransfersLeftUnperformedBy(parsed.Options!, parsed.Groups) is { } unperformed)
        {
            await WriteRefusalLinesAsync(refusal).ConfigureAwait(false);
            await ReportUnperformedTransfersAsync(unperformed).ConfigureAwait(false);
            return (int)refusal.ExitCode;
        }

        int exitCode = await RunAcceptedAsync(parsed.Options!, parsed.Groups, parsed.WarningLinesAfterTransfers).ConfigureAwait(false);
        if (runStoppedByFailure)
        {
            return exitCode;
        }

        await WriteRefusalLinesAsync(refusal).ConfigureAwait(false);
        return (int)refusal.ExitCode;
    }

    /// <summary>
    /// Refuses a <c>-Z</c> command line whose later group's request methods conflict, as curl 8.24.0 does: the
    /// transfers of the groups before it are not performed, the conflict's warning lines are written unless
    /// <c>-s</c>, then each of those transfers fails with <see cref="CurlExitCode.FailedInit" />. A group refused
    /// after the conflicting one is never reached.
    /// </summary>
    /// <param name="parsed">The accepted parse result.</param>
    /// <returns>
    /// <see cref="CurlExitCode.FailedInit" />, or <see langword="null" /> when no later group conflicts or the
    /// groups before it run (<see cref="TransfersLeftUnperformedBy" />).
    /// </returns>
    private async Task<int?> RefuseLaterMethodConflictAsync(CommandLineParseResult parsed)
    {
        int conflicting = parsed.Groups.ToList().FindIndex(group => RequestMethodConflictLines(group) is not null);
        if (conflicting <= 0
            || TransfersLeftUnperformedBy(parsed.Options!, [.. parsed.Groups.Take(conflicting)]) is not { } unperformed)
        {
            return null;
        }

        await AcceptsRequestMethodsAsync(parsed.Groups[conflicting]).ConfigureAwait(false);
        await ReportUnperformedTransfersAsync(unperformed).ConfigureAwait(false);
        return (int)CurlExitCode.FailedInit;
    }

    /// <summary>
    /// The transfers a <c>-Z</c> run sets up and never performs because a later group is refused, or
    /// <see langword="null" /> when the groups run: without <c>-Z</c>, with a <c>-T</c> file or an output option left
    /// over, or with more transfers than <c>--parallel-max</c>, where curl 8.24.0 starts some of them first.
    /// </summary>
    private static IReadOnlyList<(CommandLineOptions Group, int UrlIndex, int UrlNumber, UrlGlobMatch Match)>? TransfersLeftUnperformedBy(
        CommandLineOptions options,
        IReadOnlyList<CommandLineOptions> groups)
    {
        if (!options.Parallel || groups.Any(RunsBeforeRefusal))
        {
            return null;
        }

        var transfers = TransfersOf(groups).Take(options.ParallelMax + 1).ToList();
        return transfers.Count > options.ParallelMax ? null : transfers;
    }

    private static bool RunsBeforeRefusal(CommandLineOptions group) =>
        group.UploadFiles.Count > 0 || group.UrlOutputs.Any(output => output.Url is null);

    private static IEnumerable<(CommandLineOptions Group, int UrlIndex, int UrlNumber, UrlGlobMatch Match)> TransfersOf(
        IReadOnlyList<CommandLineOptions> groups)
    {
        int urlNumber = 0;
        foreach (CommandLineOptions group in groups)
        {
            for (int index = 0; index < group.Urls.Count; index++, urlNumber++)
            {
                UrlGlob glob = TryParseGlob(group, index, out UrlGlob? parsedGlob, out _) ? parsedGlob : UrlGlob.Unglobbed(group.Urls[index]);
                foreach (UrlGlobMatch match in glob.Expand())
                {
                    yield return (group, index, urlNumber, match);
                }
            }
        }
    }

    /// <summary>
    /// Writes, for each transfer, <c>curl: (2) Failed initialization</c> unless <c>-s</c> was given without
    /// <c>-S</c>, then its group's <c>-w</c> output. On Windows the <c>-w</c> line feeds stay line feeds when any of
    /// the transfers would have sent its body or its <c>-D -</c> headers to standard output, which curl 8.24.0 has
    /// switched to binary mode by then (measured, BL-7321, ADR-1911).
    /// </summary>
    private async Task ReportUnperformedTransfersAsync(
        IReadOnlyList<(CommandLineOptions Group, int UrlIndex, int UrlNumber, UrlGlobMatch Match)> transfers)
    {
        bool standardOutputIsBinary = !runsOnWindows
            || transfers.Any(transfer => UrlFromSwitchesStandardOutputToBinary(transfer.Group, transfer.UrlIndex));
        foreach ((CommandLineOptions group, int urlIndex, int urlNumber, UrlGlobMatch match) in transfers)
        {
            _ = UrlTransfer.TryCreate(
                group, urlIndex, urlNumber, transferPerformer.TakeTransferId(), match, null, runsOnWindows, out UrlTransfer? transfer, out _);
            RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
            state.LeftUnperformedForARefusedGroup = true;
            runningTransfer.Value = state;
            TransferResult result = TransferResult.Failure(CurlExitCode.FailedInit, CurlEasyErrorText.Of(CurlExitCode.FailedInit));
            if (ShowsErrors(group))
            {
                await WriteFailureLinesAsync(result).ConfigureAwait(false);
            }

            await WriteOutAsync(group, transfer!, match.Url, match.Url, result, standardOutputIsBinary).ConfigureAwait(false);
        }
    }
}
