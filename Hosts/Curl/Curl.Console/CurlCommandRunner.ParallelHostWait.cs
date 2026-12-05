using System.Globalization;
using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z with --parallel-max-host: waiting for a free host, within --max-time.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// Performs one transfer of a <c>-Z</c> run once its host is free (<see cref="ParallelHostQueue" />:
    /// <c>--parallel-max-host</c> and <c>--parallel-immediate</c>), counting it at the host until it ends. One with a
    /// malformed <c>--resolve</c> entry neither waits for the host nor counts there, as curl 8.22.0 fails it before it
    /// looks for a connection; its end still frees the transfers waiting for a host's first to end (BL-6040,
    /// measured with <c>Record-CurlExchange.ps1</c> on 2026-11-26).
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="abortToken">Ends the wait for the host when <c>--fail-early</c> sees its first failure.</param>
    /// <returns>The transfer's result and URLs, as <see cref="TransferUrlAsync" /> gives them.</returns>
    private async Task<(TransferResult Result, string GivenUrl, string TransferUrl)> TransferOnceHostIsFreeAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        CancellationToken abortToken)
    {
        string url = UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol);
        bool failsBeforeItsHost = ResolveParseErrorOf(options) is not null;
        if (!failsBeforeItsHost && await WaitForHostWithinMaxTimeAsync(run, options, url, abortToken).ConfigureAwait(false) is { } timedOut)
        {
            return (timedOut, transfer.Url, url);
        }

        // AF-0851: curl opens the --mptcp socket inside its blocking connect step, as it binds --interface, so a refused
        // socket prints its curl: (7) line before the meter draws.
        Running.ParallelProgress?.MarkLive(bindsInterface: options.Interface is not null || options.MultipathTcp);
        bool connectionStayedOpen = false;
        bool failed = false;
        ParallelHostSlot? slot = failsBeforeItsHost
            ? null
            : new ParallelHostSlot(run.Hosts, url, options.HttpVersion == RequestedHttpVersion.Http2PriorKnowledge, abortToken);
        Running.HostSlot = slot;
        try
        {
            var ended = await TransferUrlAsync(dispatch, options, transfer).ConfigureAwait(false);
            connectionStayedOpen = ParallelHostQueue.ConnectionStayedOpen(ended.Result);
            failed = !ended.Result.IsSuccess;
            return ended;
        }
        finally
        {
            LeaveHost(run.Hosts, slot, connectionStayedOpen, failed);
        }
    }

    /// <summary>Tells the <c>-Z</c> host queue that a transfer has ended, whether or not it ever counted at its host.</summary>
    /// <param name="hosts">The run's host queue.</param>
    /// <param name="slot">The transfer's place at its host, or <see langword="null" /> when it never waited for or counted at its host.</param>
    /// <param name="connectionStayedOpen">Whether its connection was kept for reuse.</param>
    /// <param name="failed">Whether the transfer failed.</param>
    private static void LeaveHost(ParallelHostQueue hosts, ParallelHostSlot? slot, bool connectionStayedOpen, bool failed)
    {
        if (slot is null)
        {
            hosts.EndWithoutHost();
        }
        else
        {
            slot.Leave(connectionStayedOpen, failed);
        }
    }

    /// <summary>
    /// Waits for the host of a <c>-Z</c> transfer (<see cref="ParallelHostQueue.WaitForHostAsync(string, bool, CancellationToken)" />)
    /// with its positive <c>-m</c> running, as curl 8.22.0's runs from the moment the transfer is added: a
    /// transfer still waiting for the host's first connection when <c>-m</c> passes ends with exit 28 and
    /// <c>Operation timed out after N milliseconds with 0 bytes received</c>, having opened no connection
    /// (CGR-109, BL-3638). The wait's own timer runs a whole <c>-m</c> from when the wait began, after the
    /// host's first transfer started its <c>-m</c>, so that one ends first, as in curl; a transfer the host
    /// frees once <c>-m</c> has passed since its batch was added (<see cref="ParallelTransferQueue.BatchAddedTimestamp" />)
    /// leaves the host and times out instead of connecting.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="url">The transfer's URL, with its scheme.</param>
    /// <param name="abortToken">Ends the wait when <c>--fail-early</c> aborts the run.</param>
    /// <returns>The timed-out result, or <see langword="null" /> once the transfer may start.</returns>
    private async Task<TransferResult?> WaitForHostWithinMaxTimeAsync(
        ParallelRun run,
        CommandLineOptions options,
        string url,
        CancellationToken abortToken)
    {
        bool speaksHttp2FromTheStart = options.HttpVersion == RequestedHttpVersion.Http2PriorKnowledge;
        if (options.MaxTime is not { } maxTime || maxTime <= TimeSpan.Zero)
        {
            await run.Hosts.WaitForHostAsync(url, speaksHttp2FromTheStart, abortToken).ConfigureAwait(false);
            return null;
        }

        // Read before the first await: the transfer was added in the batch the queue last began.
        long added = run.Queue.BatchAddedTimestamp;
        using CancellationTokenSource maxTimePassed = new(EasyOptionsFromCommandLine.AtMostLongestTimerWait(maxTime), timeProvider);
        using CancellationTokenSource waitEnds = CancellationTokenSource.CreateLinkedTokenSource(abortToken, maxTimePassed.Token);
        try
        {
            await run.Hosts.WaitForHostAsync(url, speaksHttp2FromTheStart, waitEnds.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!abortToken.IsCancellationRequested)
        {
            return WaitForHostTimedOut(added);
        }

        if (timeProvider.GetElapsedTime(added) < maxTime)
        {
            return null;
        }

        run.Hosts.Leave(url);
        return WaitForHostTimedOut(added);
    }

    /// <summary>
    /// The exit 28 result of a <c>-Z</c> transfer whose <c>-m</c> passed while it waited for its host.
    /// </summary>
    /// <param name="added">The timestamp at which the transfer was added.</param>
    /// <returns>curl 8.22.0's <c>Operation timed out after N milliseconds with 0 bytes received</c>.</returns>
    private TransferResult WaitForHostTimedOut(long added)
    {
        long milliseconds = (long)timeProvider.GetElapsedTime(added).TotalMilliseconds;
        return TransferResult.Failure(
            CurlExitCode.OperationTimedOut,
            string.Create(CultureInfo.InvariantCulture, $"Operation timed out after {milliseconds} milliseconds with 0 bytes received"));
    }
}
