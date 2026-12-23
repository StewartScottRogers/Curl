using System.Runtime.CompilerServices;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// The state of one <c>-Z</c> run (ADR-0127): the queue that keeps up to <c>--parallel-max</c>
/// transfers running, the first failure in completion order, which is the run's exit code, the reports of
/// the transfers <c>--fail-early</c> has aborted until all of them have ended, and the reports left for the
/// end of the run. Its members are called holding the run's <see cref="WriteGate" />, or from the one flow
/// that starts the transfers.
/// </summary>
/// <param name="maxRunning">The <c>--parallel-max</c> limit.</param>
/// <param name="maxPerHost">The <c>--parallel-max-host</c> limit; zero for none.</param>
/// <param name="parallelImmediate">Whether <c>--parallel-immediate</c> was given.</param>
/// <param name="timeProvider">The clock the <c>--fail-early</c> abort delay runs on; <see cref="TimeProvider.System" /> when not given.</param>
internal sealed class ParallelRun(int maxRunning, int maxPerHost, bool parallelImmediate, TimeProvider? timeProvider = null)
{
    /// <summary>
    /// The message of a transfer <c>--fail-early</c> aborted because another failed, with exit
    /// <see cref="CurlExitCode.AbortedByCallback" />, as curl 8.21.0 prints it (ADR-0127, rows 11 and 12).
    /// </summary>
    internal const string AbortedMessage = "Transfer aborted due to critical error in another transfer";

    /// <summary>The result every transfer aborted by <c>--fail-early</c> ends with.</summary>
    internal static readonly TransferResult AbortedResult = TransferResult.Failure(CurlExitCode.AbortedByCallback, AbortedMessage);

    /// <summary>Cancelled by the first failure under <c>--fail-early</c>, aborting every running transfer.</summary>
    private readonly CancellationTokenSource abort = new();

    /// <summary>The abort delay's timer on the run's clock, started by the first failure that ends a <c>--fail-early</c> run.</summary>
    private ITimer? abortTimer;

    // Keeps the abort timer's callback, when it runs during or after the run's end, from cancelling the disposed abort,
    // which would end the process (BL-7143). Held while cancelling: a continuation run inline may end the run on the same
    // thread, which Lock allows, and EndAsync holds it only to set the flag, so nothing waits on another thread for it.
    private readonly Lock abortGate = new();

    private bool isAbortDisposed;

    /// <summary>Cancelled at once by the first failure under <c>--fail-early</c>, so no waiting transfer starts.</summary>
    private readonly CancellationTokenSource stopStarts = new();

    /// <summary>The reports left for the end of the run, with the transfer number they are ordered by.</summary>
    private readonly List<(long TransferId, Func<Task> Report)> deferredReports = [];

    /// <summary>The option groups' dispatches, closed once every transfer has ended.</summary>
    private readonly List<TransferDispatch> dispatches = [];

    /// <summary>The queue for a free slot, built on first use so that it can start <see cref="Hosts" />' freed transfers.</summary>
    private ParallelTransferQueue? queue;

    /// <summary>
    /// The transfers of the run's first batch set up so far, held unstarted until the batch is complete:
    /// each one's start, and its report should a later setup of the batch fail (CGR-170, BL-3699).
    /// </summary>
    private readonly List<(Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)> heldTransfers = [];

    /// <summary>
    /// How many more transfers the run's first batch sets up before any starts: curl 8.22.0 sets up
    /// <c>--parallel-max</c> plus one before its first <c>curl_multi_perform</c> (BL-3699 Notes).
    /// </summary>
    private int setupsLeftInFirstBatch = maxRunning + 1;

    /// <summary>How many transfers have come to their start (<see cref="CountStartAndTellWhetherPastParallelMax" />).</summary>
    private int transfersAtStart;

