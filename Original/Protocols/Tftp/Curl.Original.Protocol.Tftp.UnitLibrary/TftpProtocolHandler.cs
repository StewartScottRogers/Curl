using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Serves the <c>tftp</c> scheme: downloads a file, or uploads
/// <see cref="ITransferContext.Upload" /> when it is set, over an
/// <see cref="IDatagramChannel" /> the way curl 8.21.0 does by default.
/// </summary>
/// <param name="connector">
/// Opens the datagram channel for each transfer (ADR-0005). No <c>Socket</c> is ever
/// constructed here, so the handler's tests run entirely against a scripted channel.
/// </param>
/// <remarks>
/// <para>
/// The read request carries curl's options, <c>tsize 0</c>, <c>blksize</c> and
/// <c>timeout</c>, 6 by default and less under a connect timeout or maximum time
/// (RFC 2347, 2348, 2349); <c>blksize</c> is
/// <see cref="ITransferContext.TftpBlockSize" /> clamped to 8-65464, or 512 when it is not
/// given. <see cref="ITransferContext.TftpNoOptions" /> sends no options at all, on a read
/// or a write request. An option acknowledgement is answered with ACK 0 and its
/// <c>blksize</c> decides which block is the last; without one the block size is 512,
/// whatever was asked for. Every acknowledgement goes to the endpoint the packet it answers came
/// from, the server's transfer identifier, never back to port 69.
/// </para>
/// <para>
/// The write request carries the same options, its <c>timeout</c> derived the same
/// way, with <c>tsize</c> set to the upload's remaining length before any <c>--crlf</c>
/// conversion, or 0 when the upload cannot seek. Each DATA block goes to the endpoint whose acknowledgement it follows; an option acknowledgement stands in for
/// ACK 0 and sets the block size. The first block shorter than the block size is the
/// last, so an exact multiple ends with an empty block, and the upload succeeds once that
/// block is acknowledged, writing nothing to <see cref="ITransferContext.Output" />.
/// </para>
/// <para>
/// An ERROR packet ends the transfer with the exit code and message curl reports for its
/// code. A URL with no file name is exit 71 (<see cref="CurlExitCode.TftpIllegal" />) with
/// <c>Missing filename</c>, before any channel is opened. A channel that will not open
/// is returned with the connector's code and message unchanged, except that a connect
/// failure (exit 7) loses to a file name curl refuses whatever the options, a decoded NUL
/// (exit 3) or one too long for the request (exit 71), since curl's UDP socket opens
/// without contacting the server and checks the name before it sends.
/// </para>
/// <para>
/// Each transfer's end, and a download's request, packets, options, retransmissions and
/// error packets, are written to <see cref="ITransferContext.DiagnosticLog" /> under the
/// <c>tftp</c> component (<see cref="TftpTransferLog" />).
/// </para>
/// <para>
/// For <c>-v</c> and <c>--trace</c>, a transfer whose channel opened reports curl 8.21.0's
/// lines to <see cref="ITransferContext.Events" />: the connect lines, the timeouts, the
/// options an OACK carried, a retransmission, an ERROR packet's text, each downloaded
/// block as data received, and the connection's shutdown (<see cref="TftpTransferEvents" />).
/// A host that does not resolve reports curl 8.22.0's lines for it (measured, BL-6135).
/// </para>
/// <para>
/// A download or an upload re-sends its last packet to a silent server on curl's
/// schedule and ends with exit 7 when the read or write request goes unanswered, exit
/// 28 when the server falls silent mid-transfer or
/// <see cref="ITransferContext.MaxTime" /> passes, and exit 56 when a datagram comes
/// from an endpoint other than the server's. An upload also ends with exit 55 when the
/// server acknowledges the wrong block once too often (see <c>TftpDownload</c> and
/// <c>TftpUpload</c>).
/// </para>
/// <para>
/// Through an HTTP or HTTPS proxy (<see cref="ITransferContext.Proxy" /> of kind
/// <see cref="ProxyKind.Http" />, <see cref="ProxyKind.Http10" /> or
/// <see cref="ProxyKind.Https" />) no datagram is sent: the MASQUE <c>connect-udp</c>
/// request curl 8.21.0's Schannel build sends is written to the proxy over
/// <paramref name="proxyConnector" />, over TLS for an HTTPS proxy, and the proxy's reply
/// decides the failure (<c>TftpMasqueReply</c>): exit 7 <c>bind() failed; Invalid
/// arguments</c> when it accepts, exit 7 <c>CONNECT-UDP tunnel failed, response N</c> when it
/// refuses, exit 56 <c>Proxy CONNECT aborted</c> when it closes first. This happens before
/// the file name is checked (ADR-0056, rule 4; ADR-0096; measured). Without a
/// <paramref name="proxyConnector" /> the request is not sent and the result is exit 7
/// <c>bind() failed; Invalid arguments</c>. A proxy that cannot be reached is returned with
/// the connector's code and message unchanged.
/// </para>
/// <para>
/// Through a SOCKS proxy (any other kind) nothing is sent at all, and the file name is not
/// checked. The proxy's name is resolved first, by opening a channel to the proxy over
/// <paramref name="socksProxyConnector" /> and closing it unused: a name that does not resolve
/// is exit 5 <c>Could not resolve proxy: name</c> (measured with curl 8.22.0, BL-6103), and
/// any other failed open is returned with the connector's code and message. Otherwise the
/// transfer ends with exit 97 <c>Send failure: Socket is not connected</c> on Windows and
/// <c>Send failure: Destination address required</c> elsewhere: curl tries to send the SOCKS
/// greeting on the unconnected UDP socket (ADR-0096; measured by BL-398 and BL-7546). Before exit 97's lines <see cref="ReportSocksProxyResolve" /> reports the
/// proxy's resolve and DNS cache lines (ADR-1498). Both failures report their <c>-v</c> lines to
/// <see cref="ITransferContext.Events" /> and mark the report as having used a proxy; exit 97's
/// report also times the proxy's name lookup and the transfer's end (measured with curl 8.22.0,
/// BL-6124).
/// </para>
/// </remarks>
/// <param name="proxyConnector">
/// Connects to the HTTP or HTTPS proxy the MASQUE request is sent to, or
/// <see langword="null" /> to send none.
/// </param>
/// <param name="proxyCredentialEncoding">
/// The encoding a proxy credential is base64-encoded from, the platform's (ADR-0059);
/// UTF-8 when <see langword="null" />.
/// </param>
/// <param name="socksProxyConnector">
/// Opens the channel that resolves a SOCKS proxy's name, apart from
/// <paramref name="connector" /> so that a caller recording the server's channel does not record
/// the proxy's; <paramref name="connector" /> when <see langword="null" />.
/// </param>
public sealed class TftpProtocolHandler(
    IDatagramConnector connector,
    IConnector? proxyConnector = null,
    Encoding? proxyCredentialEncoding = null,
    IDatagramConnector? socksProxyConnector = null) : IProtocolHandler
{
    /// <summary>The user name or password held a byte below 0x20 (exit 43), curl 8.22.0's text (BL-2179).</summary>
    private const string CredentialsHaveControlCode = "control code detected in credentials";

    /// <summary>The port a <c>tftp://</c> URL that names none is sent to.</summary>
    private const int DefaultPort = 69;

    /// <summary>What curl reports on Windows for a <c>tftp://</c> URL through a SOCKS proxy (measured by BL-398).</summary>
    private const string WindowsSocksProxyFailureMessage = "Send failure: Socket is not connected";

    /// <summary>What curl 8.24.0 reports for it elsewhere, <c>EDESTADDRREQ</c> (measured on Linux with glibc and musl, BL-7546).</summary>
    private const string PosixSocksProxyFailureMessage = "Send failure: Destination address required";

    /// <summary>What curl 8.24.0 reports when <c>--connect-timeout</c> passes before the HTTP proxy has answered (BL-7546).</summary>
    private const string ProxyReplyTimedOutMessage = "Proxy CONNECT aborted due to timeout";

    /// <summary>The key the engine reads a cancelled transfer's closing <c>-v</c> line from, spelled as <c>TransferPerformer.CancelledClosingLineDataKey</c> spells it.</summary>
    private const string CancelledClosingLineDataKey = "Curl.Engine.ClosingConnectionLine";

    /// <summary>The most characters curl's error buffer holds of a message (ADR-0072).</summary>
    private const int LongestErrorMessage = 255;

    private static readonly string[] Schemes = ["tftp"];

    private readonly IDatagramConnector connector =
        connector ?? throw new ArgumentNullException(nameof(connector));

    private readonly Encoding proxyCredentialEncoding = proxyCredentialEncoding ?? Encoding.UTF8;

    private readonly IDatagramConnector socksProxyConnector = socksProxyConnector ?? connector;

    /// <summary>
    /// Reports curl's resolve and DNS cache <c>-v</c> lines for a SOCKS proxy that resolved, given its host,
    /// port, the transfer's events and cancellation, before its <c>Trying</c> line (BL-6136). It reports
    /// nothing by default.
    /// </summary>
    public Func<string, int, ITransferEvents, CancellationToken, ValueTask> ReportSocksProxyResolve { get; init; } =
        static (_, _, _, _) => ValueTask.CompletedTask;

    /// <summary>
    /// Gets a value indicating whether the failed send of a SOCKS greeting is worded as curl words it on
    /// Windows. The default is the platform's.
    /// </summary>
    internal bool WordsSocksFailureAsOnWindows { get; init; } = OperatingSystem.IsWindows();

    /// <summary>
    /// Gets a value indicating whether a <c>netascii</c> upload (<c>-B</c> or <c>;mode=netascii</c>) has its line
    /// endings converted as <c>--crlf</c> converts them, as curl's builds off Windows do (BL-7709). The default is
    /// the platform's.
    /// </summary>
    internal bool ConvertsAsciiUploads { get; init; } = !OperatingSystem.IsWindows();

    private string SocksProxyFailureMessage =>
        WordsSocksFailureAsOnWindows ? WindowsSocksProxyFailureMessage : PosixSocksProxyFailureMessage;

    /// <inheritdoc />
    public IReadOnlyCollection<string> SupportedSchemes => Schemes;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException">
    /// <paramref name="context" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <see cref="ITransferContext.CancellationToken" /> was cancelled.
    /// </exception>
    public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var startTimestamp = context.TimeProvider.GetTimestamp();
        var port = context.Url.Port > 0 ? context.Url.Port : DefaultPort;

        var result = await TransferThroughProxyOrDirectlyAsync(context, port, startTimestamp).ConfigureAwait(false);
        new TftpTransferLog(context.DiagnosticLog).Ended(result, context.TimeProvider.GetElapsedTime(startTimestamp));
        return result;
    }

    /// <summary>
    /// The exit 43 curl 8.22.0 refuses <paramref name="credentials" /> with before it sends a datagram when
    /// the user name or password holds a byte below 0x20, or <see langword="null" /> when neither does (BL-2179).
    /// </summary>
    private static TransferResult? RefuseControlBytes(System.Net.NetworkCredential? credentials) =>
        credentials is not null && (credentials.UserName.Any(character => character < ' ') || credentials.Password.Any(character => character < ' '))
            ? TransferResult.Failure(CurlExitCode.BadFunctionArgument, CredentialsHaveControlCode)
            : null;

    // Transfers directly, or fails through the proxy as curl 8.21.0 does.
    private async ValueTask<TransferResult> TransferThroughProxyOrDirectlyAsync(ITransferContext context, int port, long startTimestamp)
    {
        if (RefuseControlBytes(context.Credentials) is { } credentialsRefused)
        {
            return credentialsRefused;
        }

        return context.Proxy switch
        {
            null => await TransferFileAsync(context, port, startTimestamp).ConfigureAwait(false),
            { Kind: ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https } proxy =>
                await FailThroughHttpProxyAsync(context, proxy, port, startTimestamp).ConfigureAwait(false),
            { } proxy => await FailThroughSocksProxyAsync(context, proxy, startTimestamp).ConfigureAwait(false),
        };
    }

    // Resolves the SOCKS proxy's name, sends nothing, and fails as curl does.
    private async ValueTask<TransferResult> FailThroughSocksProxyAsync(ITransferContext context, ProxyEndpoint proxy, long startTimestamp)
    {
        var opened = await socksProxyConnector
            .OpenAsync(proxy.Host, proxy.Port, context.CancellationToken)
            .ConfigureAwait(false);
        var events = new TftpTransferEvents(context.Events);
        if (opened.Channel is not { } channel)
        {
            return opened.ExitCode == CurlExitCode.CouldntResolveHost
                ? FailToResolveSocksProxy(events, proxy, opened)
                : TransferResult.Failure(opened.ExitCode, opened.ErrorMessage!);
        }

        var proxyResolved = context.TimeProvider.GetTimestamp();
        await using (channel.ConfigureAwait(false))
        {
            await ReportSocksProxyResolve(proxy.Host, proxy.Port, context.Events, context.CancellationToken).ConfigureAwait(false);
            events.SocksGreetingNotSent(channel.ServerEndPoint, SocksProxyFailureMessage, opened.ConnectionNumber);
        }

        // curl times the proxy's name lookup, never a connect, and stamps the later phases at the end (BL-6124).
        var completed = context.TimeProvider.GetTimestamp();
        var timings = new TransferTimings(
            startTimestamp, new ConnectTimings(startTimestamp, proxyResolved, null, null), completed, completed, completed, completed);
        var report = new TransferReport { UsedProxy = true, Timings = timings };
        return TransferResult.Failure(CurlExitCode.Proxy, SocksProxyFailureMessage) with { Report = report };
    }

    // Reports curl's -v lines for a SOCKS proxy whose name does not resolve, and fails with exit 5.
    private static TransferResult FailToResolveSocksProxy(TftpTransferEvents events, ProxyEndpoint proxy, DatagramOpenResult opened)
    {
        var message = AsProxyResolveFailure(opened.ErrorMessage!);
        NoteNameNotResolved(events, message, opened, proxy.Host, proxy.Port);
        var report = new TransferReport { UsedProxy = true };
        return TransferResult.Failure(CurlExitCode.CouldntResolveProxy, message) with { Report = report };
    }

    // The connector names the host it could not resolve a "host"; curl names a proxy a "proxy".
    private static string AsProxyResolveFailure(string hostFailure)
    {
        var message = hostFailure.Replace("Could not resolve host: ", "Could not resolve proxy: ", StringComparison.Ordinal);
        return message[..Math.Min(message.Length, LongestErrorMessage)];
    }

    // Downloads or uploads the URL's file over a datagram channel to the server.
    private async ValueTask<TransferResult> TransferFileAsync(ITransferContext context, int port, long startTimestamp)
    {
        var file = TftpRequestFile.FromUrlPath(context.Url.AbsolutePath, context.UseAscii);
        if (file.EncodedName.Length == 0)
        {
            return TransferResult.Failure(CurlExitCode.TftpIllegal, "Missing filename");
        }

        var opened = await connector
            .OpenAsync(context.Url.IdnHost, port, context.CancellationToken)
            .ConfigureAwait(false);

        var events = new TftpTransferEvents(context.Events);
        if (opened.Channel is not { } channel)
        {
            return FailToOpen(file, opened, events, context.Url.IdnHost, port);
        }

        events.Resolved(opened.Resolution);
        events.Connected(context.Url.IdnHost, channel.ServerEndPoint);
        var limits = new TftpTimeLimits(context, startTimestamp);
        TransferResult result;
        await using (channel.ConfigureAwait(false))
        {
            try
            {
                result = context.Upload is { } upload
                    ? await UploadAsync(context, channel, upload, startTimestamp, limits, file).ConfigureAwait(false)
                    : await new TftpDownload(context, channel, startTimestamp, limits).RunAsync(file).ConfigureAwait(false);
            }
            catch (OperationCanceledException cancelled)
            {
                // -Y ended the transfer: the engine writes its text and then this line, as curl 8.24.0 does (BL-7546).
                cancelled.Data[CancelledClosingLineDataKey] = TftpTransferEvents.ShuttingDownLine(opened.ConnectionNumber);
                throw;
            }
        }

        ReportConnectionEnd(events, limits, opened.ConnectionNumber);
        return result;
    }

    // curl 8.24.0 drops the connection when -m ends the transfer, and shuts it down after any other end (BL-7546).
    private static void ReportConnectionEnd(TftpTransferEvents events, TftpTimeLimits limits, long connectionNumber)
    {
        if (limits.HasEndedAtMaxTime)
        {
            events.Closing(connectionNumber);
        }
        else
        {
            events.ShuttingDown(connectionNumber);
        }
    }

    // Uploads the stream, declaring its length before --crlf or netascii converts it, as curl does.
    private ValueTask<TransferResult> UploadAsync(
        ITransferContext context, IDatagramChannel channel, Stream upload, long startTimestamp, TftpTimeLimits limits, TftpRequestFile file)
    {
        var declaredSize = upload.CanSeek ? upload.Length - upload.Position : 0;
        var converts = context.ConvertLineEndings || (file.IsNetascii && ConvertsAsciiUploads);
        var sent = converts ? new CrlfUploadStream(upload) : upload;
        return new TftpUpload(context, channel, sent, declaredSize, startTimestamp, limits).RunAsync(file);
    }

    // Notes curl's lines for a name that did not resolve, naming the destination the connector
    // gives, a --connect-to mapping's, else the one the open was asked for.
    private static void NoteNameNotResolved(
        TftpTransferEvents events, string message, DatagramOpenResult opened, string host, int port) =>
        events.NameNotResolved(
            message, opened.UnresolvedHost ?? host, opened.UnresolvedPort ?? port, opened.ConnectionNumber, opened.IsNegativeDnsCacheEntry);

    // The failure of a channel to the server that did not open, after curl's -v lines for a host
    // that does not resolve.
    private static TransferResult FailToOpen(
        TftpRequestFile file, DatagramOpenResult opened, TftpTransferEvents events, string host, int port)
    {
        events.Resolved(opened.Resolution);
        if (opened.ExitCode == CurlExitCode.CouldntResolveHost)
        {
            NoteNameNotResolved(events, opened.ErrorMessage!, opened, host, port);
        }

        return RefusalBeforeConnecting(file, opened, events)
            ?? TransferResult.Failure(opened.ExitCode, opened.ErrorMessage!);
    }

    // curl's UDP socket opens without contacting the server, so the file name checks of its
    // tftp_send_first come before any failure to connect (GF-0050); a host that does not
    // resolve still fails first, as curl resolves before it opens the socket.
    private static TransferResult? RefusalBeforeConnecting(
        TftpRequestFile file, DatagramOpenResult opened, TftpTransferEvents events) =>
        opened.ExitCode == CurlExitCode.CouldntConnect ? file.RefuseUnsendableName(events) : null;

    // Sends the MASQUE request to the proxy, when there is a connector to reach it, and
    // fails as curl 8.21.0 does once the proxy has replied, reporting curl's -v lines on the way
    // and naming the TFTP server, not the proxy, in a connect failure (BL-6223).
    private async ValueTask<TransferResult> FailThroughHttpProxyAsync(ITransferContext context, ProxyEndpoint proxy, int port, long startTimestamp)
    {
        if (proxyConnector is null)
        {
            return TransferResult.Failure(CurlExitCode.CouldntConnect, TftpMasqueReply.BindFailedMessage);
        }

        var target = new ConnectTarget(proxy.Host, proxy.Port, UseTls: proxy.Kind == ProxyKind.Https)
        {
            IsForwardProxy = true,
            DiagnosticLog = context.DiagnosticLog,
            Events = context.Events,
            ConnectFailureDestination = $"{context.Url.IdnHost}:{port}",
        };
        var connected = await proxyConnector.ConnectAsync(target, context.CancellationToken).ConfigureAwait(false);
        var result = connected.Connection is { } connection
            ? await RequestUdpTunnelAsync(context, proxy, port, startTimestamp, connected, connection).ConfigureAwait(false)
            : TransferResult.Failure(connected.ExitCode, connected.ErrorMessage!);
        new TftpTransferEvents(context.Events).Closing(connected.ConnectionNumber);
        return result;
    }

    // Asks the proxy for a CONNECT-UDP tunnel to the server and reads its reply, for as long as the connect timeout
    // leaves; when -m ends the wait instead, the engine writes its text and then the closing line (BL-7546).
    private async ValueTask<TransferResult> RequestUdpTunnelAsync(
        ITransferContext context, ProxyEndpoint proxy, int port, long startTimestamp, ConnectResult connected, IConnection connection)
    {
        await using (connection.ConfigureAwait(false))
        {
            var request = TftpMasqueRequest.Build(
                context.Url.IdnHost, port, proxy, context.Http?.UserAgent, proxyCredentialEncoding);
            var limits = new TftpTimeLimits(context, startTimestamp);
            var events = new TftpMasqueEvents(context.Events, context.Url.IdnHost, proxy, limits.RequestSchedule());
            events.TunnelRequested(connected.ApplicationProtocol, TftpMasqueRequest.FormatAuthority(context.Url.IdnHost, port), request);
            using var deadline = new CancellationTokenSource(limits.ConnectTimeLeft(), context.TimeProvider);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, deadline.Token);
            try
            {
                await connection.WriteAsync(request, linked.Token).ConfigureAwait(false);
                await connection.FlushAsync(linked.Token).ConfigureAwait(false);
                return await TftpMasqueReply.ReadAsync(connection, events, linked.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!context.CancellationToken.IsCancellationRequested)
            {
                events.Failed(ProxyReplyTimedOutMessage);
                return TransferResult.Failure(CurlExitCode.OperationTimedOut, ProxyReplyTimedOutMessage);
            }
            catch (OperationCanceledException cancelled)
            {
                cancelled.Data[CancelledClosingLineDataKey] = TftpTransferEvents.ClosingLine(connected.ConnectionNumber);
                throw;
            }
        }
    }
}
