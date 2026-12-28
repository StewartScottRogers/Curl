using Curl.Cli;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Where one run's <c>-v</c>, <c>--trace</c> and <c>--trace-ascii</c> output goes: the
/// <see cref="ITransferEvents" /> every transfer of the run reports to, and the trace file it
/// writes, which this owns and closes when disposed.
/// </summary>
/// <param name="events">The sink every transfer of the run reports to.</param>
/// <param name="ownedTraceFile">The run's trace file stream, or <see langword="null" /> when the run names no trace file.</param>
/// <param name="traceIds">The <c>--trace-ids</c> marker <paramref name="events" /> writes, or <see langword="null" /> without <c>--trace-ids</c>.</param>
/// <remarks>
/// As curl 8.21.0 does (measured 2026-09-27, BL-242 Notes): <c>-v</c> writes to standard error;
/// a <c>--trace</c> or <c>--trace-ascii</c> file is opened once per run, truncated, at the first
/// trace event (<see cref="TraceFileOpenedOnFirstWriteStream" />; at once when it is also a <c>-T</c>
/// file), and every transfer's dump goes into it; <c>-</c> names standard output and <c>%</c>
/// standard error; a file that cannot be opened sends the dump to standard error, with no warning.
/// Each is in text mode on Windows, so every line ends CR LF there, except standard output once a transfer has
/// switched it to binary mode (BL-546).
/// </remarks>
internal sealed class TransferEventOutput(ITransferEvents events, Stream? ownedTraceFile, TraceIdsPrefix? traceIds) : IAsyncDisposable
{
    /// <summary>The <c>--trace</c> file name that means standard output.</summary>
    internal const string StandardOutputTraceFile = "-";

    /// <summary>The <c>--trace</c> file name that means standard error.</summary>
    internal const string StandardErrorTraceFile = "%";

    /// <summary>
    /// The output of a run with no <c>-v</c>, <c>--trace</c> or <c>--trace-ascii</c>: events go nowhere.
    /// </summary>
    internal static readonly TransferEventOutput None = new(NoTransferEvents.Instance, null, null);

    /// <summary>
    /// Gets the sink every transfer of the run reports to; <see cref="NoTransferEvents.Instance" />
    /// when nothing is shown.
    /// </summary>
    internal ITransferEvents Events { get; } = events;

    /// <summary>
    /// The sink one transfer reports to: <see cref="Events" />, whose lines under <c>--trace-ids</c>
    /// carry the transfer's <c>[&lt;xfer&gt;-&lt;conn&gt;] </c> marker (<see cref="TraceIdsTransferEvents" />).
    /// </summary>
    /// <param name="transferId">Read at each event: the transfer's <c>%{xfer_id}</c>, which each <c>--retry</c> attempt takes anew.</param>
    /// <param name="connectionId">
    /// Read at each event: the transfer's <c>%{conn_id}</c>, or <see langword="null" /> while it has no connection.
    /// </param>
    /// <returns>The sink.</returns>
    internal ITransferEvents EventsFor(Func<long> transferId, Func<long?> connectionId) =>
        traceIds is null ? Events : new TraceIdsTransferEvents(Events, traceIds, transferId, connectionId);

