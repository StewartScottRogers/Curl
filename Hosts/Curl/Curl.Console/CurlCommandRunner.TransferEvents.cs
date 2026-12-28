using System.Collections.Concurrent;
using Curl.Cli;
using Curl.Engine;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using EasyTransferOptions = Curl.Api.Options.Behaviour.EasyTransferOptions;

namespace Curl.Console;

// The ITransferEvents chain and transfer options of one transfer.
internal sealed partial class CurlCommandRunner
{
    /// <summary>
    /// The <c>%{conn_id}</c> of each connection a transfer of the run opened, by the pool's number
    /// for it, which a later transfer that reuses the connection takes (<see cref="ConnectionIdRecordingTransferEvents" />, BL-1052).
    /// </summary>
    private readonly ConcurrentDictionary<long, long> connectionIdsByPoolNumber = new();

    /// <summary>
    /// Sets the running transfer's <see cref="RunningTransferState.Events" />, whose lines under
    /// <c>--trace-ids</c> carry <c>[&lt;xfer&gt;-&lt;conn&gt;] </c>, the transfer taking its
    /// <c>%{conn_id}</c> at its first event; and returns the sink for what comes before it
    /// connects, whose lines carry <c>[&lt;xfer&gt;-x] </c>, as curl 8.21.0 marked
    /// <c>Added a.test:1:127.0.0.1 to DNS cache</c> <c>[0-x]</c> and the lines after it <c>[0-0]</c>
    /// (measured 2026-09-29, BL-648 Notes). With <c>-w</c> the events also record the certificate
    /// verify codes <c>%{ssl_verify_result}</c> and <c>%{proxy_ssl_verify_result}</c> print and the
    /// early data bytes <c>%{tls_earlydata}</c> prints (<see cref="TlsResultRecordingTransferEvents" />,
    /// BL-661, BL-1150); nothing else reads them.
    /// A proxy CONNECT request draws the progress meter's first rows as it is sent
    /// (<see cref="ProxyConnectProgressTransferEvents" />, BL-6139).
    /// Where <c>-w</c> or <c>--trace-ids</c> prints it, a transfer that reuses a connection takes that connection's <c>%{conn_id}</c> (<see cref="ConnectionIdRecordingTransferEvents" />, BL-1052).
    /// Under <c>--trace-config dns</c> a failed resolve's <c>[DNS] [1] destroy async</c> follows its
    /// <c>closing connection #N</c> (<see cref="AsyncResolveTeardownTraceEvents" />, BL-1157).
    /// Under <c>--trace-config read</c> a finished transfer's <c>[READ] client_reset, clear readers</c>
    /// comes before its connection's last line (<see cref="ClientReaderResetTraceEvents" />, BL-1159).
    /// A transfer whose host is resolved over <c>--doh-url</c> takes its <c>%{conn_id}</c> before the first
    /// DoH connection takes one (<see cref="TransferPerformer.NumberRunningTransfer" />, ADR-1463).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The sink for the <c>--resolve</c> entries and <c>-b</c> files the transfer loads.</returns>
    private ITransferEvents SetUpTransferEvents(CommandLineOptions options, UrlTransfer transfer)
    {
        RunningTransferState state = Running;
        Func<long> takeConnectionId = ConnectionIdTakerFor(state);
        transferPerformer.NumberRunningTransfer = () => ConnectionIdTakerFor(Running)();
        ITransferEvents output = WithProxyConnectProgressEvents(transferEventOutput.EventsFor(() => state.RetryTransferId ?? transfer.TransferId, () => state.IsChoosingConnection ? state.ConnectionId : takeConnectionId()), state);
        ITransferEvents events = WithTraceLineEvents(options, output, takeConnectionId);
        ITransferEvents recorded = options.WriteOut is null
            ? events
            : new ResponseCodeRecordingTransferEvents(new TlsResultRecordingTransferEvents(events, state), state);
        ITransferEvents withFileFailure = WithOutputFileFailureEvents(options, recorded, state);
        state.Events = options.WriteOut is null && !options.TraceIds && state.ParallelProgress is null
            ? withFileFailure
            : new ConnectionIdRecordingTransferEvents(withFileFailure, state, connectionIdsByPoolNumber, takeConnectionId);
        return EventsBeforeConnecting(transfer);
    }

