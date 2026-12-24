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
    /// How many transfers the run may still start before a refused later group ends it;
    /// <see cref="int.MaxValue" />, never reached, when no group is refused.
    /// </summary>
    private int transfersLeftBeforeRefusal = int.MaxValue;

    /// <summary>
    /// Runs a command line whose later group is refused, as curl 8.24.0 does: without <c>-Z</c> the groups before it
    /// run, and the refusal follows unless a failure stopped them; under <c>-Z</c> the last <c>--parallel-max</c> of
    /// their transfers are not performed (<see cref="SplitTransfersBeforeRefusal" />): the others run, the refusal is
    /// written, then each of those left fails (<see cref="ReportUnperformedTransfersAsync" />).
    /// </summary>
    /// <param name="parsed">The parse result.</param>
    /// <param name="refusal">The later group's refusal.</param>
    /// <returns>The process exit code.</returns>
    private async Task<int> RunBeforeRefusedGroupAsync(CommandLineParseResult parsed, CommandLineRefusal refusal)
    {
        if (SplitTransfersBeforeRefusal(parsed.Options!, parsed.Groups) is { } split)
        {
            await PerformTransfersBeforeRefusalAsync(parsed, parsed.Groups, split.PerformedCount).ConfigureAwait(false);
            await WriteRefusalLinesAsync(refusal).ConfigureAwait(false);
            await ReportUnperformedTransfersAsync(split).ConfigureAwait(false);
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
    /// Refuses a <c>-Z</c> command line whose later group's request methods conflict, as curl 8.24.0 does: of the
    /// transfers of the groups before it, the last <c>--parallel-max</c> are not performed; the others run, the
    /// conflict's warning lines are written unless <c>-s</c>, then each of those left fails. A group refused after
    /// the conflicting one is never reached.
    /// </summary>
    /// <param name="parsed">The accepted parse result.</param>
    /// <returns>
    /// <see cref="CurlExitCode.FailedInit" />, or <see langword="null" /> when no later group conflicts or the
    /// groups before it run whole (<see cref="SplitTransfersBeforeRefusal" />).
    /// </returns>
    private async Task<int?> RefuseLaterMethodConflictAsync(CommandLineParseResult parsed)
    {
        int conflicting = parsed.Groups.ToList().FindIndex(group => RequestMethodConflictLines(group) is not null);
        CommandLineOptions[] before = [.. parsed.Groups.Take(conflicting)];
        if (conflicting <= 0 || SplitTransfersBeforeRefusal(parsed.Options!, before) is not { } split)
        {
            return null;
        }

        await PerformTransfersBeforeRefusalAsync(parsed, before, split.PerformedCount).ConfigureAwait(false);
        await AcceptsRequestMethodsAsync(parsed.Groups[conflicting]).ConfigureAwait(false);
        await ReportUnperformedTransfersAsync(split).ConfigureAwait(false);
        return (int)CurlExitCode.FailedInit;
    }

    /// <summary>
    /// Splits the transfers of the groups before a refused one as curl 8.24.0 leaves them under <c>-Z</c>: it has at
    /// most <c>--parallel-max</c> running when it reaches the refused group, so that many of the last are not
    /// performed and any before them are. <see langword="null" /> when the groups run whole: without <c>-Z</c>, or with
    /// a <c>-T</c> file or an output option left over.
    /// </summary>
    private static TransfersAroundRefusal? SplitTransfersBeforeRefusal(
        CommandLineOptions options,
        IReadOnlyList<CommandLineOptions> groups)
    {
        return !options.Parallel || groups.Any(RunsBeforeRefusal) ? null : SplitOffLastTransfers(groups, options.ParallelMax);
    }

    /// <summary>Sets aside the last <paramref name="parallelMax" /> transfers of <paramref name="groups" />, counting those before them.</summary>
    private static TransfersAroundRefusal SplitOffLastTransfers(IReadOnlyList<CommandLineOptions> groups, int parallelMax)
    {
        Queue<SetUpTransfer> last = new();
        int count = 0;
        bool anyWritesToStandardOutput = false;
        foreach (SetUpTransfer transfer in TransfersOf(groups))
        {
            count++;
            anyWritesToStandardOutput = anyWritesToStandardOutput
                || UrlFromSwitchesStandardOutputToBinary(transfer.Group, transfer.UrlIndex);
            last.Enqueue(transfer);
            if (last.Count > parallelMax)
            {
                last.Dequeue();
            }
        }

        return new(count - last.Count, [.. last], anyWritesToStandardOutput);
    }

    private static bool RunsBeforeRefusal(CommandLineOptions group) =>
        group.UploadFiles.Count > 0 || group.UrlOutputs.Any(output => output.Url is null);

    private static IEnumerable<SetUpTransfer> TransfersOf(IReadOnlyList<CommandLineOptions> groups)
    {
        int urlNumber = 0;
        foreach (CommandLineOptions group in groups)
        {
            for (int index = 0; index < group.Urls.Count; index++, urlNumber++)
            {
                UrlGlob glob = TryParseGlob(group, index, out UrlGlob? parsedGlob, out _) ? parsedGlob : UrlGlob.Unglobbed(group.Urls[index]);
                foreach (UrlGlobMatch match in glob.Expand())
                {
                    yield return new(group, index, urlNumber, match);
                }
            }
        }
    }

    /// <summary>
    /// Runs the first <paramref name="count" /> transfers of the groups before a refused one; none when it is zero.
    /// </summary>
    private async Task PerformTransfersBeforeRefusalAsync(
        CommandLineParseResult parsed,
        IReadOnlyList<CommandLineOptions> groups,
        int count)
    {
        if (count == 0)
        {
            return;
        }

        transfersLeftBeforeRefusal = count;
        await RunAcceptedAsync(parsed.Options!, groups, parsed.WarningLinesAfterTransfers).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes, for each transfer left unperformed, its <c>curl: (N)</c> line unless <c>-s</c> was given without
    /// <c>-S</c>, then its group's <c>-w</c> output. When no transfer was performed each fails with
    /// <c>curl: (2) Failed initialization</c>, never having had a connection; otherwise curl 8.24.0 has started
    /// them, so each fails with exit 42, <see cref="ParallelRun.AbortedMessage" />, on a connection of its own
    /// (BL-7328, ADR-1930). On Windows the <c>-w</c> line feeds stay line feeds when any of the transfers would have
    /// sent its body or its <c>-D -</c> headers to standard output, which curl 8.24.0 has switched to binary mode by
    /// then (measured, BL-7321, ADR-1911).
    /// </summary>
    private async Task ReportUnperformedTransfersAsync(TransfersAroundRefusal split)
    {
        bool standardOutputIsBinary = !runsOnWindows || split.AnyWritesToStandardOutput;
        bool isStarted = split.PerformedCount > 0;
        TransferResult result = isStarted
            ? ParallelRun.AbortedResult with { Report = new TransferReport { ConnectionCount = 1 } }
            : TransferResult.Failure(CurlExitCode.FailedInit, CurlEasyErrorText.Of(CurlExitCode.FailedInit));
        foreach ((CommandLineOptions group, int urlIndex, int urlNumber, UrlGlobMatch match) in split.Unperformed)
        {
            _ = UrlTransfer.TryCreate(
                group, urlIndex, urlNumber, transferPerformer.TakeTransferId(), match, null, runsOnWindows, out UrlTransfer? transfer, out _);
            RunningTransferState state = NewRunningTransferState(CancellationToken.None, deferringStandardOutput, GatedDeferringStandardOutput);
            state.LeftUnperformedForARefusedGroup = !isStarted;
            runningTransfer.Value = state;
            if (ShowsErrors(group))
            {
                await WriteFailureLinesAsync(result).ConfigureAwait(false);
            }

            await WriteOutAsync(group, transfer!, match.Url, match.Url, result, standardOutputIsBinary).ConfigureAwait(false);
        }
    }

    /// <summary>One transfer a group before a refused one sets up.</summary>
    private sealed record SetUpTransfer(CommandLineOptions Group, int UrlIndex, int UrlNumber, UrlGlobMatch Match);

    /// <summary>The transfers before a refused group: how many are performed, and those that are not.</summary>
    private sealed record TransfersAroundRefusal(
        int PerformedCount,
        IReadOnlyList<SetUpTransfer> Unperformed,
        bool AnyWritesToStandardOutput);
}
