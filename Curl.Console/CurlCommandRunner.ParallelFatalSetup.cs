using Curl.Cli;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

// -Z: the setup failures that abandon the first batch.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The fatal setup failure that ended a <c>-Z</c> run's first batch, once its transfer has met it; one abandoned
    /// with it is reported with its message.
    /// </summary>
    private TransferResult? fatalSetupFailure;

    /// <summary>
    /// The state of the transfer whose <c>-T</c> or <c>-F</c> file could not be opened, or whose
    /// <c>--create-dirs</c> directory could not be made, while a <c>-Z</c> run's first batch was being set up;
    /// <see langword="null" /> while none has. curl 8.22.0 prints <c>%{xfer_id}</c> -1 for it
    /// alone, and each other transfer of the batch keeps its number (measured 2026-11-26, BL-6043; BL-6158).
    /// </summary>
    private RunningTransferState? stateWhoseSetupAbandonedFirstBatch;

    /// <summary>
    /// The transfers of a <c>-Z</c> run's first batch whose <c>-T</c> file and <c>-F</c> form set up, in set-up
    /// order.
    /// </summary>
    private readonly List<(CommandLineOptions Options, UrlTransfer Transfer, RunningTransferState State)> firstBatchSetUps = [];

    /// <summary>Notes every transfer of the first batch in the <c>--libcurl</c> source, in set-up order.</summary>
    /// <returns>A task that completes when they are noted.</returns>
    private async Task NoteFirstBatchInLibcurlSourceAsync()
    {
        foreach ((CommandLineOptions options, UrlTransfer transfer, RunningTransferState state) in firstBatchSetUps)
        {
            await NoteHeldLibcurlTransferAsync(options, transfer, state).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Performs the transfer of a <c>-Z</c> run's first batch that is set up to fail fatally, outside the run's
    /// queue, and leaves its report to the caller: as it ended when it failed fatally, otherwise as any
    /// transfer's end is recorded and reported.
    /// </summary>
    /// <param name="run">The run.</param>
    /// <param name="dispatch">Performs the transfer with the handler for its scheme, after its warning lines.</param>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <param name="state">The transfer's state.</param>
    /// <returns>As <see cref="FatalSetupCandidate.Perform" />.</returns>
    private async Task<(TransferResult? FatalFailure, Func<Task> Report)> PerformFatalSetupCandidateAsync(
        ParallelRun run,
        TransferDispatch dispatch,
        CommandLineOptions options,
        UrlTransfer transfer,
        RunningTransferState state)
    {
        runningTransfer.Value = state;
        // The candidate starts here, so -m and the timings count from here.
        run.Queue.BatchAddedTimestamp = timeProvider.GetTimestamp();
        state.ParallelProgress = run.ProgressMeter?.AddTransfer();
        LogParallelScheduler("started", transfer);
        ((TransferResult Result, string GivenUrl, string TransferUrl) ended, bool cancelledWhileWaiting) =
            await PerformInParallelAsync(run, dispatch, options, transfer, state).ConfigureAwait(false);
        if (IsFatalFailure(ended.Result))
        {
            fatalSetupFailure = ended.Result;
            return (ended.Result, () => EndInParallelAsync(transfer, state, () => ReportAsync(dispatch, options, transfer, state, ended.Result, ended.GivenUrl, ended.TransferUrl)));
        }

        return (null, () => EndInParallelAsync(transfer, state, () => EndParallelTransferAsync(run, dispatch, options, transfer, state, ended, cancelledWhileWaiting)));
    }

    /// <summary>
    /// Finds the failure curl 8.22.0 meets once an <c>rtsp</c> or <c>telnet</c> transfer set up this way has
    /// connected, one of its fatal codes (43 for a <c>Session</c> <c>-H</c> header, 48 for an unknown <c>-t</c>
    /// option), which ends a <c>-Z</c> run (STD-074, BL-5469; BL-6146).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The failure, or <see langword="null" /> when the set-up holds none.</returns>
    private static TransferResult? FatalSetupFailureOf(CommandLineOptions options, UrlTransfer transfer)
    {
        string url = UrlSchemeGuesser.AddScheme(transfer.Url, options.DefaultProtocol);
        return url.StartsWith("rtsp:", StringComparison.OrdinalIgnoreCase)
            ? RtspSessionHeaderFailure(options)
            : url.StartsWith("telnet:", StringComparison.OrdinalIgnoreCase)
                ? options.TelnetOptions.Select(UnknownTelnetOptionFailure).FirstOrDefault(failure => failure is not null)
                : null;
    }

    private static TransferResult? RtspSessionHeaderFailure(CommandLineOptions options) =>
        options.Headers.Any(NamesSessionHeader)
            ? TransferResult.Failure(CurlExitCode.BadFunctionArgument, "Session ID cannot be set as a custom header.")
            : null;

    private static bool NamesSessionHeader(string header)
    {
        int end = header.AsSpan().IndexOfAny(':', ';');
        return end >= 0 && header.AsSpan(0, end).Trim().Equals("Session", StringComparison.OrdinalIgnoreCase);
    }

    private static TransferResult? UnknownTelnetOptionFailure(string option)
    {
        int separator = option.IndexOf('=', StringComparison.Ordinal);
        if (separator < 0 || !System.Text.Ascii.IsValid(option.AsSpan(separator + 1)))
        {
            return null;
        }

        string name = option[..separator];
        string? known = Array.Find(["TTYPE", "XDISPLOC", "NEW_ENV", "WS", "BINARY"], candidate => candidate.Length == System.Text.Encoding.UTF8.GetByteCount(name));
        if (known is null)
        {
            return TransferResult.Failure(CurlExitCode.UnknownOption, $"Unknown telnet option {option}");
        }

        // A known option's value is not judged here: curl 8.22.0 connects with a NEW_ENV without a comma or an
        // over-long TTYPE or XDISPLOC, and fails only if the server's subnegotiation asks for it (STD-183, BL-6017).
        return string.Equals(name, known, StringComparison.OrdinalIgnoreCase)
            ? null
            : TransferResult.Failure(CurlExitCode.UnknownOption, "An unknown option was passed in to libcurl");
    }
}
