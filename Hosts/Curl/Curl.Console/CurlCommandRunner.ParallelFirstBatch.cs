using System.Collections.Concurrent;
using Curl.Cli;
using Curl.Core;
using Curl.Core.Multipart;
using Curl.Engine;
using Curl.Protocol.Abstractions;
using Libcurl.Misc.ErrorText;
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

    /// <summary>The last option group whose query could not be set; <see langword="null" /> while none has.</summary>
    private CommandLineOptions? optionsWhoseQueryWasRejected;

    /// <summary>
    /// The transfers of a <c>-Z</c> run's first batch whose <c>-D</c> or <c>-T</c> file was kept open at set-up
    /// (<see cref="CloseOrKeepSetUpHeaderStreamAsync" />, <see cref="CloseOrKeepSetUpUploadAsync" />).
    /// </summary>
    private readonly List<RunningTransferState> statesKeepingASetUpStream = [];

    /// <summary>
    /// The <c>-D</c> file names a <c>-Z</c> run's first batch has opened at set-up for the first transfer of an option
    /// group. Only the first such open of a name truncates it: curl 8.23.0 appends to a file an earlier transfer of the
    /// batch already opened, so a name shared by several option groups keeps every group's headers (BL-6235).
    /// </summary>
    private readonly HashSet<string> headerFilesOpenedAtSetUp = [];

    /// <summary>
    /// The <c>-F</c> bodies of a <c>-Z</c> run's first batch kept from set-up because they cannot be sought, as one
    /// holding a named pipe cannot, by option group and whether it is a mail message
    /// (<see cref="CloseOrKeepSetUpFormAsync" />); the group's first send takes one
    /// (<see cref="BuildFormAsync" />).
    /// </summary>
    private readonly ConcurrentDictionary<(CommandLineOptions Options, bool MimeMessage), MultipartFormBuildResult> formsKeptFromSetup = new();

    /// <summary>
    /// Holds a transfer of a <c>-Z</c> run's first batch unstarted, as curl 8.22.0 sets up
    /// <c>--parallel-max</c> plus one transfers before it performs any: its <c>-D</c> file is opened, its
    /// <c>--create-dirs</c> output directories are made and then its <c>-F</c> form is built and its <c>-T</c> file
    /// opened now, and one of these that fails abandons the batch
    /// (<see cref="ParallelRun.AbandonFirstBatchAsync" />), this transfer included, after curl's lines naming the
    /// file or directory. Once the batch is complete its transfers start (BL-3699 Notes, BL-6145, BL-6158).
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
            failure => state.OutputDirectoryCouldNotBeMade
                ? ReportUnmadeOutputDirectoryAsync(dispatch, options, transfer, state, failure)
                : ReportAbandonedInFirstBatchAsync(dispatch, options, transfer, state, failure));
        if (await AbandonsFirstBatchAtSetUpAsync(run, dispatch, options, transfer, state).ConfigureAwait(false))
        {
            return true;
        }

        // curl switches standard output to binary mode as it sets the transfer up, so the -w lines of a transfer
        // of the batch that ends before this one is performed already end in a bare line feed (BL-6182).
        standardOutputSwitchedToBinary |= !options.UseAscii && !transfer.WritesToFile;
        firstBatchSetUps.Add((options, transfer, state));
        NoteLastHeldFailsAtOnceWhenUrlRejected(run, options, transfer);

        if (FatalSetupFailureOf(options, transfer) is not null)
        {
            run.NoteFatalSetupCandidateAsLastHeld(new(
                NoteFirstBatchInLibcurlSourceAsync,
                () => PerformFatalSetupCandidateAsync(run, dispatch, options, transfer, state)));
        }

        return batchIsComplete && await run.StartHeldAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Sets the transfer just held up as far as curl's tool does before it performs any, and abandons the batch
    /// (<see cref="ParallelRun.AbandonFirstBatchAsync" />) at the first step that fails: its <c>-D</c> file, its URL
    /// (<see cref="UrlSetupFailureAsync" />), its <c>--create-dirs</c> directories, then
    /// <see cref="AbandonsFirstBatchAtRequestSetUpAsync" />.
    /// </summary>
    /// <returns><see langword="true" /> when it abandoned the batch.</returns>
    private async Task<bool> AbandonsFirstBatchAtSetUpAsync(ParallelRun run, TransferDispatch dispatch, CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        if (await HeaderFileSetupFailureAsync(options, transfer, state).ConfigureAwait(false) is { } headerFailure)
        {
            stateWhoseHeaderFileAbandonedFirstBatch = state;

            // Unlike a -T file, a -D file of the batch's extra transfer starts none of the others (measured, BL-6145).
            await run.AbandonFirstBatchAsync(headerFailure).ConfigureAwait(false);
            return true;
        }

        if (await UrlSetupFailureAsync(dispatch.Dispatcher, options, transfer, state).ConfigureAwait(false) is { } urlFailure)
        {
            state.RefusedAtSetUp = true;

            // As curl 8.24.0's create_transfer returns its failure, no transfer of the batch is performed (BL-7004).
            await run.AbandonFirstBatchAsync(urlFailure).ConfigureAwait(false);
            return true;
        }

        if (await OutputDirectorySetupFailureAsync(options, transfer, state).ConfigureAwait(false) is { } directoryFailure)
        {
            stateWhoseSetupAbandonedFirstBatch = state;

            // As for a -D file, the batch's extra transfer failing here starts none of the others (measured, BL-6158).
            await run.AbandonFirstBatchAsync(directoryFailure).ConfigureAwait(false);
            return true;
        }

        return await AbandonsFirstBatchAtRequestSetUpAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);
    }

    /// <summary>
    /// Sets up what the transfer just held sends: its <c>-F</c> form, the option values curl refuses
    /// (<see cref="SetoptFailureAsync" />) and its <c>-T</c> file, and abandons the batch at the first that fails.
    /// </summary>
    /// <returns><see langword="true" /> when it abandoned the batch.</returns>
    private async Task<bool> AbandonsFirstBatchAtRequestSetUpAsync(ParallelRun run, TransferDispatch dispatch, CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        if (await FormSetupFailureAsync(options, transfer).ConfigureAwait(false) is { } formFailure)
        {
            stateWhoseSetupAbandonedFirstBatch = state;
            state.EndedBeforeLibcurlWasSetUp = true;
            await run.AbandonFirstBatchAsync(formFailure).ConfigureAwait(false);
            return true;
        }

        runningTransfer.Value = state;
        _ = TryResolveTransferUrl(options, transfer.Url, transfer.UploadFile, out string transferUrl);
        if (await SetoptFailureAsync(dispatch.Dispatcher, options, transfer, transfer.Url, transferUrl, EventsBeforeConnecting(transfer)).ConfigureAwait(false) is { } setoptFailure)
        {
            state.RefusedAtSetUp = true;
            await run.AbandonFirstBatchAsync(setoptFailure).ConfigureAwait(false);
            return true;
        }

        // curl opens no -T file for a transfer --skip-existing skips (BL-7683).
        if (ExistingOutputFileToSkip(options, transfer, transferUrl) is null
            && !await OpenUploadFileAtSetUpAsync(transfer.UploadFile, state).ConfigureAwait(false))
        {
            stateWhoseSetupAbandonedFirstBatch = state;
            await run.AbandonFirstBatchAsync(CannotOpenUploadFileFailure, startsOthersWhenExtraFails: true).ConfigureAwait(false);
            return true;
        }

        return false;
    }

    /// <summary>
    /// The failure of a URL curl refuses while setting a transfer up, ending the run: a <c>-T</c> URL the file name
    /// cannot be appended to, or one a <c>-G</c> / <c>--url-query</c> query cannot be set on, whose line is written here.
    /// </summary>
    /// <param name="dispatcher">The dispatcher, whose handlers serve schemes a query can be set on.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>The failure, or <see langword="null" /> when the URL passes both.</returns>
    private async Task<TransferResult?> UrlSetupFailureAsync(ProtocolDispatcher dispatcher, CommandLineOptions options, UrlTransfer transfer, RunningTransferState state)
    {
        runningTransfer.Value = state;
        if (!TryResolveTransferUrl(options, transfer.Url, transfer.UploadFile, out string transferUrl))
        {
            state.UrlWasRejected = true;
            return UploadUrlMalformedFailure;
        }

        if (RemoteNameExtractionFailureOf(dispatcher, options, transfer, transferUrl) is { } extractionFailure)
        {
            state.EndedBeforeLibcurlWasSetUp = true;
            return await RefuseRemoteNameExtractionAsync(options, extractionFailure).ConfigureAwait(false);
        }

        return QueryRejectionOf(transferUrl, dispatcher, options) is { } queryRejection
            ? await RefuseQueryAtSetUpAsync(options, transfer, state, queryRejection).ConfigureAwait(false)
            : null;
    }

    /// <summary>Writes the line of a query curl's tool cannot set as it sets a transfer up, and records what <c>-w</c> prints for it.</summary>
    /// <returns><paramref name="queryRejection" />.</returns>
    private async Task<TransferResult> RefuseQueryAtSetUpAsync(CommandLineOptions options, UrlTransfer transfer, RunningTransferState state, TransferResult queryRejection)
    {
        state.UrlWasRejected = true;
        state.EndedBeforeLibcurlWasSetUp = true;
        await WriteQueryRejectedLineAsync(options, transfer, state, queryRejection).ConfigureAwait(false);
        return queryRejection;
    }

    /// <summary>
    /// Notes the transfer just held as failing at once when its URL is one curl cannot parse: it fails with exit 3 as
    /// soon as it is performed, ahead of every connection (BL-6187).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    private void NoteLastHeldFailsAtOnceWhenUrlRejected(ParallelRun run, CommandLineOptions options, UrlTransfer transfer)
    {
        // A transfer --skip-existing skips never has its URL read (BL-7683).
        if (options.FailEarly
            && ExistingOutputFileToSkip(options, transfer, UnperformedTransferUrlOf(options, transfer)) is null
            && IsUrlRejectedAtOnce(options, transfer))
        {
            run.NoteLastHeldFailsAtOnce();
        }
    }

    /// <summary>Whether the transfer's URL is one curl cannot parse (BL-6187).</summary>
    private static bool IsUrlRejectedAtOnce(CommandLineOptions options, UrlTransfer transfer) =>
        !TransferPerformer.TryParseTransferUrl(
            QueryUrl.Append(transfer.Url, options),
            options.DisallowUsernameInUrl,
            QueryUrl.KeepsPathAsIs(options),
            out _,
            out _);

    /// <summary>
    /// Opens the <c>-D</c> file of a transfer in a <c>-Z</c> run's first batch, as curl 8.22.0 opens it while setting
    /// the transfer up, creating it, or truncating it for its option group's first transfer, and then closes or keeps
    /// it (<see cref="CloseOrKeepSetUpHeaderStreamAsync" />). One that cannot be opened is reported as the transfer
    /// reports it (<see cref="OpenHeaderFileAsync" />).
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
        return await OpenSetUpHeaderFileAsync(options, transfer, headerFile, state, ChooseSetUpWriteMode(transfer, state, headerFile)).ConfigureAwait(false);
    }

    /// <summary>
    /// Truncate for the first transfer of an option group that reaches a <c>-D</c> file not yet opened at set-up;
    /// append for every other transfer.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="headerFile">The <c>-D</c> file name.</param>
    /// <returns>The mode to open the file in.</returns>
    private FileWriteMode ChooseSetUpWriteMode(UrlTransfer transfer, RunningTransferState state, string headerFile) =>
        transfer.TransferId == state.FirstTransferIdOfGroup && headerFilesOpenedAtSetUp.Add(headerFile)
            ? FileWriteMode.Truncate
            : FileWriteMode.Append;

    /// <summary>Opens a <c>-D</c> file at set-up, notes it opened, and closes or keeps it.</summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="headerFile">The <c>-D</c> file name.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="writeMode">The mode to open the file in.</param>
    /// <returns>The failure, or <see langword="null" /> when the file opens.</returns>
    private async Task<TransferResult?> OpenSetUpHeaderFileAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        string headerFile,
        RunningTransferState state,
        FileWriteMode writeMode)
    {
        (Stream? headerStream, TransferResult? failure) = await OpenHeaderFileAsync(options, transfer, headerFile, writeMode).ConfigureAwait(false);
        if (headerStream is not null)
        {
            state.HeaderFileOpenedAtSetUp = true;
            await CloseOrKeepSetUpHeaderStreamAsync(headerStream, state).ConfigureAwait(false);
        }

        return failure;
    }

    /// <summary>
    /// Closes a <c>-D</c> file just opened at set-up when it can be sought, as a regular file can: its transfer opens
    /// it again, so that it appends after what earlier transfers wrote to it. One that cannot be sought, as a named
    /// pipe cannot, is kept open for the transfer, because curl 8.22.0 opens it once and a close would end its
    /// reader (BL-6159).
    /// </summary>
    /// <param name="headerStream">The open <c>-D</c> file.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>A task that completes when the file is closed or kept.</returns>
    private async Task CloseOrKeepSetUpHeaderStreamAsync(Stream headerStream, RunningTransferState state)
    {
        if (headerStream.CanSeek)
        {
            await new WriteFailureIgnoringStream(headerStream).DisposeAsync().ConfigureAwait(false);
            return;
        }

        state.HeaderStreamKeptFromSetup = headerStream;
        statesKeepingASetUpStream.Add(state);
    }

    /// <summary>
    /// Closes a <c>-T</c> file just opened at set-up when it can be sought, as a regular file can: its transfer opens
    /// it again. One that cannot be sought, as a named pipe cannot, is kept open for the transfer, because curl
    /// 8.22.0 opens it once, and a close would break its writer's pipe and a second open wait for another writer
    /// (BL-6173).
    /// </summary>
    /// <param name="opened">The successful open of the <c>-T</c> file.</param>
    /// <param name="content">The open file.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>A task that completes when the file is closed or kept.</returns>
    private async Task CloseOrKeepSetUpUploadAsync(FileOpenResult opened, Stream content, RunningTransferState state)
    {
        if (content.CanSeek)
        {
            await content.DisposeAsync().ConfigureAwait(false);
            return;
        }

        state.UploadKeptFromSetup = opened;
        statesKeepingASetUpStream.Add(state);
    }

    /// <summary>
    /// Closes a <c>-F</c> body just built at set-up when it can be sought, as one of regular files and text can: its
    /// transfer builds it again. One that cannot be sought, as one holding a named pipe cannot, is kept for the
    /// transfer that sends it, so the pipe is opened once and its writer's bytes are sent, as curl 8.22.0 opens a
    /// form file only to send it (BL-6179, ADR-1521).
    /// </summary>
    /// <param name="body">The built body.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="mimeMessage">Whether the body is a mail message rather than a form.</param>
    /// <returns>A task that completes when the body is closed or kept.</returns>
    private async Task CloseOrKeepSetUpFormAsync(StreamBody body, CommandLineOptions options, bool mimeMessage)
    {
        if (body.Content.CanSeek)
        {
            await body.Content.DisposeAsync().ConfigureAwait(false);
            return;
        }

        formsKeptFromSetup[(options, mimeMessage)] = new MultipartFormBuildResult(body, null);
    }

    /// <summary>
    /// Closes each <c>-D</c> and <c>-T</c> file and <c>-F</c> body kept open from set-up that no transfer took, as
    /// those of an abandoned first batch are not.
    /// </summary>
    /// <returns>A task that completes when they are closed.</returns>
    private async Task CloseSetUpStreamsNoTransferTookAsync()
    {
        foreach (RunningTransferState state in statesKeepingASetUpStream)
        {
            if (state.TakeHeaderStreamKeptFromSetup() is { } headerStream)
            {
                await new WriteFailureIgnoringStream(headerStream).DisposeAsync().ConfigureAwait(false);
            }

            if (state.TakeUploadKeptFromSetup() is { } upload)
            {
                await upload.Content!.DisposeAsync().ConfigureAwait(false);
            }
        }

        foreach (MultipartFormBuildResult form in formsKeptFromSetup.Values)
        {
            await form.Body!.Content.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Makes the <c>--create-dirs</c> directories of the output file of a transfer in a <c>-Z</c> run's first batch,
    /// as curl 8.22.0 makes them while setting the transfer up, after its <c>-D</c> file and before its <c>-T</c> and
    /// <c>-F</c> files. One that cannot be made is reported as the transfer reports it
    /// (<see cref="ReportCannotCreateOutputDirectoryAsync" />).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>
    /// The failure, or <see langword="null" /> when the directories are there, <c>--create-dirs</c> was not given or
    /// the body goes to no file.
    /// </returns>
    private async Task<TransferResult?> OutputDirectorySetupFailureAsync(
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        if (!options.CreateDirectories
            || OutputFileAtSetupOf(options, transfer) is not { } outputFile
            || OutputFileDirectories.CreateLeadingDirectories(OutputPaths, outputFile, runsOnWindows) is not { } failure)
        {
            return null;
        }

        runningTransfer.Value = state;
        return await ReportCannotCreateOutputDirectoryAsync(options, failure).ConfigureAwait(false);
    }

    /// <summary>
    /// Names the file a transfer will save its body to, as far as its setup knows it: the <c>-o</c> name, whatever
    /// the URL, or the remote name of its URL (<see cref="ResolveOutputFile" />), which parses when it gives a name
    /// (<see cref="UrlSetupFailureAsync" />), a user name <c>--disallow-username-in-url</c> refuses later included.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The file, or <see langword="null" /> when there is none to name.</returns>
    private string? OutputFileAtSetupOf(CommandLineOptions options, UrlTransfer transfer)
    {
        if (transfer.OutputFileName is { } fileName)
        {
            return InOutputDirectory(options, fileName);
        }

        string url = QueryUrl.Append(UnperformedTransferUrlOf(options, transfer), options);
        _ = TransferPerformer.TryParseTransferUrl(url, disallowUsernameInUrl: false, QueryUrl.KeepsPathAsIs(options), out CurlUrl? parsed, out _);
        return ResolveOutputFile(options, transfer, parsed!);
    }

    /// <summary>
    /// Writes the report of the transfer whose <c>--create-dirs</c> directory abandoned a <c>-Z</c> run's first
    /// batch. curl 8.22.0 stops before it numbers the transfer or hands its URL on, so <c>-w</c> prints
    /// <c>%{xfer_id}</c> and <c>%{conn_id}</c> -1, <c>%{url}</c> as given and no <c>%{url_effective}</c>,
    /// <c>%{filename_effective}</c> or <c>%{scheme}</c>; it writes none of the cleanup files and nothing in the
    /// <c>--libcurl</c> source (measured 2026-11-29, BL-6158).
    /// </summary>
    /// <param name="dispatch">What the transfer would have gone through, with its cookies.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <param name="failure">The failure that abandoned the batch.</param>
    /// <returns>A task that completes when the report is written.</returns>
    private Task ReportUnmadeOutputDirectoryAsync(
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state,
        TransferResult failure) =>
        ReportAsync(
            dispatch,
            options,
            transfer.WithoutTransferNumber(),
            state,
            TransferResult.Failure(failure.ExitCode, CurlEasyErrorText.Of(failure.ExitCode)),
            transfer.Url,
            transferUrl: string.Empty);

    /// <summary>
    /// Sets up the <c>-F</c> form of an option group's first URL in a <c>-Z</c> run's first batch, as curl 8.22.0 sets
    /// every handle up before it performs any: a part whose file cannot be opened abandons the batch with exit 26 and
    /// nothing is sent (STD-123, BL-5441; BL-6043). A form reading standard input is left to the transfer, which must
    /// not drain it, and a form already kept from an earlier set-up of the group, as for a globbed URL, is not built
    /// again (<see cref="CloseOrKeepSetUpFormAsync" />).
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
        bool mimeMessage = MailRequestOptionsMapping.SendsFormAsMimeMessage(scheme);
        if (formsKeptFromSetup.ContainsKey((options, mimeMessage)))
        {
            return null;
        }

        MultipartFormBuildResult form = await BuildFormAsync(options, mimePost, scheme, mimeMessage, isSendingBuild: false).ConfigureAwait(false);
        if (!form.IsBuilt)
        {
            return FormRunEndingFailureOf(form.Failure);
        }

        await CloseOrKeepSetUpFormAsync(form.Body, options, mimeMessage).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Opens the <c>-T</c> file of a transfer in a <c>-Z</c> run's first batch and then closes or keeps it
    /// (<see cref="CloseOrKeepSetUpUploadAsync" />), writing curl's <c>cannot open</c> and try-help lines, even
    /// under <c>-s</c>, when it does not open. Standard input and no upload always open.
    /// </summary>
    /// <param name="uploadFile">The <c>-T</c> file, or <see langword="null" /> when the transfer uploads nothing.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns><see langword="false" /> when the file cannot be opened.</returns>
    private async Task<bool> OpenUploadFileAtSetUpAsync(string? uploadFile, RunningTransferState state)
    {
        if (uploadFile is null || UploadUrl.IsStandardInput(uploadFile))
        {
            return true;
        }

        FileOpenResult opened = await OpenUploadFileAsync(uploadFile).ConfigureAwait(false);
        if (opened.Content is { } content)
        {
            await CloseOrKeepSetUpUploadAsync(opened, content, state).ConfigureAwait(false);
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