    /// <summary>
    /// Counts a transfer coming to its start and tells whether it comes after the run's first
    /// <c>--parallel-max</c>. Once <c>--fail-early</c> has seen a failure, such a transfer is the one curl 8.22.0
    /// had set up and not yet added to its multi handle, the last it reports (BL-6163).
    /// </summary>
    /// <returns><see langword="true" /> when more than <c>--parallel-max</c> transfers have come to their start.</returns>
    internal bool CountStartAndTellWhetherPastParallelMax() => ++transfersAtStart > maxRunning;

    /// <summary>
    /// Gets the queue the run's transfers wait in for a free slot; before each wait it starts the transfers
    /// <see cref="Hosts" /> freed.
    /// </summary>
    internal ParallelTransferQueue Queue => queue ??= new(maxRunning) { BeforeEachWait = () => Hosts.StartReleased() };

    /// <summary>Gets the queue the run's transfers wait in, holding their slot, for a busy host.</summary>
    internal ParallelHostQueue Hosts { get; } = new(maxPerHost, parallelImmediate);

    /// <summary>
    /// Gets or sets the run's combined progress meter (BL-521), or <see langword="null" /> when the run
    /// shows none.
    /// </summary>
    internal ParallelProgressMeter? ProgressMeter { get; set; }

    /// <summary>
    /// Gets the multi handle the run's transfers perform through (ADR-0628), cleaned up by <see cref="EndAsync" />;
    /// <see langword="null" /> for a run built without one, as the tests of the run alone build it.
    /// </summary>
    internal ParallelTransferMulti? Transfers { get; init; }

    /// <summary>
    /// Gets the token the run's <c>--fail-early</c> abort cancels; a performed transfer is aborted through its own
    /// token (<see cref="AbortOf" />), which follows this one once the transfer is not connecting.
    /// </summary>
    internal CancellationToken AbortToken => abort.Token;

    /// <summary>
    /// How long after the first failure under <c>--fail-early</c> the running transfers are aborted: curl
    /// 8.22.0 checks for the abort about once a second, so a transfer whose response arrives first completes
    /// (CGR-294).
    /// </summary>
    internal static readonly TimeSpan AbortDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Each performed transfer's part in the abort (<see cref="AbortOf" />), until the transfer ends
    /// (<see cref="LeaveAbort" />).
    /// </summary>
    private readonly ConditionalWeakTable<RunningTransferState, ParallelTransferAbort> transferAborts = [];

    /// <summary>
    /// The reports of aborted transfers not yet written (<see cref="HoldAbortedReport" />), with the transfer
    /// number they are ordered by.
    /// </summary>
    private readonly List<(long TransferId, Func<Task> Report)> abortedReports = [];

    /// <summary>Gets a value indicating whether the <c>--fail-early</c> abort has come (<see cref="HasAborted" />).</summary>
    internal bool IsAborted => abort.IsCancellationRequested;

    /// <summary>
    /// Gets a transfer's part in the <c>--fail-early</c> abort, the same one for each of its attempts, whose
    /// token its attempts are cancelled through.
    /// </summary>
    /// <param name="transfer">The transfer's state.</param>
    /// <returns>The transfer's abort.</returns>
    internal ParallelTransferAbort AbortOf(RunningTransferState transfer) =>
        transferAborts.GetValue(transfer, _ => new ParallelTransferAbort(stopStarts.Token, abort.Token, transfer));

    /// <summary>
    /// Tells whether <c>--fail-early</c> has aborted a transfer that is ending: the run is aborted and the
    /// transfer is not ending while still connecting, which curl 8.22.0 reports with its own result (BL-6167),
    /// or the transfer was aborted as it connected (<see cref="HasAbortedAheadOfTheDelay" />).
    /// </summary>
    /// <param name="transfer">The transfer's state.</param>
    /// <returns><see langword="true" /> when it is reported as aborted.</returns>
    internal bool HasAborted(RunningTransferState transfer) =>
        HasAbortedAheadOfTheDelay(transfer) || (IsAborted && !AbortOf(transfer).IsConnecting);

