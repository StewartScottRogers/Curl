using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Performs each transfer with <paramref name="handler" /> and puts on its report the end
/// points of the first connection it opened through the recording connectors, so every
/// scheme's handler reports them without copying them itself (ADR-0119).
/// A transfer whose read TLS refused ends as curl's does, whatever its handler made of it: <see cref="TransferTlsRefusal" /> (ADR-1993).
/// </summary>
/// <param name="handler">The handler that performs the transfer.</param>
/// <param name="recorder">The recorder the handler's connectors record into.</param>
internal sealed class EndPointReportingProtocolHandler(IProtocolHandler handler, ConnectionEndPointRecorder recorder) : IProtocolHandler
{
    /// <summary>Gets the schemes <see cref="Handler" /> serves.</summary>
    public IReadOnlyCollection<string> SupportedSchemes => handler.SupportedSchemes;

    /// <summary>
    /// Gets the handler that performs the transfer: a <see cref="LazyProtocolHandler" />'s
    /// built handler, building it if it has not been yet.
    /// </summary>
    internal IProtocolHandler Handler => handler is LazyProtocolHandler lazy ? lazy.Handler : handler;

    /// <summary>Gets the handler as given, a <see cref="LazyProtocolHandler" /> left unbuilt.</summary>
    internal IProtocolHandler GivenHandler => handler;

    /// <summary>The <see cref="Exception.Data" /> key under which a cancelled transfer's <see cref="TransferReport" /> travels.</summary>
    internal const string ReportDataKey = "Curl.Engine.TransferReport";

    /// <summary>Gets the report <paramref name="cancelled" /> carries, or <see langword="null" /> when the transfer never connected.</summary>
    /// <param name="cancelled">The cancellation that left a handler.</param>
    /// <returns>The report put on it.</returns>
    internal static TransferReport? ReportCarriedBy(OperationCanceledException cancelled) =>
        cancelled.Data[ReportDataKey] as TransferReport;

    /// <inheritdoc />
    public ValueTask TransferChainFinishedAsync(ITransferContext first, TransferResult result) =>
        handler.TransferChainFinishedAsync(first, result);

