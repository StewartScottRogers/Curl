using Curl.Cli;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using EasyMimeBody = Curl.Api.Options.Http.EasyMimeBody;

namespace Curl.Console;

// -Z: holding a transfer in the first batch until the batch is set up.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The state of the transfer whose <c>-D</c> file could not be opened while a <c>-Z</c> run's first batch was
    /// being set up, of which the <c>--libcurl</c> source holds nothing; <see langword="null" /> while none has.
    /// </summary>
    private RunningTransferState? stateWhoseHeaderFileAbandonedFirstBatch;

    /// <summary>
    /// Holds a transfer of a <c>-Z</c> run's first batch unstarted, as curl 8.22.0 sets up
    /// <c>--parallel-max</c> plus one transfers before it performs any: its <c>-D</c> file and then its <c>-T</c>
    /// file are opened now, and one that cannot be opened abandons the batch
    /// (<see cref="ParallelRun.AbandonFirstBatchAsync" />), this transfer included, after curl's lines naming the
    /// file. Once the batch is complete its transfers start (BL-3699 Notes, BL-6145).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="StartInParallelAsync" />.</returns>
    private async Task<bool> HoldInFirstBatchAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        bool batchIsComplete = run.HoldInFirstBatch(
            () => StartNowInParallelAsync(run, dispatch, options, transfer, state),
            failure => ReportAbandonedInFirstBatchAsync(dispatch, options, transfer, state, failure));
        if (await HeaderFileSetupFailureAsync(options, transfer, state).ConfigureAwait(false) is { } headerFailure)
        {
            stateWhoseHeaderFileAbandonedFirstBatch = state;

            // Unlike a -T file, a -D file of the batch's extra transfer starts none of the others (measured, BL-6145).
            await run.AbandonFirstBatchAsync(headerFailure).ConfigureAwait(false);
            return true;
        }

        if (!await UploadFileOpensAsync(transfer.UploadFile).ConfigureAwait(false))
        {
            stateWhoseSetupAbandonedFirstBatch = state;
            await run.AbandonFirstBatchAsync(CannotOpenUploadFileFailure, startsOthersWhenExtraFails: true).ConfigureAwait(false);
            return true;
        }

        if (await FormSetupFailureAsync(options, transfer).ConfigureAwait(false) is { } formFailure)
        {
            stateWhoseSetupAbandonedFirstBatch = state;
            state.EndedBeforeLibcurlWasSetUp = true;
            await run.AbandonFirstBatchAsync(formFailure).ConfigureAwait(false);
            return true;
        }

        firstBatchSetUps.Add((options, transfer, state));
        if (FatalSetupFailureOf(options, transfer) is not null)
        {
            run.NoteFatalSetupCandidateAsLastHeld(new(
                NoteFirstBatchInLibcurlSourceAsync,
                () => PerformFatalSetupCandidateAsync(run, dispatch, options, transfer, state)));
        }

        return batchIsComplete && await run.StartHeldAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Opens the <c>-D</c> file of a transfer in a <c>-Z</c> run's first batch and closes it, as curl 8.22.0 opens
    /// it while setting the transfer up, creating it, or truncating it for its option group's first transfer. One
    /// that cannot be opened is reported as the transfer reports it (<see cref="OpenHeaderFileAsync" />).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>The failure, or <see langword="null" /> when the file opens or <c>-D</c> names no file.</returns>
    private async Task<TransferResult?> HeaderFileSetupFailureAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (options.DumpHeaderFile is not { } headerFile || headerFile is StandardOutputHeaderFile or StandardErrorHeaderFile)
        {
            return null;
        }

        runningTransfer.Value = state;
        (Stream? headerStream, TransferResult? failure) = await OpenHeaderFileAsync(options, transfer, headerFile).ConfigureAwait(false);
        if (headerStream is not null)
        {
            await new WriteFailureIgnoringStream(headerStream).DisposeAsync().ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Sets up the <c>-F</c> form of an option group's first URL in a <c>-Z</c> run's first batch, as curl 8.22.0 sets
    /// every handle up before it performs any: a part whose file cannot be opened abandons the batch with exit 26 and
    /// nothing is sent (STD-123, BL-5441; BL-6043). A form reading standard input is left to the transfer, which must
    /// not drain it.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The failure, or <see langword="null" /> when the form builds or the transfer does not carry it.</returns>
    private async Task<TransferResult?> FormSetupFailureAsync(CommandLineOptions options, UrlTransfer transfer)
    {
        EasyMimeBody? mimePost = EasyOptionsFromCommandLine.HttpOf(options).MimePost;
        if (mimePost is null || transfer.UrlIndex != 0 || ReadsStandardInput(mimePost))
        {
            return null;
        }

        _ = TryResolveTransferUrl(options, transfer.Url, transfer.UploadFile, out string transferUrl);
        string scheme = transferUrl[..Math.Max(transferUrl.IndexOf(':', StringComparison.Ordinal), 0)];
        MultipartFormBuildResult form = await BuildFormAsync(options, mimePost, scheme, MailRequestOptionsMapping.SendsFormAsMimeMessage(scheme), isSendingBuild: false).ConfigureAwait(false);
        if (!form.IsBuilt)
        {
            return FormRunEndingFailureOf(form.Failure);
        }

        await form.Body.Content.DisposeAsync().ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Tells whether a transfer's <c>-T</c> file opens, writing curl's <c>cannot open</c> and try-help
    /// lines, even under <c>-s</c>, when it does not. Standard input and no upload always open.
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file, or <see langword="null" /> when the transfer uploads nothing.</param>
    /// <returns><see langword="false" /> when the file cannot be opened.</returns>
    private async Task<bool> UploadFileOpensAsync(string? uploadFile)
    {
        if (uploadFile is null || UploadUrl.IsStandardInput(uploadFile))
        {
            return true;
        }

        FileOpenResult opened = await fileSystem.OpenForReadAsync(uploadFile, CancellationToken.None).ConfigureAwait(false);
        if (opened.Content is { } content)
        {
            await content.DisposeAsync().ConfigureAwait(false);
            return true;
        }

        if (UploadsDirectoryAsEmptyStream(opened))
        {
            return true;
        }

        await WriteErrorLinesAsync([$"curl: cannot open '{uploadFile}'", CommandLineRefusal.TryHelpLine], commandLineEchoEncoding)
            .ConfigureAwait(false);
        return false;
    }
}