    /// <summary>
    /// Opens the output <paramref name="options" /> ask for.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="fileSystem">Opens the trace file, at the first trace event.</param>
    /// <param name="standardOutput">Where a <c>--trace -</c> dump goes.</param>
    /// <param name="standardError">Where <c>-v</c> lines, a <c>--trace %</c> dump and a dump whose file cannot be opened go.</param>
    /// <param name="runsOnWindows">Whether each line feed is written as CR LF, as curl's text-mode streams do on Windows.</param>
    /// <param name="standardOutputIsTerminal">
    /// Whether standard output is a terminal, where curl's <c>-v</c> shows no <c>[N bytes data]</c> lines.
    /// </param>
    /// <param name="timeProvider">The clock a <c>--trace-time</c> stamp on a <c>-v</c> line or a dump reads.</param>
    /// <param name="standardOutputIsBinary">
    /// Tells, at each write of a <c>--trace -</c> dump on Windows, whether a transfer has switched
    /// standard output to binary mode, where its line feeds stay bare (<see cref="TextModeUntilBinaryStream" />).
    /// </param>
    /// <param name="standardErrorIsStandardOutput">Whether <c>--stderr -</c> makes <paramref name="standardError" /> standard output, so <c>-v</c> lines follow its text or binary mode (BL-5040).</param>
    /// <returns>The output, which also writes each reported warning to <paramref name="standardError" /> unless <c>-s</c> is given (BL-3986); <see cref="None" /> with <c>-s</c> and no trace option.</returns>
    internal static Task<TransferEventOutput> OpenAsync(
        CommandLineOptions options,
        IFileSystem fileSystem,
        Stream standardOutput,
        Stream standardError,
        bool runsOnWindows,
        bool standardOutputIsTerminal,
        TimeProvider timeProvider,
        Func<bool> standardOutputIsBinary,
        bool standardErrorIsStandardOutput = false)
    {
        TransferEventOutput traceOutput = OpenTraceOutput(
            options, fileSystem, standardOutput, standardError, runsOnWindows, standardOutputIsTerminal, timeProvider, standardOutputIsBinary, standardErrorIsStandardOutput);
        return Task.FromResult(options.Silent ? traceOutput : traceOutput.WritingWarningsTo(TextMode(standardError, runsOnWindows)));
    }

    /// <summary>
    /// Opens the <c>-v</c>, <c>--trace</c> or <c>--trace-ascii</c> output <paramref name="options" /> ask for, for <see cref="OpenAsync" />.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="fileSystem">Opens the trace file.</param>
    /// <param name="standardOutput">Where a <c>--trace -</c> dump goes.</param>
    /// <param name="standardError">Where <c>-v</c> lines, a <c>--trace %</c> dump and a dump whose file cannot be opened go.</param>
    /// <param name="runsOnWindows">Whether each line feed is written as CR LF.</param>
    /// <param name="standardOutputIsTerminal">Whether standard output is a terminal.</param>
    /// <param name="timeProvider">The clock a <c>--trace-time</c> stamp reads.</param>
    /// <param name="standardOutputIsBinary">Tells whether a transfer has switched standard output to binary mode.</param>
    /// <param name="standardErrorIsStandardOutput">Whether <c>--stderr -</c> makes standard error standard output.</param>
    /// <returns>The output; <see cref="None" /> when no trace option is in effect.</returns>
    private static TransferEventOutput OpenTraceOutput(
        CommandLineOptions options,
        IFileSystem fileSystem,
        Stream standardOutput,
        Stream standardError,
        bool runsOnWindows,
        bool standardOutputIsTerminal,
        TimeProvider timeProvider,
        Func<bool> standardOutputIsBinary,
        bool standardErrorIsStandardOutput)
    {
        if (options.Trace == TraceKind.None)
        {
            return None;
        }

        TraceIdsPrefix? traceIds = options.TraceIds ? new TraceIdsPrefix() : null;
        if (options.Trace == TraceKind.Verbose)
        {
            return new TransferEventOutput(
                new VerboseTransferEventWriter(
                    runsOnWindows && standardErrorIsStandardOutput
                        ? new TextModeUntilBinaryStream(standardError, standardOutputIsBinary)
                        : TextMode(standardError, runsOnWindows),
                    !standardOutputIsTerminal,
                    options.TraceTime,
                    timeProvider,
                    PlatformTlsBackend.ForProcess,
                    traceIds)
                {
                    EchoesCertificateInfo = options.WriteOut is not null,
                },
                null,
                traceIds);
        }

        return OpenTraceDump(options, fileSystem, standardOutput, standardError, runsOnWindows, timeProvider, standardOutputIsBinary, traceIds);
    }

