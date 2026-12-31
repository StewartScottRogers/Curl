using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// What <see cref="CurlCommandRunner" /> keeps about one transfer while it runs and until its
/// <c>-w</c> output is written: one per transfer, so that transfers running at once under <c>-Z</c>
/// never see each other's (ADR-0127, decision 5).
/// </summary>
/// <param name="firstTransferIdOfGroup">
/// The <c>%{xfer_id}</c> of its option group's first transfer, which truncates the group's <c>-D</c> file.
/// </param>
/// <param name="laterGroups">The option groups after its own, in order.</param>
/// <param name="abortToken">
/// Cancelled when <c>--fail-early</c> aborts the transfer because another failed;
/// <see cref="CancellationToken.None" /> outside <c>-Z</c>.
/// </param>
/// <param name="standardOutput">
/// Standard output, deferring a write failure as curl's stdio buffer does: the run's one without
/// <c>-Z</c>, and one of the transfer's own under it, so that one transfer's failure is never
/// another's (task BL-773).
/// </param>
/// <param name="gatedStandardOutput"><paramref name="standardOutput" /> through the run's <see cref="WriteGate" />.</param>
internal sealed class RunningTransferState(
    long firstTransferIdOfGroup,
    IReadOnlyList<CommandLineOptions> laterGroups,
    CancellationToken abortToken,
    StandardOutputFailureDeferringStream standardOutput,
    Stream gatedStandardOutput) : EngineTransferState
{
    /// <summary>
    /// Gets standard output as the transfer writes it, which records the transfer's write failure:
    /// the run's without <c>-Z</c>, the transfer's own under it.
    /// </summary>
    internal StandardOutputFailureDeferringStream StandardOutput { get; } = standardOutput;

    /// <summary>Gets <see cref="StandardOutput" /> through the run's <see cref="WriteGate" />.</summary>
    internal Stream GatedStandardOutput { get; } = gatedStandardOutput;

    /// <summary>Gets the <c>%{xfer_id}</c> of the transfer's option group's first transfer.</summary>
    internal long FirstTransferIdOfGroup { get; } = firstTransferIdOfGroup;

    /// <summary>Gets the option groups that run after the transfer's own, in order.</summary>
    internal IReadOnlyList<CommandLineOptions> LaterGroups { get; } = laterGroups;

    /// <summary>Gets the token <c>--fail-early</c> cancels to abort the transfer under <c>-Z</c>.</summary>
    internal CancellationToken AbortToken { get; } = abortToken;

    /// <summary>
    /// Gets or sets the file the transfer saved its body to, under the name <c>-J</c> gave it if it
    /// gave one, printed by <c>%{filename_effective}</c>; <see langword="null" /> while the body goes
    /// to standard output.
    /// </summary>
    internal string? OutputFileName { get; set; }

    /// <summary>
    /// Gets or sets whether the transfer ended because its <c>-T</c> file could not be opened: curl named the
    /// <c>-o</c> file by then but never reached the URL's scheme, so <c>%{scheme}</c> prints nothing (BL-5339).
    /// </summary>
    internal bool UploadFileCouldNotBeOpened { get; set; }

    /// <summary>
    /// Gets or sets whether the transfer's <c>-F</c> form names an encoder curl does not have, which curl 8.24.0
    /// finds while it sets the transfer up, so <c>-w</c> prints no <c>%{scheme}</c> or number for it (STD-590).
    /// </summary>
    internal bool FormEncoderRefused { get; set; }

    /// <summary>
    /// Gets or sets whether the transfer's <c>-D</c> file, or a leading directory of it, could not be opened: curl
    /// stops before it hands the URL on, so <c>-w</c> prints no URL, number or connection for it (BL-6157).
    /// </summary>
    internal bool HeaderFileCouldNotBeOpened { get; set; }

    /// <summary>
    /// Gets or sets whether another transfer's file that cannot be opened abandoned the <c>-Z</c> first batch holding
    /// this one, which is therefore never performed (BL-6157).
    /// </summary>
    internal bool AbandonedForAnUnopenedFile { get; set; }

    /// <summary>
    /// Gets or sets whether a <c>--create-dirs</c> directory of the transfer's output file could not be made (BL-6158, BL-7529).
    /// </summary>
    internal bool OutputDirectoryCouldNotBeMade { get; set; }

    /// <summary>Gets or sets a value indicating whether the <c>--create-dirs</c> directory of the transfer's <c>--etag-save</c> file could not be made, which ended the run (BL-7542).</summary>
    internal bool EtagDirectoryCouldNotBeMade { get; set; }

    /// <summary>Gets or sets whether <c>-C</c> past zero beside a request body refused the transfer, so <c>-w</c> prints <c>%{method}</c> <c>GET</c> (BL-7205).</summary>
    internal bool RefusedBeforeItsMethodWasSet { get; set; }

    /// <summary>
    /// Gets whether a file that cannot be opened, its own or another's, its own output directory that cannot be
    /// made, or a <c>-F</c> encoder curl does not have kept the transfer from being performed, so <c>-w</c> prints <c>%{conn_id}</c> -1 and no
    /// <c>%{scheme}</c> or <c>%{referer}</c>, as curl 8.22.0 does.
    /// </summary>
    internal bool NeverPerformedForASetupFailure =>
        HeaderFileCouldNotBeOpened || UploadFileCouldNotBeOpened || AbandonedForAnUnopenedFile || OutputDirectoryCouldNotBeMade || FormEncoderRefused;

    /// <summary>
    /// Gets or sets whether a <c>--fail-early</c> failure ended the <c>-Z</c> run while this transfer, past
    /// <c>--parallel-max</c>, was waiting to start: curl 8.22.0 has set it up but never adds it to its multi
    /// handle, so <c>-w</c> prints <c>%{xfer_id}</c> -1 and <c>%{url_effective}</c> as given (BL-6163).
    /// </summary>
    internal bool NeverAddedAfterEarlyFailure { get; set; }

    /// <summary>
    /// Gets or sets whether a refused later <c>--next</c> group left this <c>-Z</c> transfer unperformed (BL-7204).
    /// </summary>
    internal bool LeftUnperformedForARefusedGroup { get; set; }

    /// <summary>
    /// Gets whether <c>-w</c> prints <c>%{conn_id}</c> -1 and no <c>%{scheme}</c> or <c>%{referer}</c>
    /// (<see cref="NeverPerformedForASetupFailure" />, <see cref="NeverAddedAfterEarlyFailure" />,
    /// <see cref="LeftUnperformedForARefusedGroup" />, <see cref="SkippedExistingOutputFile" />,
    /// <see cref="RefusedBeforeItsMethodWasSet" />).
    /// </summary>
    internal bool HasNoConnectionSchemeOrReferer =>
        RefusedBeforeItsMethodWasSet || NeverPerformedForASetupFailure || NeverAddedAfterEarlyFailure || LeftUnperformedForARefusedGroup || SkippedExistingOutputFile;

    /// <summary>
    /// Gets or sets whether the transfer is reporting a line from the pool's search for a connection to share
    /// (<c>Multiplexed connection found</c>, <c>MAX_CONCURRENT_STREAMS reached, skip</c>), which curl writes
    /// before the transfer has a connection, so its <c>--trace-ids</c> marker reads <c>[&lt;xfer&gt;-x]</c>
    /// and takes no <c>%{conn_id}</c> (measured, BL-6249).
    /// </summary>
    internal bool IsChoosingConnection { get; set; }

    /// <summary>
    /// Gets or sets whether <c>--skip-existing</c> skipped the transfer because its output file was
    /// already there; under <c>-Z</c> its report then waits for the running transfers (CGR-293).
    /// </summary>
    internal bool SkippedExistingOutputFile { get; set; }

    /// <summary>
    /// Gets whether <c>-w</c> prints <c>%{xfer_id}</c> -1 because no handle was given the transfer
    /// (<see cref="NeverAddedAfterEarlyFailure" />, <see cref="SkippedExistingOutputFile" />).
    /// </summary>
    internal bool WasNeverGivenToAHandle => NeverAddedAfterEarlyFailure || SkippedExistingOutputFile;

    /// <summary>
    /// Gets or sets whether the transfer ended before curl handed its options to libcurl (a <c>-F</c> or <c>-D</c> file
    /// or an output file that cannot be opened, a URL curl cannot parse), so its report writes no <c>-c</c> jar,
    /// <c>--alt-svc</c> file or <c>--hsts</c> file (BL-6109).
    /// </summary>
    internal bool EndedBeforeLibcurlWasSetUp { get; set; }

    /// <summary>
    /// Gets or sets whether curl refused the transfer's URL, or the query appended to it, before it set the URL on its
    /// handle (exit 3, <c>URL rejected: ...</c>): <c>%{url_effective}</c> then prints nothing, as the handle holds no URL
    /// (curl 8.24.0, measured 2026-12-18, STD-491). Also set for a transfer <c>--skip-existing</c> skipped whose URL
    /// curl cannot parse as typed, one without a scheme included (BL-7684).
    /// </summary>
    internal bool UrlWasRejected { get; set; }

    /// <summary>
    /// Gets or sets whether curl refused the transfer as it began, before it had a connection: its URL, a <c>--resolve</c>
    /// entry, its proxy or its credentials (<see cref="CurlCommandRunner" />'s <c>RetryRefusalAsync</c>). It has no
    /// <c>%{conn_id}</c> (measured, curl 8.24.0, BL-7502).
    /// </summary>
    internal bool RefusedBeforeConnecting { get; set; }

    /// <summary>
    /// Gets or sets whether curl's tool refused the URL or an option value of a transfer of a <c>-Z</c> run's first batch while it set the
    /// transfer up, which abandons the batch: this transfer alone has no <c>%{xfer_id}</c> (measured, curl 8.24.0, BL-7502).
    /// </summary>
    internal bool RefusedAtSetUp { get; set; }

    /// <summary>
    /// Gets or sets whether the transfer ended without being performed (a <c>-T</c> file that cannot be opened, a
    /// refused option, a <c>-Z</c> transfer never started), so its report writes no <c>-c</c> jar (BL-6109).
    /// </summary>
    internal bool EndedBeforeBeingPerformed { get; set; }

    /// <summary>
    /// Gets or sets the output file the transfer opened, which <c>--remove-on-error</c> deletes when
    /// it fails; <see langword="null" /> while no file was opened.
    /// </summary>
    internal string? OpenedOutputFile { get; set; }

    /// <summary>
    /// Gets or sets, under <c>-w</c>, the code of the last response status line the transfer received
    /// (<see cref="ResponseCodeRecordingTransferEvents" />), which a <c>-Z</c> transfer <c>--fail-early</c>
    /// aborted prints as <c>%{http_code}</c>; <see langword="null" /> while none was received.
    /// </summary>
    internal int? ReceivedResponseCode { get; set; }

    /// <summary>
    /// Gets or sets whether a <c>-Z --fail-early</c> run had failed when the transfer connected, so it is aborted
    /// as it connects and reports one connection, as curl 8.22.0 does (BL-6186).
    /// </summary>
    internal bool ConnectedAfterEarlyFailure { get; set; }

    /// <summary>
    /// Gets or sets what records whether the transfer's handler reported it past connect or open, and
    /// the status lines its byte reports draw; a new one for each attempt. The first is only a placeholder.
    /// </summary>
    internal TransferProgressRecorder Progress { get; set; } = new(TimeProvider.System);

    /// <summary>
    /// Gets or sets the transfer's <c>-#</c> bar, which <see cref="Progress" /> passes every report on
    /// to; <see langword="null" /> when the bar is not shown.
    /// </summary>
    internal ProgressBarRecorder? ProgressBar { get; set; }

    /// <summary>
    /// Gets or sets the transfer's share of a <c>-Z</c> run's combined progress meter, which its
    /// <see cref="Progress" /> passes every byte report on to; <see langword="null" /> outside one or
    /// when the run shows no meter (BL-521).
    /// </summary>
    internal ParallelTransferProgress? ParallelProgress { get; set; }

    /// <summary>
    /// Gets or sets the transfer's place at its host in a <c>-Z</c> run's <see cref="ParallelHostQueue" />, which <c>--retry</c>
    /// gives up for the wait between attempts (<see cref="ParallelHostSlot" />); <see langword="null" /> outside a run, and for a
    /// transfer that never counted at its host.
    /// </summary>
    internal ParallelHostSlot? HostSlot { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the transfer has written the progress meter's header
    /// lines, which curl 8.21.0 writes once however many times <c>--retry</c> runs the transfer.
    /// </summary>
    internal bool ProgressMeterHeaderWritten { get; set; }

    /// <summary>
    /// Gets or sets how many times <c>--retry</c> has run the transfer again, printed by
    /// <c>%{num_retries}</c> (task BL-513).
    /// </summary>
    internal int RetryCount { get; set; }

    /// <summary>
    /// Gets or sets what the transfer's easy handle answered to <c>curl_easy_getinfo</c> after its last perform,
    /// which its <c>-w</c> output prints (ADR-0625, BL-2452); <see langword="null" /> without <c>-w</c>, under
    /// <c>-Z</c>, and for a transfer that never reached its handle.
    /// </summary>
    internal EasyHandleWriteOutInfo? EasyWriteOutInfo { get; set; }

    /// <summary>
    /// Gets or sets the warning <c>--retry</c> gave up its retries with, such as
    /// <see cref="TransferRetryWarning.RetryAfterExceedsMaxTime" />, which curl 8.21.0 prints
    /// after the transfer's progress meter (upstream test366, BL-2008); <see langword="null" />
    /// when it gave up none.
    /// </summary>
    internal string? AbandonedRetryWarning { get; set; }

    /// <summary>
    /// Gets or sets curl's <c>Warning: Failed to open the file</c> line for an <c>-o</c> file the
    /// transfer could not open, held back so it is printed after the progress meter's closing
    /// newline as curl 8.21.0 does (AF-0145, BL-1964); <see langword="null" /> when there is none
    /// or it was already printed.
    /// </summary>
    internal string? OutputFileOpenWarning { get; set; }

    /// <summary>
    /// Gets or sets whether the transfer's <c>-D</c> file was opened while a <c>-Z</c> run's first batch was set up,
    /// which truncated it if it was to be, so the transfer's own open appends (BL-6235).
    /// </summary>
    internal bool HeaderFileOpenedAtSetUp { get; set; }

    /// <summary>
    /// Gets or sets the <c>-D</c> file opened while a <c>-Z</c> run's first batch was set up and kept open for the
    /// transfer because it cannot be sought, as a named pipe cannot, whose reader a close would end;
    /// <see langword="null" /> when none was kept or it has been taken (<see cref="TakeHeaderStreamKeptFromSetup" />).
    /// </summary>
    internal Stream? HeaderStreamKeptFromSetup { get; set; }

    /// <summary>
    /// Takes <see cref="HeaderStreamKeptFromSetup" />, which the caller then closes.
    /// </summary>
    /// <returns>The stream, or <see langword="null" /> when there is none to take.</returns>
    internal Stream? TakeHeaderStreamKeptFromSetup()
    {
        Stream? kept = HeaderStreamKeptFromSetup;
        HeaderStreamKeptFromSetup = null;
        return kept;
    }

    /// <summary>
    /// Gets or sets the open of the <c>-T</c> file made while a <c>-Z</c> run's first batch was set up and kept for
    /// the transfer because the file cannot be sought, as a named pipe cannot, whose writer a close would end;
    /// <see langword="null" /> when none was kept or it has been taken (<see cref="TakeUploadKeptFromSetup" />).
    /// </summary>
    internal FileOpenResult? UploadKeptFromSetup { get; set; }

    /// <summary>
    /// Takes <see cref="UploadKeptFromSetup" />, whose file the caller then closes.
    /// </summary>
    /// <returns>The open, or <see langword="null" /> when there is none to take.</returns>
    internal FileOpenResult? TakeUploadKeptFromSetup()
    {
        FileOpenResult? kept = UploadKeptFromSetup;
        UploadKeptFromSetup = null;
        return kept;
    }

    /// <summary>
    /// Gets or sets the transfer's <c>-o</c> file, which <see cref="OutputFailureTransferEvents" /> asks
    /// whether it could be opened; <see langword="null" /> when the body goes elsewhere.
    /// </summary>
    internal DeferredOutputFileStream? OutputFile { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the handler's transfer succeeded and only creating
    /// the empty <c>-o</c> file afterwards failed it with exit 23, so the progress meter finishes
    /// with curl 8.21.0's done rows, as after a success (BL-2039).
    /// </summary>
    internal bool SucceededBeforeOutputFileCreationFailed { get; set; }

    /// <summary>
    /// Gets or sets the <see cref="TimeProvider.GetTimestamp" /> the transfer started at, which the
    /// diagnostic log's end line measures its elapsed milliseconds from (ADR-0222).
    /// </summary>
    internal long StartTimestamp { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the transfer is a <c>-T</c> upload under <c>-C -</c>,
    /// whose meter curl 8.21.0 heads with <c>** Resuming transfer from byte position -1</c> whatever
    /// the <c>-o</c> file holds (task BL-416).
    /// </summary>
    internal bool UploadResumesFromUnknownOffset { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the transfer is a <c>-T .</c> upload, which curl
    /// 8.22.0 reads from standard input without blocking under its own progress callback
    /// (<c>tool_readbusy_cb</c>), so <c>Curl_pgrsDone</c> ends its meter with no newline
    /// (upstream test1498, BL-2170).
    /// </summary>
    internal bool UploadsFromStandardInputWithoutBlocking { get; set; }

    /// <summary>
    /// Gets or sets where the transfer's <c>-v</c> and trace events go once it is set up to connect:
    /// under <c>--trace-ids</c> marked with its IDs (task BL-648); <see cref="NoTransferEvents.Instance" /> until then.
    /// </summary>
    internal ITransferEvents Events { get; set; } = NoTransferEvents.Instance;

    /// <summary>
    /// Gets or sets the <c>If-None-Match</c> lines <c>--etag-compare</c> has added to the transfer's option
    /// group, this transfer's last; <see langword="null" /> without <c>--etag-compare</c> (task BL-619).
    /// </summary>
    internal IReadOnlyList<string>? IfNoneMatchHeaders { get; set; }

    /// <summary>
    /// Gets or sets how setting up the transfer's <c>--etag-compare</c> and <c>--etag-save</c> files ended, when
    /// that was done before a <c>-Z</c> transfer started: a completed task of the failure the transfer ends with,
    /// or of <see langword="null" />; <see langword="null" /> when they are yet to be set up (BL-6143, BL-6144).
    /// </summary>
    internal Task<TransferResult?>? EtagFilesSetUpBeforeStart { get; set; }

    /// <summary>
    /// Gets or sets where the transfer's entry is in the <c>--libcurl</c> file's list of transfers;
    /// <see langword="null" /> without <c>--libcurl</c> (task BL-1177).
    /// </summary>
    internal int? LibcurlTransferIndex { get; set; }

    /// <summary>
    /// Gets or sets what saves an <c>ETag</c> line for <c>--etag-save</c>, which the transfer's
    /// <see cref="EtagSaveStream" /> calls; <see langword="null" /> without <c>--etag-save</c> (task BL-619).
    /// </summary>
    internal Func<byte[], CancellationToken, ValueTask>? SaveEtag { get; set; }

    /// <summary>
    /// Gets or sets the last <c>ETag</c> line, its line feed included, that the attempt's <see cref="EtagSaveStream" />
    /// kept for <c>--etag-save</c>; <see langword="null" /> when none. It is saved only once the transfer has
    /// succeeded (<c>SaveKeptEtagAsync</c>) and dropped at the start of each attempt, so a failed or retried
    /// attempt's ETag never reaches the file, as in curl 8.24.0 (BL-6776).
    /// </summary>
    internal byte[]? KeptEtag { get; set; }

    /// <summary>
    /// Gets or sets the <c>--etag-save</c> pipe or device that setup opened and holds open until the transfer's ETag is
    /// saved, as curl 8.24.0 keeps its <c>etag_save</c> stream open and, not truncating what is not a regular file,
    /// writes to it as it is (BL-6810); <see langword="null" /> for a regular file and standard output.
    /// <c>SaveKeptEtagAsync</c> closes it.
    /// </summary>
    internal Stream? HeldEtagSaveStream { get; set; }
}