    /// <summary>
    /// Clears the recorder, performs the transfer with <see cref="Handler" />, and puts the
    /// recorded end points on its report (<see cref="ConnectionEndPointRecorder.ReportOn" />).
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <returns>The handler's result, with the end points on its report.</returns>
    public ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        // Cleared outside the async method, whose own changes to the flow its caller never sees: the flow that follows a
        // redirect keeps this hop's recording, so the next hop's Clear finds it (BL-7620).
        recorder.Clear(context.Http?.RedirectsFollowed > 0);
        return ExecuteRecordedAsync(context);
    }

    private async ValueTask<TransferResult> ExecuteRecordedAsync(ITransferContext context)
    {
        recorder.TransferClock = context.TimeProvider;
        recorder.CountConnectReplyHeadersOf(context.Url.Scheme, context.Events as ConnectReplyCountingTransferEvents);
        long started = context.TimeProvider.GetTimestamp();
        long uploadStart = UploadPosition(context);
        TransferTlsRefusal tlsRefusal = TransferTlsRefusal.Watch();
        TransferResult result;
        try
        {
            result = await handler.ExecuteAsync(context).ConfigureAwait(false);

            // HTTP words a refused read itself, and may have gone on over another connection since.
            result = CountsItsConnections(context) ? result : tlsRefusal.NameIn(result);
        }
        catch (DatagramPortUnreachableException refused)
        {
            result = TransferResult.Failure(CurlExitCode.CouldntConnect, refused.Message);
        }
        catch (OperationCanceledException cancelled)
        {
            // A watchdog's cancellation leaves no result: carry the transfer's report on the exception for the caller that ends it (BL-5491), a UDP channel's or a handshake still running's too, so -w knows its total time (BL-5843); a report the handler carried keeps its timings and header count (BL-5862).
            TransferReport? handlerReport = ReportCarriedBy(cancelled);
            TransferResult connected = recorder.ReportOn(
                TransferResult.Failure(CurlExitCode.OperationTimedOut, cancelled.Message) with { Report = handlerReport },
                handlerCountsConnections: handlerReport is not null && CountsItsConnections(context));
            cancelled.Data[ReportDataKey] = StampTimingsAndUploadSize(connected, context, started, UploadedBy(context, UploadPosition(context) - uploadStart, true), true).Report;
            throw;
        }

        result = CountedAsCurlsOwnConnectionOnly(recorder.ReportOn(result, handlerCountsConnections: result.Report is not null && CountsItsConnections(context)), context);
        return StampTimingsAndUploadSize(result, context, started, UploadedBy(context, UploadPosition(context) - uploadStart, result.IsSuccess));
    }

    /// <summary>
    /// Gets whether <paramref name="url" />'s scheme is one curl itself does not serve, so an extension's:
    /// it reports the end points of a TLS handshake <c>-m</c> ended (EXT-097, ADR-1475) and, when its
    /// handler times nothing itself, the setup and first-byte times (ADR-1478).
    /// </summary>
    /// <param name="url">The transfer's URL.</param>
    /// <returns><see langword="true" /> for an extension's scheme.</returns>
    internal static bool IsExtendedScheme(CurlUrl url) =>
        !ManagedCurlVersion.Protocols.Contains(url.Scheme, StringComparer.OrdinalIgnoreCase);

    // The WinLDAP build opens a second connection of its own beside curl's, which libcurl never counts: curl 8.23.0 prints 1 for %{num_connects} of an ldap or ldaps transfer whichever connections WinLDAP opens (STD-347).
    private static TransferResult CountedAsCurlsOwnConnectionOnly(TransferResult result, ITransferContext context) =>
        context.Url.Scheme is "ldap" or "ldaps" && result.Report is { ConnectionCount: > 1 } report
            ? result with { Report = report with { ConnectionCount = 1 } }
            : result;

    // Only the HTTP handler counts its connections on its report; every other scheme's are counted by the recorder.
    private static bool CountsItsConnections(ITransferContext context) => context.Url.Scheme is "http" or "https";

    // Gives a report with no timings the transfer's connect and total times and, when it sent none itself, the bytes the upload stream gave (BL-5410). One that never connected sent nothing. A report with timings keeps them, but for the start of a timed-out one.
    private TransferResult StampTimingsAndUploadSize(TransferResult result, ITransferContext context, long started, long uploaded, bool cancelled = false)
    {
        if (!cancelled && StaysWithoutReport(result, context))
        {
            return result;
        }

        TransferReport report = result.Report ?? new TransferReport { DownloadSize = result.BytesTransferred };
        if (report.Timings is { } own)
        {
            return StartedFrom(result, own, TimedFrom(result, context, own.Started));
        }

        return result with { Report = TimedReport(report, result, context, TimedFrom(result, context, started), UploadSizeOf(report, result.IsSuccess, uploaded)) };
    }

    // A failure with no report stays without one (BL-5421), unless it is a connect failure curl times.
    private static bool StaysWithoutReport(TransferResult result, ITransferContext context) =>
        result.Report is null && !result.IsSuccess && !IsUnreportedConnectFailure(result, context);

    // A connect that could not resolve its name or timed out leaves no report, yet curl reports its elapsed %{time_total} (BL-6041, measured for ftp, wss and dict). An http or https one stays without a report, which libcurl's CURLINFO_NUM_CONNECTS reads (BL-3302).
    private static bool IsUnreportedConnectFailure(TransferResult result, ITransferContext context) =>
        result.ExitCode is CurlExitCode.CouldntResolveProxy or CurlExitCode.CouldntResolveHost or CurlExitCode.OperationTimedOut && !CountsItsConnections(context);

    // -m counts from its watchdog's start, before the handler's, so a timed-out first hop's total counts from there and is not under -m's value, as curl's is not (STD-231). A later hop's counts from its own start, as the redirect follower measures the whole from the first hop's.
    private static long TimedFrom(TransferResult result, ITransferContext context, long started) =>
        result.ExitCode == CurlExitCode.OperationTimedOut && context.Http?.RedirectsFollowed is not > 0 ? context.OperationStarted ?? started : started;

    // The result with its handler's own timings, as HTTP's, counted from started: the result itself when they already are.
    private static TransferResult StartedFrom(TransferResult result, TransferTimings own, long started) =>
        started == own.Started ? result : result with { Report = result.Report! with { Timings = own with { Started = started } } };

    // The report with its timings and upload size, and a UDP channel's local end when the scheme reports one (BL-5493).
    private TransferReport TimedReport(TransferReport report, TransferResult result, ITransferContext context, long started, long uploadSize)
    {
        long completed = context.TimeProvider.GetTimestamp();
        if (!ReportsPhases(context))
        {
            return report with { Timings = UnphasedTimingsOf(started, completed), UploadSize = uploadSize };
        }

        TransferTimings timings = PhaseTimingsOf(context, started, result.IsSuccess, completed, report.TlsUpgradeCompletedAt);
        return report with { Timings = timings, UploadSize = uploadSize, LocalEndPoint = report.LocalEndPoint ?? recorder.DatagramLocalEndPoint };
    }

    // The timings of a transfer that reports no phases. A transfer that failed before its request phase, a failed connect or TLS handshake, leaves pretransfer, posttransfer and starttransfer unstamped, as curl 8.24.0 does (lib/multi.c mstate_enter_completed, ADR-1651); one whose TLS handshake failed keeps that connect's timings (measured, BL-6100).
    private TransferTimings UnphasedTimingsOf(long started, long completed) =>
        new(started, recorder.FirstConnectTimings ?? recorder.FailedHandshakeTimings, null, null, null, completed);

    // The connect timings with the handshake end a handler that upgrades its own connection in-stream (NATS, XMPP STARTTLS) reported, which is %{time_appconnect} unless the connector secured the connection itself (EXT-227).
    private ConnectTimings ConnectTimingsWithUpgradeOf(long started, long completed, long? tlsUpgradeCompletedAt)
    {
        ConnectTimings opened = ConnectTimingsOf(started, completed)!;
        return opened with { TlsHandshakeCompleted = opened.TlsHandshakeCompleted ?? tlsUpgradeCompletedAt };
    }

    // curl's own schemes report posttransfer equal to pretransfer (measured, BL-6101) and stamp starttransfer at the end of a success (BL-515); dict, ws and wss are ready once the first connection is set up (measured, BL-6101), the others at the end (BL-515). An extension's are ready once the first connection is set up and receive their first byte at the first body write, the end standing in for either that did not happen on a success, and for the setup on any (ADR-1478).
    private TransferTimings PhaseTimingsOf(ITransferContext context, long started, bool succeeded, long completed, long? tlsUpgradeCompletedAt)
    {
        ConnectTimings connect = ConnectTimingsWithUpgradeOf(started, completed, tlsUpgradeCompletedAt);
        long? atEnd = succeeded ? completed : null;
        long ready = Math.Clamp(connect.TlsHandshakeCompleted ?? connect.Connected ?? completed, started, completed);
        if (!IsExtendedScheme(context.Url))
        {
            long requested = SendsItsRequestOnceConnected(context.Url) ? ready : completed;
            return new TransferTimings(started, connect, requested, requested, atEnd, completed);
        }

        return new TransferTimings(started, connect, ready, null, FirstWriteOf(context) ?? atEnd, completed);
    }

    private static bool SendsItsRequestOnceConnected(CurlUrl url) => url.Scheme is "dict" or "ws" or "wss";

    // When the context's body output was first written, null for one never written or not stamped.
    private static long? FirstWriteOf(ITransferContext context) => (context.Output as FirstWriteStampingStream)?.FirstWriteAt;

    // A scheme whose handler times nothing itself reports the transfer's phases (PhaseTimingsOf), as curl does for every scheme. HTTP times itself, and TFTP's unconnected socket reports no local end and no phases (measured, BL-515, BL-5493).
    private bool ReportsPhases(ITransferContext context) =>
        context.Url.Scheme is not ("http" or "https" or "tftp") && OpenedAnything();

    // Whether the transfer opened a connection or a UDP channel through the recording connectors.
    private bool OpenedAnything() => recorder.FirstConnectTimings is not null || recorder.DatagramOpenedAt is not null;

    // The first connection's timings, else a UDP channel's: connected when it opened, within the transfer.
    private ConnectTimings? ConnectTimingsOf(long started, long completed)
    {
        if (recorder.FirstConnectTimings is not null || recorder.DatagramOpenedAt is null)
        {
            return recorder.FirstConnectTimings;
        }

        long opened = Math.Clamp(recorder.DatagramOpenedAt.Value, started, completed);
        return new ConnectTimings(started, opened, opened, null);
    }

    // The report's own upload size, else the bytes sent: none when a failure never connected.
    private long UploadSizeOf(TransferReport report, bool succeeded, long uploaded)
    {
        if (report.UploadSizeIsFinal || report.UploadSize > 0)
        {
            return report.UploadSize;
        }

        return !succeeded && recorder.FirstConnectTimings is null ? 0 : uploaded;
    }

    // The bytes the transfer sent as its body: the -d data when given, else what the upload stream gave. A failed non-HTTP transfer (a broker refusing the login before the publish) sent none of the -d data (BL-5492).
    private static long UploadedBy(ITransferContext context, long streamBytes, bool succeeded) =>
        context.PostData is { } postData && SendsPostDataEvenOnFailure(context, succeeded) ? postData.Length : streamBytes;

    private static bool SendsPostDataEvenOnFailure(ITransferContext context, bool succeeded) =>
        succeeded || context.Url.Scheme is "http" or "https";

    // The upload stream's position, the bytes an unseekable one has given, or 0 when there is no upload.
    private static long UploadPosition(ITransferContext context) => context.Upload switch
    {
        ReadCountingStream counting => counting.BytesRead,
        { CanSeek: true } upload => upload.Position,
        _ => 0,
    };
}