    /// <summary>
    /// Wraps <paramref name="output" /> in the events that draw the progress meter's first rows as a proxy
    /// CONNECT request is sent, when this runner writes progress; otherwise gives it as it is.
    /// </summary>
    /// <param name="output">The transfer's own events.</param>
    /// <param name="state">The running transfer.</param>
    /// <returns>The wrapping events, or <paramref name="output" />.</returns>
    private ITransferEvents WithProxyConnectProgressEvents(ITransferEvents output, RunningTransferState state) =>
        writesProgressMeter ? new ProxyConnectProgressTransferEvents(output, state) : output;

    /// <summary>
    /// Wraps <paramref name="recorded" /> in the events that report a trace file that cannot be opened, under a
    /// <c>--trace</c> option; otherwise gives it as it is.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="recorded">The events to wrap.</param>
    /// <param name="state">The running transfer.</param>
    /// <returns>The wrapping events, or <paramref name="recorded" /> without a trace.</returns>
    private ITransferEvents WithOutputFileFailureEvents(CommandLineOptions options, ITransferEvents recorded, RunningTransferState state) =>
        options.Trace != TraceKind.None
            ? new OutputFileOpenFailureTransferEvents(recorded, state, options.Silent ? null : eventStandardError, terminalColumns)
            : recorded;

    /// <summary>
    /// The sink for what <paramref name="transfer" /> reports before it connects, whose lines under
    /// <c>--trace-ids</c> carry <c>[&lt;xfer&gt;-x] </c>.
    /// </summary>
    /// <param name="transfer">The transfer.</param>
    /// <returns>The transfer's events before connecting.</returns>
    private ITransferEvents EventsBeforeConnecting(UrlTransfer transfer) =>
        transferEventOutput.EventsFor(() => Running.RetryTransferId ?? transfer.TransferId, () => null);

    /// <summary>
    /// Wraps <paramref name="output" /> in the events that add the trace lines the transfer writes
    /// after its connect has returned: <see cref="AsyncResolveTeardownTraceEvents" /> under
    /// <see cref="EngineComposition.TracesDns" />, <see cref="MultiStateTraceEvents" /> under
    /// <see cref="EngineComposition.TracesMulti" />, <see cref="ClientReaderResetTraceEvents" /> under
    /// <see cref="EngineComposition.TracesRead" /> and, outermost so its <c>[WRITE] [OUT] done</c> comes before
    /// the <c>[READ]</c> line, <see cref="ClientWriterTraceEvents" /> under <see cref="EngineComposition.TracesWrite" />.
    /// The <c>[MULTI]</c> lines sit inside the other two, which is what lets them find their place among those lines.
    /// Under <see cref="EngineComposition.TracesTimer" /> the response wait's <c>[TIMER]</c> lines
    /// (<see cref="TransferTimers.WaitLines" />) go among the <c>[MULTI]</c> lines, or, with the multi not
    /// traced, through <see cref="ResponseWaitTimerTraceEvents" /> in their place (BL-1258).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="output">The transfer's own events.</param>
    /// <param name="takeConnectionId">Gives the number of the connection the transfer opens.</param>
    /// <returns>The events the transfer reports to.</returns>
    private ITransferEvents WithTraceLineEvents(CommandLineOptions options, ITransferEvents output, Func<long> takeConnectionId)
    {
        ITransferEvents teardown = EngineComposition.TracesDns(EasyOptionsFromCommandLine.TraceComponentsOf(options)) ? new AsyncResolveTeardownTraceEvents(output) : output;
        ITransferEvents multi = WithMultiOrTimerEvents(options, teardown, takeConnectionId);
        ITransferEvents readers = EngineComposition.TracesRead(EasyOptionsFromCommandLine.TraceComponentsOf(options)) ? new ClientReaderResetTraceEvents(multi) : multi;
        return EngineComposition.TracesWrite(EasyOptionsFromCommandLine.TraceComponentsOf(options)) ? new ClientWriterTraceEvents(readers, options.Raw) : readers;
    }

