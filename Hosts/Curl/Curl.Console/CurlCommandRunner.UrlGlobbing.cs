using System.Diagnostics.CodeAnalysis;
using Curl.Cli;
using Curl.Core.Globbing;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// Each URL of a group: reading -T globs, URL globs and every match.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The <c>%{urlnum}</c> of the running option group's first command-line URL: the command-line
    /// URLs of the groups before it, counted.
    /// </summary>
    private int firstUrlNumberOfGroup;

    /// <summary>
    /// The <c>%{urlnum}</c> of the first URL the running option group transfers: <see cref="firstUrlNumberOfGroup" />,
    /// or the number of the URL it took over from a skipped transfer (<see cref="TakeOverUrlLeftBySkippedTransfer" />).
    /// </summary>
    private int firstUrlNumberTransferred;

    /// <summary>
    /// Transfers every URL of one option group in order, each command-line URL once for every URL
    /// its glob expands to, and reports each failure, then disposes the group's
    /// <see cref="TransferDispatch" />, closing its connection pool, whatever the outcome. A group that runs after
    /// a transfer skipped for its <c>--etag-save</c> file transfers that URL in place of its own
    /// (<see cref="TakeOverUrlLeftBySkippedTransfer" />).
    /// </summary>
    /// <param name="group">The option group.</param>
    /// <param name="exitCode">The exit code so far, returned when nothing is transferred.</param>
    /// <returns>
    /// The last transfer's exit code, and whether the run ended: a transfer <see cref="EndsTheRun" />
    /// names is the last, and the URLs after it are not transferred. A URL that is not a well-formed
    /// glob also ends the run, with exit 3, and a group whose extension options claim its connection twice
    /// (<see cref="ExtensionOptionConflictException" />) ends it with exit 2 before anything is transferred,
    /// under <c>-Z</c> too, where the transfers of the groups before it are still performed (ADR-1929).
    /// </returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> TransferAllAsync(CommandLineOptions group, CurlExitCode exitCode)
    {
        CommandLineOptions options = TakeOverUrlLeftBySkippedTransfer(group);
        firstTransferIdOfGroup = transferPerformer.NextTransferId;
        TransferDispatch dispatch;
        try
        {
            dispatch = createTransferDispatch(options);
        }
        catch (ExtensionOptionConflictException conflict)
        {
            // Two extension options claim the group's connection: a command-line error, even under -s (ADR-1010).
            await WriteErrorLinesAsync(["curl: " + conflict.Message, CommandLineRefusal.TryHelpLine]).ConfigureAwait(false);
            await RecordParallelRefusedOptionsAsync(conflict).ConfigureAwait(false);
            return (CurlExitCode.FailedInit, true);
        }

        return await ThenCleanUpAsync(TransferEachUrlAsync(dispatch, options, exitCode), () => EndGroupAsync(dispatch, group)).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives the options a group transfers with: the group's own, or, when the group before it left its URL
    /// behind in <see cref="urlLeftBySkippedTransfer" />, the group's options over that URL, its output entry and
    /// <c>-T</c> file, its own URLs never transferred, as curl 8.22.0 does (measured 2026-11-29, BL-6144).
    /// </summary>
    /// <param name="group">The option group.</param>
    /// <returns>The options the group transfers with.</returns>
    private CommandLineOptions TakeOverUrlLeftBySkippedTransfer(CommandLineOptions group)
    {
        (CommandLineOptions Group, int UrlNumber)? left = urlLeftBySkippedTransfer;
        urlLeftBySkippedTransfer = null;
        firstUrlNumberTransferred = left?.UrlNumber ?? firstUrlNumberOfGroup;
        return left is { } skipped ? group.TakingOverUrlOf(skipped.Group) : group;
    }

    /// <summary>
    /// Ends an option group whatever its outcome: closes its dispatch and counts its URLs, so the next
    /// group's <c>%{urlnum}</c> counts on from them.
    /// </summary>
    /// <param name="dispatch">The group's dispatch.</param>
    /// <param name="options">The option group.</param>
    /// <returns>A task that completes when the group is ended.</returns>
    private async Task EndGroupAsync(TransferDispatch dispatch, CommandLineOptions options)
    {
        await CloseDispatchAsync(dispatch).ConfigureAwait(false);
        firstUrlNumberOfGroup += options.Urls.Count;
    }

    /// <summary>
    /// Closes an option group's dispatch once its transfers are over: at once without <c>-Z</c>, and
    /// when the <c>-Z</c> run ends otherwise, since its transfers may still be running.
    /// </summary>
    /// <param name="dispatch">The group's dispatch.</param>
    /// <returns>A task that completes when the dispatch is closed or left to the run.</returns>
    private async Task CloseDispatchAsync(TransferDispatch dispatch)
    {
        if (parallelRun is { } run)
        {
            run.CloseAtEnd(dispatch);
            return;
        }

        await dispatch.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Transfers every URL of one option group in order, for <see cref="TransferAllAsync" />, opening
    /// the run's <see cref="transferEventOutput" /> once the run's first URL has parsed as a glob: curl
    /// 8.21.0 opens its trace file at the first event, and a URL that is not a well-formed glob makes
    /// none (measured 2026-09-27, BL-242 Notes).
    /// </summary>
    /// <param name="dispatch">What the group transfers through.</param>
    /// <param name="options">The option group.</param>
    /// <param name="exitCode">The exit code so far, returned when nothing is transferred.</param>
    /// <returns>The exit code and run end <see cref="TransferAllAsync" /> returns.</returns>
    /// <remarks>
    /// A group that transferred a skipped glob URL of several URLs ends as <see cref="EndGroupUrlsAsync" /> does.
    /// </remarks>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> TransferEachUrlAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        CurlExitCode exitCode)
    {
        for (int index = 0; index < options.Urls.Count; index++)
        {
            (IReadOnlyList<UrlGlobMatch?>? uploadFiles, UrlGlob? glob, TransferResult? globFailure) =
                await ReadUploadFilesAndGlobAsync(options, index).ConfigureAwait(false);
            if (uploadFiles is null || glob is null)
            {
                return (globFailure!.ExitCode, true);
            }

            if (await RefusedAtSetupAsync(options, index).ConfigureAwait(false) is { } refusedExitCode)
            {
                return (refusedExitCode, true);
            }

            await SizeUploadBeforeTraceFileOpensAsync(options, index).ConfigureAwait(false);
            await SizeFormFilesBeforeTraceFileOpensAsync(options).ConfigureAwait(false);
            await OpenTransferEventOutputOnceAsync(options).ConfigureAwait(false);
            (exitCode, bool runEnded) = await TransferEachMatchAsync(dispatch, options, index, UploadsPairedWithUrl(uploadFiles), glob, exitCode)
                .ConfigureAwait(false);
            if (runEnded)
            {
                return (exitCode, true);
            }
        }

        return await EndGroupUrlsAsync(options, exitCode).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the <c>-T</c> value and the URL at <paramref name="index" /> as globs. One that is not a
    /// well-formed glob prints its lines and ends the run, except a URL past a <c>-Z</c> run's first batch:
    /// curl 8.22.0 then takes that URL as written and carries on, the glob's code becoming the run's
    /// (CGR-170, BL-3699 Notes).
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="index">The URL's position in the group.</param>
    /// <returns>
    /// The upload files and the URL's glob, or <see langword="null" /> for both and the failure that
    /// ended the run.
    /// </returns>
    private async Task<(IReadOnlyList<UrlGlobMatch?>? UploadFiles, UrlGlob? Glob, TransferResult? Failure)> ReadUploadFilesAndGlobAsync(
        CommandLineOptions options,
        int index)
    {
        if (!TryParseUploadFiles(options, index, out IReadOnlyList<UrlGlobMatch?>? uploadFiles, out TransferResult? failure))
        {
            return (null, null, await EndRunAtBadGlobAsync(options, failure).ConfigureAwait(false));
        }

        if (TryParseGlob(options, index, out UrlGlob? glob, out failure))
        {
            return (uploadFiles, glob, null);
        }

        if (parallelRun is not { HoldsFirstBatch: false } run)
        {
            return (null, null, await EndRunAtBadGlobAsync(options, failure).ConfigureAwait(false));
        }

        await WriteGlobFailureLinesAsync(options, failure).ConfigureAwait(false);
        await writeGate.RunExclusiveAsync(() =>
        {
            run.RecordSetupFailure(failure, endsTheRun: false);
            return Task.CompletedTask;
        }).ConfigureAwait(false);
        return (uploadFiles, UrlGlob.Unglobbed(options.Urls[index]), null);
    }

    /// <summary>
    /// Writes a bad glob's lines and records, under <c>-Z</c>, that it ended the run.
    /// </summary>
    /// <param name="options">The option group.</param>
    /// <param name="failure">The glob's failure.</param>
    /// <returns><paramref name="failure" />, once recorded.</returns>
    private async Task<TransferResult> EndRunAtBadGlobAsync(CommandLineOptions options, TransferResult failure)
    {
        await WriteGlobFailureLinesAsync(options, failure).ConfigureAwait(false);
        await RecordParallelRunEndAsync(failure).ConfigureAwait(false);
        return failure;
    }

    /// <summary>
    /// Transfers the command-line URL at <paramref name="index" /> once for every pair of an upload
    /// file and a URL its glob expands to, the upload files the outer loop, as curl 8.21.0 does:
    /// <c>-T '{local.txt,sub/in.txt}' 'http://h/{x,y}/'</c> sent x/local.txt, y/local.txt, x/in.txt
    /// and then y/in.txt (measured 2026-09-27, BL-031 Notes).
    /// </summary>
    /// <param name="dispatch">What the run transfers through.</param>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <param name="uploadFiles">The upload files, or one <see langword="null" /> for no upload.</param>
    /// <param name="glob">The URL's glob.</param>
    /// <param name="exitCode">The exit code so far, returned when nothing is transferred.</param>
    /// <returns>
    /// The last transfer's exit code, and whether a transfer <see cref="EndsTheRun" /> names ended the run. A transfer
    /// skipped for its <c>--etag-save</c> file is the group's last: curl 8.22.0 goes on to the next group.
    /// </returns>
    private async Task<(CurlExitCode ExitCode, bool RunEnded)> TransferEachMatchAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        int index,
        IReadOnlyList<UrlGlobMatch?> uploadFiles,
        UrlGlob glob,
        CurlExitCode exitCode)
    {
        foreach (UrlGlobMatch? uploadMatch in uploadFiles)
        {
            foreach (UrlGlobMatch match in glob.Expand())
            {
                if (transfersLeftBeforeRefusal-- == 0)
                {
                    return (exitCode, true);
                }

                if (!UrlTransfer.TryCreate(options, index, firstUrlNumberTransferred + index, transferPerformer.TakeTransferId(), match, uploadMatch, runsOnWindows, out UrlTransfer? transfer, out TransferResult? nameFailure))
                {
                    await WriteGlobFailureLinesAsync(options, nameFailure).ConfigureAwait(false);
                    await RecordParallelRunEndAsync(nameFailure).ConfigureAwait(false);
                    return (nameFailure.ExitCode, true);
                }

                (exitCode, bool runEnded) = await RunTransferAsync(dispatch, options, transfer, exitCode).ConfigureAwait(false);
                if (runEnded || urlLeftBySkippedTransfer is not null)
                {
                    NoteSkippedGlob(glob, transfer.UrlNumber);
                    return (exitCode, runEnded);
                }
            }
        }

        return (exitCode, false);
    }

    /// <summary>
    /// Expands the <c>-T</c> value paired with the URL at <paramref name="index" /> with
    /// <see cref="UploadFileGlob" />: one upload file per match, or under <c>-g</c> / <c>--globoff</c>
    /// the value as written. curl 8.21.0 reads it before the URL, and a malformed one is exit 3 with
    /// the glob's message about the <c>-T</c> text (measured 2026-09-27, BL-031 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <param name="uploadFiles">
    /// The upload files in curl's order, or one <see langword="null" /> when the URL has no upload;
    /// <see langword="null" /> when the <c>-T</c> value is not a well-formed glob.
    /// </param>
    /// <param name="failure">The exit 3 failure with curl's message; <see langword="null" /> on success.</param>
    /// <returns><see langword="true" /> when <paramref name="uploadFiles" /> was produced.</returns>
    private static bool TryParseUploadFiles(
        CommandLineOptions options,
        int index,
        [NotNullWhen(true)] out IReadOnlyList<UrlGlobMatch?>? uploadFiles,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        if (UploadFileOf(options, index) is not { } uploadFile)
        {
            uploadFiles = [null];
            failure = null;
            return true;
        }

        if (!UploadFileGlob.TryParse(uploadFile, options.GlobOff, out UploadFileGlob? glob, out failure))
        {
            uploadFiles = null;
            return false;
        }

        uploadFiles = [.. glob.ExpandUploadMatches()];
        return true;
    }

    /// <summary>
    /// Reads the URL at <paramref name="index" /> as a glob, or under <c>-g</c> / <c>--globoff</c>
    /// as the one URL it is, as is a URL read from a <c>--url @file</c> (BL-1832).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="index">The URL's position on the command line.</param>
    /// <param name="glob">The glob; <see langword="null" /> when the URL is not a well-formed one.</param>
    /// <param name="failure">The exit 3 failure with curl's message; <see langword="null" /> on success.</param>
    /// <returns><see langword="true" /> when <paramref name="glob" /> was produced.</returns>
    private static bool TryParseGlob(
        CommandLineOptions options,
        int index,
        [NotNullWhen(true)] out UrlGlob? glob,
        [NotNullWhen(false)] out TransferResult? failure)
    {
        if (options.GlobOff || UrlOutputOf(options, index).IsUnglobbed)
        {
            glob = UrlGlob.Unglobbed(options.Urls[index]);
            failure = null;
            return true;
        }

        return UrlGlob.TryParse(options.Urls[index], out glob, out failure);
    }

    /// <summary>
    /// Writes a bad glob's lines, <c>curl: (3) </c> and curl's message, one line per line of the
    /// message, unless <c>-s</c> was given without <c>-S</c>, as curl 8.21.0 does (measured
    /// 2026-09-27, BL-240 Notes).
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="failure">The glob's failure.</param>
    /// <returns>A task that completes when the lines are flushed.</returns>
    private async Task WriteGlobFailureLinesAsync(CommandLineOptions options, TransferResult failure)
    {
        if (ShowsErrors(options))
        {
            await WriteErrorLinesAsync(FormatErrorLine(failure, failure.ErrorMessage).Split('\n')).ConfigureAwait(false);
        }
    }
}