    /// <summary>
    /// Opens the <c>--trace</c> or <c>--trace-ascii</c> dump <paramref name="options" /> ask for, for <see cref="OpenAsync" />.
    /// </summary>
    /// <param name="options">The accepted command line, with a trace dump selected.</param>
    /// <param name="fileSystem">Opens the trace file.</param>
    /// <param name="standardOutput">Where a <c>--trace -</c> dump goes.</param>
    /// <param name="standardError">Where a <c>--trace %</c> dump and a dump whose file cannot be opened go.</param>
    /// <param name="runsOnWindows">Whether each line feed is written as CR LF.</param>
    /// <param name="timeProvider">The clock a <c>--trace-time</c> stamp reads.</param>
    /// <param name="standardOutputIsBinary">Tells whether a transfer has switched standard output to binary mode.</param>
    /// <param name="traceIds">The <c>--trace-ids</c> marker, or <see langword="null" /> for none.</param>
    /// <returns>The output.</returns>
    private static TransferEventOutput OpenTraceDump(
        CommandLineOptions options,
        IFileSystem fileSystem,
        Stream standardOutput,
        Stream standardError,
        bool runsOnWindows,
        TimeProvider timeProvider,
        Func<bool> standardOutputIsBinary,
        TraceIdsPrefix? traceIds)
    {
        (Stream target, Stream? ownedFile) = TraceTarget(options.TraceFile!, options.UploadFiles, fileSystem, standardOutput, standardError);
        TraceDumpFormat format = options.Trace == TraceKind.HexDump ? TraceDumpFormat.HexAndText : TraceDumpFormat.TextOnly;

        Stream textModeTarget = runsOnWindows && ReferenceEquals(target, standardOutput)
            ? new TextModeUntilBinaryStream(standardOutput, standardOutputIsBinary)
            : TextMode(target, runsOnWindows);

        // curl ignores a failed write of its trace stream, standard output's included: the body write
        // that follows then fails with exit 23 instead of the dump ending the transfer (BL-5108).
        if (ReferenceEquals(target, standardOutput))
        {
            textModeTarget = new WriteFailureIgnoringStream(textModeTarget);
        }

        return new TransferEventOutput(
            new TraceTransferEventWriter(textModeTarget, format, options.TraceTime, timeProvider, PlatformTlsBackend.ForProcess, traceIds)
            {
                EchoesCertificateInfo = options.WriteOut is not null,
            },
            ownedFile,
            traceIds);
    }

    /// <summary>
    /// Closes the trace file, when the run opened one.
    /// </summary>
    /// <returns>A task that completes when the file is closed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (ownedTraceFile is not null)
        {
            await ownedTraceFile.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Chooses where a dump goes: standard output for <c>-</c>, standard error for <c>%</c>, else the
    /// named file, opened and truncated at the first write, or standard error when it cannot be opened.
    /// A file that is also a <c>-T</c> file is opened at once, so the upload is opened already truncated
    /// and expects the size the runner took before (AF-0513, ADR-1175).
    /// </summary>
    /// <param name="traceFile">The <c>--trace</c> or <c>--trace-ascii</c> file name.</param>
    /// <param name="uploadFiles">The <c>-T</c> values.</param>
    /// <param name="fileSystem">Opens the file.</param>
    /// <param name="standardOutput">Standard output.</param>
    /// <param name="standardError">Standard error.</param>
    /// <returns>The stream to write to, and the file stream to close afterwards when a file was named.</returns>
    private static (Stream Target, Stream? OwnedFile) TraceTarget(
        string traceFile,
        IReadOnlyList<string> uploadFiles,
        IFileSystem fileSystem,
        Stream standardOutput,
        Stream standardError)
    {
        switch (traceFile)
        {
            case StandardOutputTraceFile:
                return (standardOutput, null);
            case StandardErrorTraceFile:
                return (standardError, null);
        }

        TraceFileOpenedOnFirstWriteStream file = new(fileSystem, traceFile, standardError);
        if (uploadFiles.Contains(traceFile, StringComparer.Ordinal))
        {
            file.OpenNow();
        }

        return (file, file);
    }

    /// <summary>
    /// This output with its <see cref="Events" /> also writing each reported warning to <paramref name="standardError" />.
    /// </summary>
    /// <param name="standardError">Standard error, in text mode.</param>
    /// <returns>The output.</returns>
    private TransferEventOutput WritingWarningsTo(Stream standardError) =>
        new(new WarningWritingTransferEvents(Events, standardError), ownedTraceFile, traceIds);

    /// <summary>
    /// Wraps <paramref name="stream" /> so each line feed is written as CR LF on Windows.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="runsOnWindows">Whether the process runs on Windows.</param>
    /// <returns>The stream to write lines to.</returns>
    private static Stream TextMode(Stream stream, bool runsOnWindows) =>
        runsOnWindows ? new LineFeedToCrLfStream(stream) : stream;
}