    /// <summary>
    /// Tells whether a transfer that is ending was aborted as it connected, before the run's abort came
    /// (<see cref="ParallelTransferAbort.NoteConnected" />, BL-6182).
    /// </summary>
    /// <param name="transfer">The transfer's state.</param>
    /// <returns><see langword="true" /> when it was.</returns>
    internal bool HasAbortedAheadOfTheDelay(RunningTransferState transfer) =>
        !IsAborted && AbortOf(transfer).Token.IsCancellationRequested;

    /// <summary>Takes an ending transfer out of the abort, so <see cref="WriteAbortedReportsOnceAllHaveEndedAsync" /> no longer waits for it.</summary>
    /// <param name="transfer">The transfer's state.</param>
    internal void LeaveAbort(RunningTransferState transfer) => transferAborts.Remove(transfer);

    /// <summary>
    /// Holds an aborted transfer's report until it is written with those of the transfers aborted beside it.
    /// </summary>
    /// <param name="transferId">The transfer's <c>%{xfer_id}</c>, which orders the reports written together.</param>
    /// <param name="report">Writes the transfer's failure lines and <c>-w</c> output.</param>
    internal void HoldAbortedReport(long transferId, Func<Task> report) => abortedReports.Add((transferId, report));

    /// <summary>
    /// Writes the held aborted reports once the abort has come and every transfer it has reached has ended; a
    /// transfer still connecting is out of its reach. curl 8.22.0 ends the transfers it aborts in one turn of
    /// its loop and reports them there, in the order it added them, ahead of a connecting one that ends later
    /// and of a transfer it never added (measured 2026-11-29, BL-6175, ADR-1519). A transfer aborted as it
    /// connected, before the abort came, is written at once (BL-6182, ADR-1525).
    /// </summary>
    /// <param name="endedAheadOfTheDelay">Whether the transfer just held was aborted before the abort came.</param>
    /// <returns>A task that completes when the reports are written, or at once while they are held.</returns>
    internal Task WriteAbortedReportsOnceAllHaveEndedAsync(bool endedAheadOfTheDelay) =>
        endedAheadOfTheDelay || (IsAborted && transferAborts.All(transfer => transfer.Value.IsConnecting))
            ? WriteAbortedReportsAsync()
            : Task.CompletedTask;

    /// <summary>
    /// Writes the held aborted reports, once the abort has come, ahead of the report of a transfer ending with
    /// its own result. Before the abort they stay held, as curl 8.22.0 has not yet ended those transfers.
    /// </summary>
    /// <returns>A task that completes when the reports are written, or at once before the abort.</returns>
    internal Task WriteAbortedReportsAheadOfOwnResultAsync() => IsAborted ? WriteAbortedReportsAsync() : Task.CompletedTask;

    /// <summary>Writes the held aborted reports in command-line order.</summary>
    /// <returns>A task that completes when they are written.</returns>
    private async Task WriteAbortedReportsAsync()
    {
        (long TransferId, Func<Task> Report)[] held = [.. abortedReports.OrderBy(aborted => aborted.TransferId)];
        abortedReports.Clear();
        await WriteInTurnAsync(held.Select(aborted => aborted.Report)).ConfigureAwait(false);
    }

    /// <summary>Gets a value indicating whether <c>--fail-early</c> has seen its first failure, so no transfer starts.</summary>
    internal bool HasFailedEarly => stopStarts.IsCancellationRequested;

    /// <summary>Gets the token that ends a wait to start, cancelled at the first failure under <c>--fail-early</c>.</summary>
    internal CancellationToken StopStartsToken => stopStarts.Token;

    /// <summary>
    /// Gets a value indicating whether a result that ends the run without <c>--fail-early</c>, such as
    /// a <c>-D</c> file that cannot be opened or a bad glob, has stopped any further transfer starting.
    /// </summary>
    internal bool HasEnded { get; private set; }

    /// <summary>Gets the first failure, in completion order; <see langword="null" /> while none has failed.</summary>
    internal TransferResult? FirstFailure { get; private set; }