    /// <summary>
    /// Gets one transfer's transfer options: its group's, with the <c>-T</c> <paramref name="upload" /> when
    /// there is one, and under <c>-C -</c> that upload resuming from offset -1, the end of the remote file, as
    /// curl's tool sets <c>CURLOPT_RESUME_FROM_LARGE</c> for it (ADR-0534). The upload's size stays unknown
    /// (-1): the engine sends the stream as it reads it.
    /// </summary>
    /// <param name="options">The accepted command line.</param>
    /// <param name="upload">The <c>-T</c> source, or <see langword="null" /> without <c>-T</c>.</param>
    /// <returns>The transfer options.</returns>
    private static EasyTransferOptions TransferOptionsOf(CommandLineOptions options, Stream? upload)
    {
        EasyTransferOptions group = EasyOptionsFromCommandLine.TransferOf(options);
        if (upload is null)
        {
            return group;
        }

        EasyTransferOptions uploading = EasyOptionsFromCommandLine.UploadTransferOf(group, uploadFileSize: null);
        return options.ResumeFromOutputSize ? uploading with { ResumeFrom = -1 } : uploading;
    }

    /// <summary>
    /// Adds the <c>[MULTI]</c> trace lines under <c>--trace-config multi</c>, or, with the multi not
    /// traced, only the response wait's <c>[TIMER]</c> lines under <c>--trace-config timer</c>.
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="inner">The events the lines are written through.</param>
    /// <param name="takeConnectionId">Gives the number of the connection the transfer opens.</param>
    /// <returns>The wrapping events, or <paramref name="inner" /> when neither is traced.</returns>
    private ITransferEvents WithMultiOrTimerEvents(CommandLineOptions options, ITransferEvents inner, Func<long> takeConnectionId)
    {
        TransferTimers timers = TransferTimers.Of(EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TransferOf(options));
        bool tracesMulti = EngineComposition.TracesMulti(EasyOptionsFromCommandLine.TraceComponentsOf(options));
        IReadOnlyList<string> waitLines = EngineComposition.TracesTimer(EasyOptionsFromCommandLine.TraceComponentsOf(options)) ? timers.WaitLines(tracesMulti) : [];
        if (tracesMulti)
        {
            return new MultiStateTraceEvents(
                inner,
                timeProvider,
                takeConnectionId,
                timers,
                waitLines,
                runsOnWindows,
                options.HttpVersion == RequestedHttpVersion.Http2PriorKnowledge);
        }

        return waitLines.Count > 0 ? new ResponseWaitTimerTraceEvents(inner, waitLines) : inner;
    }

    /// <summary>
    /// Writes the trace lines curl 8.21.0 writes as the transfer starts, after the <c>--resolve</c> entries'
    /// lines and before anything it resolves or dials, with <c>[&lt;xfer&gt;-x]</c> under <c>--trace-ids</c>:
    /// under <c>--trace-config multi</c> (or <c>network</c>, <c>all</c>, <c>-vvvv</c>)
    /// <see cref="MultiStateTraceEvents.StartLines" /> (BL-1188 Notes), then under <c>--trace-config read</c>
    /// (or <c>-vvv</c>, <c>all</c>) <see cref="ClientReaderResetTraceEvents.ResetLine" /> (BL-1159 Notes).
    /// </summary>
    /// <param name="options">The transfer's option group.</param>
    /// <param name="eventsBeforeConnecting">The transfer's events before it has a connection.</param>
    private void TraceTransferStart(CommandLineOptions options, ITransferEvents eventsBeforeConnecting)
    {
        EngineTraceComponents traces = EasyOptionsFromCommandLine.TraceComponentsOf(options);
        bool tracesRead = EngineComposition.TracesRead(traces);
        if (EngineComposition.TracesMulti(traces))
        {
            IReadOnlyList<string> timerSetLines = EngineComposition.TracesTimer(traces)
                ? TransferTimers.Of(EasyOptionsFromCommandLine.NetworkOf(options), EasyOptionsFromCommandLine.TransferOf(options)).SetLines
                : [];
            foreach (string line in MultiStateTraceEvents.StartLines(runsOnWindows, tracesRead, timerSetLines))
            {
                eventsBeforeConnecting.ReportInfo(line);
            }
        }
        else if (tracesRead)
        {
            // curl resets its client readers as it sets the transfer up and again as it starts to connect.
            eventsBeforeConnecting.ReportInfo(ClientReaderResetTraceEvents.ResetLine);
            eventsBeforeConnecting.ReportInfo(ClientReaderResetTraceEvents.ResetLine);
        }
    }
}
