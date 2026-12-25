using Curl.Cli;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// The --next option groups of a run, in order, and the end of the run.
internal sealed partial class CurlCommandRunner
{
    /// <summary>What curl 8.21.0 prints when every transfer of the run was skipped, unless <c>-s</c> was given without <c>-S</c>.</summary>
    private const string NoTransferPerformedLine = "curl: no transfer performed";

    /// <summary>
    /// Runs the <c>-:</c> / <c>--next</c> option groups in order, for <see cref="RunAcceptedAsync" />,
    /// each command-line URL with its own group's options, then closes the run's
    /// <see cref="transferEventOutput" />. <c>%{xfer_id}</c>, <c>%{conn_id}</c> and <c>%{urlnum}</c> count
    /// on across the groups, and the exit code is the last transfer's, as curl 8.21.0 does: a failed
    /// first group followed by a good one exits 0, a good one followed by a failed one exits with the
    /// failure's code (measured 2026-09-28, BL-509 Notes).
    /// </summary>
    /// <param name="groups">The option groups to run.</param>
    /// <returns>
    /// The last transfer's exit code, under <c>-Z</c> the first failure's in completion order
    /// (<see cref="EndParallelRunAsync" />), or <see cref="CurlExitCode.Ok" /> when there was none; or
    /// <see langword="null" /> when a group's request methods conflict
    /// (<see cref="RequestMethodConflictLines" />), whose lines are written and whose group and those
    /// after it are not run, as curl 8.21.0 refuses it once the groups before it have run. A run without
    /// <c>-Z</c> whose every transfer was skipped for its <c>--etag-save</c> file ends with
    /// <see cref="CurlExitCode.ReadError" /> instead (<see cref="ReportNoTransferPerformedAsync" />).
    /// </returns>
    /// <remarks>
    /// No group runs after one that ends the run (<see cref="EndsTheRun" />, <c>--fail-early</c>
    /// included) or one with an output option left over, whose run curl 8.21.0 ends there
    /// (<c>-o nul -o nul2 A --next B</c> requested only A, BL-508 Notes).
    /// </remarks>
    private async Task<CurlExitCode?> TransferAllGroupsAsync(IReadOnlyList<CommandLineOptions> groups)
    {
        standardError = writeGate.Guard(standardError);
        await WriteTlsSessionLinesAsync(groups[0], LoadTlsSessionFileLines).ConfigureAwait(false);
        parallelRun = groups[0].Parallel ? NewParallelRun(groups[0]) : null;

        return await ThenCleanUpAsync(TransferGroupsAndEndRunAsync(groups), () => CloseRunAsync(groups[0])).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs the option groups in order, then ends a <c>-Z</c> run, or, without <c>-Z</c>, reports a run
    /// whose every transfer was skipped: curl 8.22.0 ends a <c>-Z</c> run of nothing but skipped transfers
    /// with exit 0 and no line of its own (measured 2026-11-29, BL-6156).
    /// </summary>
    /// <param name="groups">The option groups to run.</param>
    /// <returns>As <see cref="TransferAllGroupsAsync" />.</returns>
    private async Task<CurlExitCode?> TransferGroupsAndEndRunAsync(IReadOnlyList<CommandLineOptions> groups)
    {
        CurlExitCode? exitCode = await TransferGroupsInOrderAsync(groups).ConfigureAwait(false);

        return parallelRun is { } run
            ? await EndParallelRunAsync(run, exitCode).ConfigureAwait(false)
            : await ReportNoTransferPerformedAsync(exitCode).ConfigureAwait(false);
    }

    /// <summary>
    /// Closes what the run kept open across its groups, whatever its outcome: the connection cache,
    /// then the <c>--ssl-sessions</c> file, saved, then the <c>-v</c> and trace output; before them, the <c>-T</c>
    /// and <c>-F</c> files kept open from before the trace file opened that nothing took.
    /// </summary>
    /// <param name="firstGroup">The first option group, which holds the global <c>--ssl-sessions</c>.</param>
    /// <returns>A task that completes when all are closed.</returns>
    private async Task CloseRunAsync(CommandLineOptions firstGroup)
    {
        await CloseUploadNoTransferTookFromTraceSizingAsync().ConfigureAwait(false);
        await CloseFormFilesNoBuildTookFromTraceSizingAsync().ConfigureAwait(false);
        await (runConnectionCache?.DisposeAsync() ?? ValueTask.CompletedTask).ConfigureAwait(false);
        await WriteTlsSessionLinesAsync(firstGroup, (sessions, options) => TlsSessionFileLines.Save(sessions, options, runsOnWindows)).ConfigureAwait(false);
        await transferEventOutput.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Loads or saves the run's <c>--ssl-sessions</c> file (ADR-0319) when the runner keeps a
    /// session cache, and writes the lines that gives to standard error.
    /// </summary>
    /// <param name="options">The first option group, which holds the global <c>--ssl-sessions</c>.</param>
    /// <param name="step">The load or the save.</param>
    /// <returns>A task that completes when the lines are written.</returns>
    private async Task WriteTlsSessionLinesAsync(CommandLineOptions options, Func<TlsSessionCache, CommandLineOptions, IReadOnlyList<string>> step)
    {
        foreach (string line in tlsSessions is null ? [] : step(tlsSessions, options))
        {
            await WriteErrorLineAsync(line).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ends a run without <c>-Z</c> whose every transfer was skipped for its <c>--etag-save</c> file as curl 8.21.0 does:
    /// <see cref="NoTransferPerformedLine" />, unless <c>-s</c> was given without <c>-S</c> in the last
    /// skipped transfer's group, and exit 26 (measured 2026-09-29, BL-619 Notes).
    /// </summary>
    /// <param name="exitCode">The run's exit code so far.</param>
    /// <returns><see cref="CurlExitCode.ReadError" /> when no transfer ran and one was skipped; otherwise <paramref name="exitCode" />.</returns>
    private async Task<CurlExitCode?> ReportNoTransferPerformedAsync(CurlExitCode? exitCode)
    {
        if (anyTransferReported || lastSkippedTransferGroup is not { } skippedGroup)
        {
            return exitCode;
        }

        if (ShowsErrors(skippedGroup))
        {
            await WriteErrorLineAsync(NoTransferPerformedLine).ConfigureAwait(false);
        }

        return CurlExitCode.ReadError;
    }

    /// <summary>
    /// Runs the option groups in order, for <see cref="TransferAllGroupsAsync" />: under <c>-Z</c> this
    /// only starts their transfers, in command-line order, as slots free.
    /// </summary>
    /// <param name="groups">The option groups to run.</param>
    /// <returns>The exit code <see cref="TransferAllGroupsAsync" /> describes, for a run without <c>-Z</c>.</returns>
    private async Task<CurlExitCode?> TransferGroupsInOrderAsync(IReadOnlyList<CommandLineOptions> groups)
    {
        IReadOnlyList<CommandLineOptions> groupsThatRun = GroupsThatRun(groups);
        CurlExitCode exitCode = CurlExitCode.Ok;
        for (int group = 0; group < groupsThatRun.Count; group++)
        {
            if (!await AcceptsRequestMethodsAsync(groupsThatRun[group]).ConfigureAwait(false))
            {
                runStoppedByFailure = true;
                return null;
            }

            laterGroups = [.. groupsThatRun.Skip(group + 1)];
            (exitCode, bool runEnded) = await TransferAllAsync(groupsThatRun[group], exitCode).ConfigureAwait(false);
            if (runEnded)
            {
                runStoppedByFailure = parallelRun is null && exitCode != CurlExitCode.Ok;
                break;
            }
        }

        return exitCode;
    }

    /// <summary>
    /// Tells whether an option group's request methods agree, writing
    /// <see cref="RequestMethodConflictLines" />' lines, unless <c>-s</c>, when they do not.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <returns><see langword="true" /> when the group can run.</returns>
    private async Task<bool> AcceptsRequestMethodsAsync(CommandLineOptions options)
    {
        if (RequestMethodConflictLines(options) is not { } conflictLines)
        {
            return true;
        }

        if (!options.Silent)
        {
            await WriteErrorLinesAsync(conflictLines).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>
    /// The option groups that run: every one up to and including the first with an <c>-o</c>,
    /// <c>-O</c> or kept <c>--no-remote-name</c> left over with no URL to pair with. An output entry is
    /// only ever left without a URL by an output option, as a URL takes the first entry without one.
    /// </summary>
    /// <param name="groups">The option groups.</param>
    /// <returns>The groups that run, in order.</returns>
    private static IReadOnlyList<CommandLineOptions> GroupsThatRun(IReadOnlyList<CommandLineOptions> groups)
    {
        int firstWithOutputLeftOver = groups.ToList().FindIndex(group => group.UrlOutputs.Any(output => output.Url is null));
        return firstWithOutputLeftOver < 0 ? groups : [.. groups.Take(firstWithOutputLeftOver + 1)];
    }

    /// <summary>
    /// The warning lines curl 8.21.0 prints at transfer setup, not while reading the command line,
    /// before it refuses with <see cref="CurlExitCode.FailedInit" /> a <c>-d</c> / <c>--json</c> body to
    /// be posted (no <c>-G</c>) when <c>-I</c> selected <c>HEAD</c> or <c>--no-head</c> selected
    /// <c>GET</c>, whatever order the options came in. <c>-s</c> drops the lines, and <c>-S</c> does not
    /// bring them back.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <returns>
    /// <see cref="CommandLineWarning.PostRequestedWithHead" /> or
    /// <see cref="CommandLineWarning.PostRequestedWithGet" />, or <see langword="null" /> when the
    /// request methods do not conflict.
    /// </returns>
    private static IReadOnlyList<string>? RequestMethodConflictLines(CommandLineOptions options)
    {
        if (options.PostData is null || options.DataInQuery)
        {
            return null;
        }

        return options.HttpMethodSelected switch
        {
            SelectedHttpMethod.Head => CommandLineWarning.PostRequestedWithHead,
            SelectedHttpMethod.Get => CommandLineWarning.PostRequestedWithGet,
            _ => null,
        };
    }
}