    /// <summary>
    /// Gets the last failure to set a transfer up (a bad glob, a <c>-T</c> file that cannot be opened),
    /// whose code is the run's whatever failed before it, as in curl 8.22.0 (BL-3699 Notes);
    /// <see langword="null" /> while none has.
    /// </summary>
    internal TransferResult? SetupFailure { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the run is still setting up its first batch, whose transfers are
    /// held unstarted (<see cref="HoldInFirstBatch" />).
    /// </summary>
    internal bool HoldsFirstBatch => setupsLeftInFirstBatch > 0;

    /// <summary>
    /// Gets the run's exit code: the last setup failure's, else the first failure's, in completion order,
    /// or <see cref="CurlExitCode.Ok" /> when none failed (ADR-0127, decision 3; BL-3699).
    /// </summary>
    internal CurlExitCode ExitCode => (SetupFailure ?? FirstFailure)?.ExitCode ?? CurlExitCode.Ok;

    /// <summary>
    /// Holds a transfer of the first batch unstarted until <see cref="StartHeldAsync" /> or
    /// <see cref="AbandonFirstBatchAsync" />.
    /// </summary>
    /// <param name="start">Starts the transfer; <see langword="true" /> when the run has ended.</param>
    /// <param name="abandon">Reports the transfer with the setup failure that abandoned the batch.</param>
    /// <returns><see langword="true" /> when the batch is now complete.</returns>
    internal bool HoldInFirstBatch(Func<Task<bool>> start, Func<TransferResult, Task> abandon)
    {
        heldTransfers.Add((start, abandon));
        return --setupsLeftInFirstBatch == 0;
    }

    /// <summary>The starts of the held transfers noted to fail at once (<see cref="NoteLastHeldFailsAtOnce" />).</summary>
    private readonly HashSet<Func<Task<bool>>> startsThatFailAtOnce = [];

    /// <summary>
    /// Notes that the last transfer held in the first batch fails as soon as it is performed, in an option group
    /// with <c>--fail-early</c>.
    /// </summary>
    internal void NoteLastHeldFailsAtOnce() => startsThatFailAtOnce.Add(heldTransfers[^1].Start);

    /// <summary>
    /// Holds the meter back until the first batch has been started, so the failure lines of the transfers with no URL
    /// come before it, as in curl 8.22.0 (BL-6183).
    /// </summary>
    internal void HoldMeterUntilFirstBatchStarted()
    {
        if (ProgressMeter is { } meter)
        {
            meter.IsHeldUntilRunLoop = true;
        }
    }

    /// <summary>Lets the meter draw again once the run ends (<see cref="HoldMeterUntilFirstBatchStarted" />).</summary>
    /// <param name="meter">The run's meter, or <see langword="null" /> when it draws none.</param>
    private static void ReleaseMeterHold(ParallelProgressMeter? meter)
    {
        if (meter is not null)
        {
            meter.IsHeldUntilRunLoop = false;
        }
    }

    /// <summary>
    /// Gives the held transfers in the order to start them: those that fail at once under <c>--fail-early</c>
    /// first, when the whole batch is within <c>--parallel-max</c>, otherwise as set up. curl 8.22.0 adds every
    /// such transfer before it performs any, so the failure comes while the others are still connecting and they
    /// send no request (measured 2026-11-29, BL-6182, ADR-1525). Curl's start may run a loopback connect and send
    /// the request before it returns, so the failure has to be recorded first.
    /// </summary>
    /// <param name="held">The held transfers, in set-up order.</param>
    /// <returns>Them in start order.</returns>
    private (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] InStartOrder(
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held) =>
        held.Length > maxRunning
            ? held
            : [.. held.OrderByDescending(transfer => startsThatFailAtOnce.Contains(transfer.Start))];

    /// <summary>
    /// Ends the first batch and starts its held transfers in order, but for those that fail at once
    /// (<see cref="InStartOrder" />); once one finds the run ended, every later one finds it ended too and starts
    /// nothing, as <see cref="HasEnded" /> never clears.
    /// </summary>
    /// <returns><see langword="true" /> when the run has ended.</returns>
    internal async Task<bool> StartHeldAsync()
    {
        bool hasEnded = await StartHeldBeforeRunLoopAsync().ConfigureAwait(false);
        if (ProgressMeter is { IsHeldUntilRunLoop: true } meter)
        {
            meter.DrawFromRunLoop();
        }

        return hasEnded;
    }

    /// <summary>Starts the held transfers as <see cref="StartHeldAsync" /> says, while the meter is held back.</summary>
    /// <returns><see langword="true" /> when the run has ended.</returns>
    private async Task<bool> StartHeldBeforeRunLoopAsync()
    {
        setupsLeftInFirstBatch = 0;
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held = [.. heldTransfers];
        heldTransfers.Clear();
        FatalSetupCandidate? candidate = fatalSetupCandidate;
        fatalSetupCandidate = null;
        return candidate is null
            ? await StartInOrderAsync(InStartOrder(held)).ConfigureAwait(false)
            : await StartHeldAroundFatalCandidateAsync(held, candidate).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts held transfers in order, ending the first batch at a <c>telnet</c> session that fails fatally
    /// (<see cref="FatalSessionFailure" />).
    /// </summary>
    /// <param name="held">The held transfers to start.</param>
    /// <returns><see langword="true" /> when the run has ended.</returns>
    private async Task<bool> StartInOrderAsync((Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held)
    {
        bool hasEnded = false;
        for (int index = 0; index < held.Length; index++)
        {
            hasEnded = await held[index].Start().ConfigureAwait(false);
            if (FatalSessionFailure is { } fatalSession)
            {
                await EndFirstBatchBehindFatalSessionAsync(held[(index + 1)..], maxRunning - index - 1, fatalSession).ConfigureAwait(false);
                return true;
            }
        }

        return hasEnded;
    }

    /// <summary>
    /// Gets the fatal failure a <c>telnet</c> session ended with, after which every other transfer is reported
    /// as aborted (BL-6035, ADR-1444); <see langword="null" /> while none has.
    /// </summary>
    internal TransferResult? FatalSessionFailure { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the one transfer waiting behind a fatally failed <c>telnet</c> session is
    /// being started although <see cref="HasFailedEarly" />.
    /// </summary>
    internal bool IsStartingBehindFatalSession { get; private set; }

    /// <summary>Gets the token that ends a transfer's wait for its host: <see cref="StopStartsToken" />, or
    /// <see cref="AbortToken" /> while <see cref="IsStartingBehindFatalSession" />.</summary>
    internal CancellationToken HostWaitToken => IsStartingBehindFatalSession ? AbortToken : StopStartsToken;

    /// <summary>Records that a <c>telnet</c> session ended with a fatal failure (<see cref="FatalSessionFailure" />).</summary>
    /// <param name="failure">The session's failure.</param>
    internal void NoteFatalSessionFailure(TransferResult failure) => FatalSessionFailure = failure;

    /// <summary>
    /// Ends the run at a <c>telnet</c> session of the first batch that failed fatally, as curl 8.22.0 does: a lone
    /// transfer waiting within <c>--parallel-max</c> is started and reported as aborted once it ends, two or more
    /// are reported as aborted without starting, and those past the limit are reported with the session's
    /// failure (BL-6035, ADR-1444).
    /// </summary>
    /// <param name="waiting">The held transfers behind the session.</param>
    /// <param name="placesWithinMax">How many of them curl would have had running beside the session; negative
    /// when the session was itself past the limit.</param>
    /// <param name="failure">The session's failure.</param>
    /// <returns>A task that completes when they are reported.</returns>
    private async Task EndFirstBatchBehindFatalSessionAsync(
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] waiting,
        int placesWithinMax,
        TransferResult failure)
    {
        int withinMax = Math.Clamp(placesWithinMax, 0, waiting.Length);
        if (withinMax == 1)
        {
            IsStartingBehindFatalSession = true;
            await waiting[0].Start().ConfigureAwait(false);
            await Queue.WhenAllEndedAsync().ConfigureAwait(false);
        }
        else
        {
            await AbandonEachAsync(waiting[..withinMax], AbortedResult).ConfigureAwait(false);
        }

        await AbandonEachAsync(waiting[withinMax..], failure).ConfigureAwait(false);
        HasEnded = true;
    }

    private static async Task AbandonEachAsync(
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held,
        TransferResult result)
    {
        foreach ((_, Func<TransferResult, Task> abandon) in held)
        {
            await abandon(result).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Ends the run at a setup failure in its first batch, as curl 8.22.0 abandons the batch: no held
    /// transfer starts, and each is reported, in command-line order, with the failure's code
    /// (CGR-170, BL-3699).
    /// </summary>
    /// <param name="failure">The setup failure.</param>
    /// <returns>A task that completes when the held transfers are reported.</returns>
    /// <param name="startsOthersWhenExtraFails">Whether, when the failing transfer is the batch's extra one (past
    /// <c>--parallel-max</c>), the others start and only it is reported, as curl 8.22.0 has started them by then
    /// (STD-169, BL-5817).</param>
    internal async Task AbandonFirstBatchAsync(TransferResult failure, bool startsOthersWhenExtraFails = false)
    {
        setupsLeftInFirstBatch = 0;
        if (startsOthersWhenExtraFails && heldTransfers.Count - 1 >= maxRunning)
        {
            (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held = [.. heldTransfers];
            heldTransfers.Clear();
            foreach ((Func<Task<bool>> start, _) in held[..maxRunning])
            {
                await start().ConfigureAwait(false);
            }

            RecordSetupFailure(failure, endsTheRun: true);
            await held[^1].Abandon(failure).ConfigureAwait(false);
            return;
        }

        RecordSetupFailure(failure, endsTheRun: true);
        await AbandonEachAsync([.. heldTransfers], failure).ConfigureAwait(false);
        heldTransfers.Clear();
    }

    /// <summary>
    /// Records that the first batch's last-held transfer is set up to fail fatally (exit 43 or 48) once it connects,
    /// the first such transfer only; <see cref="StartHeldAsync" /> performs it before it starts the others.
    /// </summary>
    /// <param name="candidate">How to perform that transfer, the last one held.</param>
    internal void NoteFatalSetupCandidateAsLastHeld(FatalSetupCandidate candidate)
    {
        if (fatalSetupCandidate is null)
        {
            fatalSetupCandidate = candidate;
            fatalSetupCandidateIndex = heldTransfers.Count - 1;
        }
    }

    /// <summary>
    /// Starts a first batch holding a transfer set up to fail fatally. curl 8.22.0 meets that failure only once the
    /// transfer has connected, so the transfer is performed first. When it fails fatally the run ends: it is reported
    /// first with its own message and every other held transfer as aborted by a critical error in another transfer
    /// (STD-074, BL-5469). When it ends any other way, as when its connection is refused (exit 7), the others start
    /// and it is reported in its place among them (BL-6146).
    /// </summary>
    /// <param name="held">The batch's transfers, in set-up order.</param>
    /// <param name="candidate">The transfer set up to fail fatally.</param>
    /// <returns><see langword="true" /> when the run has ended.</returns>
    private async Task<bool> StartHeldAroundFatalCandidateAsync(
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] held,
        FatalSetupCandidate candidate)
    {
        // The batch holds --parallel-max transfers and one more. When the candidate is that extra one, the others
        // have started by then and run on whatever it does (STD-183, BL-5851).
        await candidate.NoteBatchSetUp().ConfigureAwait(false);
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] before = held[..fatalSetupCandidateIndex];
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] after = held[(fatalSetupCandidateIndex + 1)..];
        bool hasEnded = false;
        if (fatalSetupCandidateIndex >= maxRunning)
        {
            hasEnded = await StartInOrderAsync(before).ConfigureAwait(false);
            before = [];
        }

        await Queue.WaitForFreeSlotAsync().ConfigureAwait(false);
        (TransferResult? fatalFailure, Func<Task> report) = await candidate.Perform().ConfigureAwait(false);
        if (fatalFailure is null)
        {
            hasEnded |= await StartInOrderAsync(before).ConfigureAwait(false);
            await Queue.WhenAllEndedAsync().ConfigureAwait(false);
            await report().ConfigureAwait(false);
            return await StartInOrderAsync(after).ConfigureAwait(false) || hasEnded;
        }

        RecordSetupFailure(fatalFailure, endsTheRun: true);
        FirstFailure ??= fatalFailure;
        await report().ConfigureAwait(false);
        await AbandonBesideFatalCandidateAsync([.. before, .. after], fatalFailure).ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Reports the transfers not started beside a transfer that failed fatally: those within <c>--parallel-max</c>
    /// as aborted, the one past it with the failure.
    /// </summary>
    /// <param name="unstarted">The held transfers other than the failing one, in set-up order.</param>
    /// <param name="failure">The fatal failure.</param>
    /// <returns>A task that completes when they are reported.</returns>
    private async Task AbandonBesideFatalCandidateAsync(
        (Func<Task<bool>> Start, Func<TransferResult, Task> Abandon)[] unstarted,
        TransferResult failure)
    {
        // A failing transfer past --parallel-max leaves nothing unstarted, so here it holds one of the places.
        int withinMax = Math.Min(unstarted.Length, maxRunning - 1);
        await AbandonEachAsync(unstarted[..withinMax], AbortedResult).ConfigureAwait(false);
        await AbandonEachAsync(unstarted[withinMax..], failure).ConfigureAwait(false);
    }

    private FatalSetupCandidate? fatalSetupCandidate;

    private int fatalSetupCandidateIndex;

    /// <summary>
    /// Records a failure to set a transfer up, whose code becomes the run's (<see cref="SetupFailure" />).
    /// </summary>
    /// <param name="failure">The setup failure.</param>
    /// <param name="endsTheRun">Whether it stops any further transfer starting.</param>
    internal void RecordSetupFailure(TransferResult failure, bool endsTheRun)
    {
        SetupFailure = failure;
        HasEnded |= endsTheRun;
    }

    /// <summary>
    /// Records how a transfer ended: a failure becomes the first failure unless one came before it, and
    /// a result that ends the run aborts it under <c>--fail-early</c> and otherwise stops further starts.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <param name="endsTheRun">Whether the result ends the run.</param>
    /// <param name="failEarly">Whether <c>--fail-early</c> was given.</param>
    internal void RecordEnd(TransferResult result, bool endsTheRun, bool failEarly)
    {
        if (!result.IsSuccess)
        {
            FirstFailure ??= result;
        }

        if (!endsTheRun)
        {
            return;
        }

        if (failEarly)
        {
            FailEarly();
        }
        else
        {
            HasEnded = true;
        }
    }

    /// <summary>
    /// Stops further starts at once and starts the <see cref="AbortDelay" /> on the runs clock, on the first
    /// failure that ends a <c>--fail-early</c> run only, so a later failure does not move the abort.
    /// </summary>
    private void FailEarly()
    {
        if (HasFailedEarly)
        {
            return;
        }

        stopStarts.Cancel();
        abortTimer = (timeProvider ?? TimeProvider.System).CreateTimer(_ => AbortUnlessEnded(), null, AbortDelay, Timeout.InfiniteTimeSpan);
    }

    /// <summary>
    /// Leaves a transfer's report for <see cref="EndAsync" />, which writes the deferred reports in
    /// command-line order.
    /// </summary>
    /// <param name="transferId">The transfer's <c>%{xfer_id}</c>, which orders the reports.</param>
    /// <param name="report">Writes the transfer's failure lines and <c>-w</c> output.</param>
    internal void DeferReport(long transferId, Func<Task> report)
    {
        lock (deferredReports)
        {
            deferredReports.Add((transferId, report));
        }
    }

    /// <summary>
    /// Waits until fewer than <c>--parallel-max</c> transfers are running; when none is free, the runner
    /// has started every transfer it can for now, and the meter draws when due, as curl's loop does
    /// once it has added what it can.
    /// </summary>
    /// <returns>A task that completes when a transfer may start.</returns>
    internal Task WaitForFreeSlotAsync()
    {
        if (!Queue.HasFreeSlot)
        {
            ProgressMeter?.DrawIfDue();
        }

        return Queue.WaitForFreeSlotAsync();
    }

    /// <summary>Keeps an option group's dispatch open until <see cref="EndAsync" />.</summary>
    /// <param name="dispatch">The dispatch.</param>
    internal void CloseAtEnd(TransferDispatch dispatch) => dispatches.Add(dispatch);

    /// <summary>
    /// Waits for every started transfer to end, writes any aborted reports still held, then the deferred
    /// reports, each in command-line order, and the meter's final line, then cleans up the multi handle and
    /// closes the option groups' dispatches. Every transfer has been
    /// started when it is called, so the meter first draws when due. A run that started no transfer,
    /// one a bad glob or a refused <c>-T</c> upload ended first, draws no meter at all, as curl 8.21.0
    /// draws none (measured 2026-10-07, BL-1683).
    /// </summary>
    /// <returns>A task that completes when the run has ended.</returns>
    /// <remarks>
    /// A transfer that faulted, which no handler failure does, ends the run with its exception at
    /// once, as it does without <c>-Z</c>; the meter stops without a final line, and the dispatches
    /// are left to the process's exit.
    /// </remarks>
    internal async Task EndAsync()
    {
        using ParallelProgressMeter? ownedMeter = ProgressMeter;
        ReleaseMeterHold(ownedMeter);

        ParallelProgressMeter? meter = Queue.HasStartedAny ? ownedMeter : null;
        meter?.DrawIfDue();
        await Queue.WhenAllEndedAsync().ConfigureAwait(false);
        await WriteHeldAndDeferredReportsAsync().ConfigureAwait(false);
        meter?.DrawFinal();
        if (Transfers is { } transfers)
        {
            await transfers.DisposeAsync().ConfigureAwait(false);
        }

        await CloseDispatchesAsync().ConfigureAwait(false);
        lock (abortGate)
        {
            isAbortDisposed = true;
        }

        abortTimer?.Dispose();
        abort.Dispose();
    }

    /// <summary>Cancels the run's <c>--fail-early</c> abort unless <see cref="EndAsync" /> has already disposed it.</summary>
    private void AbortUnlessEnded()
    {
        lock (abortGate)
        {
            if (!isAbortDisposed)
            {
                abort.Cancel();
            }
        }
    }

    /// <summary>Writes the aborted reports still held, then the deferred ones, each in command-line order.</summary>
    /// <returns>A task that completes when every report is written.</returns>
    private async Task WriteHeldAndDeferredReportsAsync()
    {
        await WriteAbortedReportsAsync().ConfigureAwait(false);
        await WriteInTurnAsync(deferredReports.OrderBy(deferred => deferred.TransferId).Select(deferred => deferred.Report))
            .ConfigureAwait(false);
    }

    /// <summary>Writes reports one after another, in the order given.</summary>
    /// <param name="reports">The reports.</param>
    /// <returns>A task that completes when every report is written.</returns>
    private static async Task WriteInTurnAsync(IEnumerable<Func<Task>> reports)
    {
        foreach (Func<Task> report in reports)
        {
            await report().ConfigureAwait(false);
        }
    }

    /// <summary>Closes the option groups' dispatches.</summary>
    /// <returns>A task that completes when every dispatch is closed.</returns>
    private async Task CloseDispatchesAsync()
    {
        foreach (TransferDispatch dispatch in dispatches)
        {
            await dispatch.DisposeAsync().ConfigureAwait(false);
        }
    }
}
