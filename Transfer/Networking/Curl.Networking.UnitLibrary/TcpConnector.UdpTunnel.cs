using System.Net;
using System.Runtime.ExceptionServices;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// QUIC through an HTTP or HTTPS proxy, as curl 8.22.0 runs it (BL-942): a CONNECT-UDP tunnel
/// (RFC 9298) opened over the proxy connection, QUIC carried inside it as HTTP Datagram
/// capsules (RFC 9297, <see cref="CapsuleDatagramChannel" />).
/// </summary>
public sealed partial class TcpConnector
{
    /// <summary>
    /// Gives the proxy a QUIC connect to <paramref name="target" /> tunnels through with
    /// CONNECT-UDP: its own HTTP or HTTPS proxy, or <see langword="null" /> for none or a SOCKS
    /// one, which the HTTP handler refuses before connecting (ADR-0223).
    /// </summary>
    private static ProxyEndpoint? UdpTunnelProxyOf(ConnectTarget target) =>
        target.Proxy is { Kind: ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https } proxy ? proxy : null;

    /// <summary>
    /// Opens a QUIC connection to <paramref name="target" /> through <paramref name="proxy" />:
    /// the <c>--connect-to</c> mapping as a direct connect takes it (the target is not
    /// resolved: the proxy reaches it), the proxy resolved and dialled, its TLS handshake for an
    /// HTTPS proxy, the CONNECT-UDP request and the proxy's reply, then the QUIC handshake over
    /// the tunnel. The tunnel's part is bounded by <c>--connect-timeout</c> as a TCP connect's
    /// is, the handshake as a direct QUIC connect's is.
    /// </summary>
    private async ValueTask<MultiplexedConnectResult> ConnectMultiplexedThroughProxyAsync(
        ConnectTarget target,
        ProxyEndpoint proxy,
        QuicDialer dialer,
        CancellationToken cancellationToken)
    {
        // The [SETUP] and [HTTPS-CONNECT] filters go around the tunnel and the QUIC connect as around
        // a direct one, eyeballing to the proxy; the reply head goes to the output the target's
        // events were before they wrapped them (measured, BL-1320 Notes).
        var headOutput = target.Events as IConnectReplyHeadWritingEvents;
        var (traced, httpsConnect, attempt) = QuicConnectionFilters(target, proxy);
        var route = new ProxyRoute(proxy, headOutput, timeProvider.GetTimestamp());
        var result = await CarryingConnectUdpReplyAsync(ConnectMultiplexedThroughProxyTracedAsync(traced, route, dialer, cancellationToken), route).ConfigureAwait(false);
        if (result.Connection is null)
        {
            ReportHttpsConnectAttemptFailure(httpsConnect, attempt, result.ExitCode);
        }

        return result;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The tunnel opens as <see cref="ConnectMultiplexedAsync" /> opens one for QUIC through an HTTP or HTTPS proxy:
    /// the <c>--connect-to</c> mapping, the proxy resolved and dialled (through the pre-proxy when there is one, as for a CONNECT tunnel, BL-7107), its TLS
    /// handshake for an HTTPS proxy, the CONNECT-UDP request with its <c>-v</c> lines and the proxy's reply, bounded by <c>--connect-timeout</c>. The
    /// channel carries each datagram as a <c>DATAGRAM</c> capsule (<see cref="CapsuleDatagramChannel" />) and takes the
    /// connection's number. Through a SOCKS5 or SOCKS5h proxy the datagrams go through its UDP relay instead
    /// (<see cref="OpenSocks5UdpAssociationAsync" />, BL-6469). A target with no HTTP, HTTPS or SOCKS5 proxy fails with
    /// exit 7 and opens nothing.
    /// </remarks>
    public async ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Proxy is { Kind: ProxyKind.Socks5 or ProxyKind.Socks5Hostname } socks)
        {
            return await OpenSocks5UdpAssociationAsync(target, socks, cancellationToken).ConfigureAwait(false);
        }

        if (UdpTunnelProxyOf(target) is not { } proxy)
        {
            return DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, $"A UDP tunnel to {target.Host}:{target.Port} needs an HTTP, HTTPS or SOCKS5 proxy");
        }

        var route = new ProxyRoute(FirstHopTo(proxy), target.Events as IConnectReplyHeadWritingEvents, timeProvider.GetTimestamp()) { RequiresUpgradeReply = true };
        var (tunnel, _, failure) = await OpenUdpTunnelWithinConnectLimitAsync(target, route, cancellationToken).ConfigureAwait(false);
        return tunnel is null
            ? DatagramOpenResult.Failed(failure!.ExitCode, failure.ErrorMessage!)
            : DatagramOpenResult.Opened(tunnel.Channel).WithConnectionNumber(TakeConnectionNumber());
    }

    /// <summary>
    /// Awaits <paramref name="connecting" /> and puts what the proxy replied to its CONNECT-UDPs on its result, whether the
    /// connect succeeded or failed, or on what its cancellation carries once the proxy was connected: the status, the bytes
    /// and the header lines that curl 8.24.0 gives as <c>%{http_connect}</c>, <c>%{size_header}</c> and <c>%{num_headers}</c>,
    /// and that a connection to the proxy was open, which it counts in <c>%{num_connects}</c> with or without a reply
    /// (measured on Windows and Linux, BL-7587, BL-7598).
    /// </summary>
    private static async ValueTask<MultiplexedConnectResult> CarryingConnectUdpReplyAsync(ValueTask<MultiplexedConnectResult> connecting, ProxyRoute route)
    {
        try
        {
            var result = await connecting.ConfigureAwait(false);
            var (statusCode, headerCount) = route.LastWrittenReply.Value;
            return result
                .WithConnectReply(statusCode, headerCount, route.ReplyHeadBytes.Value)
                .WithTcpConnectedBeforeFailure(result.Connection is null && route.ProxyConnected.Value);
        }
        catch (OperationCanceledException canceled) when (route.ProxyConnected.Value)
        {
            var (statusCode, headerCount) = route.LastWrittenReply.Value;
            canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] =
                ConnectResult.Failed(CurlExitCode.OperationTimedOut, canceled.Message, null, 0, statusCode, connectReplyHeadersStored: headerCount, proxyConnectHeaderBytes: route.ReplyHeadBytes.Value);
            throw;
        }
    }

    private async ValueTask<MultiplexedConnectResult> ConnectMultiplexedThroughProxyTracedAsync(
        ConnectTarget target,
        ProxyRoute route,
        QuicDialer dialer,
        CancellationToken cancellationToken)
    {
        var (tunnel, destination, failure) = await OpenUdpTunnelWithinConnectLimitAsync(target, route, cancellationToken).ConfigureAwait(false);
        if (tunnel is null)
        {
            return failure!;
        }

        var request = new QuicDialRequest(
            target,
            destination.Host,
            destination.Port,
            [tunnel.ProxyEndPoint.Address],
            route.Started,
            tunnel.NameResolved,
            QuicConnectTimeout,
            TakeConnectionNumber(),
            IsConnectLimitMaxTime: IsConnectLimitMaxTime)
        { GivenConnectTimeout = GivenConnectTimeout };
        return await dialer.DialThroughTunnelAsync(request, tunnel.Channel, tunnel.ProxyEndPoint, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Everything a connect through a CONNECT-UDP tunnel does before its first datagram: the <c>--resolve</c> entries,
    /// the <c>--connect-to</c> mapping and the tunnel opened within <c>--connect-timeout</c>, with the destination the
    /// tunnel goes to, or the failure with curl's exit code and message.
    /// </summary>
    private async ValueTask<(UdpTunnel? Tunnel, ConnectDestination Destination, MultiplexedConnectResult? Failure)> OpenUdpTunnelWithinConnectLimitAsync(
        ConnectTarget target,
        ProxyRoute route,
        CancellationToken cancellationToken)
    {
        var started = route.Started;
        LoadResolveEntriesUnlessLoaded(target.Events);
        var destination = DestinationOf(target);
        if ((_resolveOverrides.ParseError ?? destination.ParseError) is { } parseError)
        {
            return (null, destination, MultiplexedConnectResult.Failed(_resolveOverrides.ParseFailureCodeWith(destination), parseError));
        }

        var connectLimit = ConnectTimeoutOrDefault(connectTimeout);
        using var timeout = new CancellationTokenSource(connectLimit, timeProvider);
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var (opened, failure) = await OpenUdpTunnelAsync(target, destination, route, limited.Token).ConfigureAwait(false);
            return (opened, destination, failure);
        }
        catch (OperationCanceledException canceled) when (IsEndedByConnectLimit(timeout, started, connectLimit))
        {
            var message = ConnectLimitMessage(canceled, route.ProxyConnected.Value, TimedOutMilliseconds(started, connectLimit));
            target.Events.ReportInfo(message);
            return (null, destination, MultiplexedConnectResult.Failed(CurlExitCode.OperationTimedOut, message));
        }
    }

    /// <summary>
    /// Resolves the <paramref name="route" />'s first hop, reaches the target's proxy through it, secures that when it is an
    /// HTTPS proxy, and opens the CONNECT-UDP tunnel to <paramref name="destination" /> through it: the
    /// tunnel, or the failure with curl 8.22.0's exit code and message.
    /// </summary>
    private async ValueTask<(UdpTunnel? Tunnel, MultiplexedConnectResult? Failure)> OpenUdpTunnelAsync(
        ConnectTarget target,
        ConnectDestination destination,
        ProxyRoute route,
        CancellationToken cancellationToken)
    {
        var (firstHop, _, started) = route;
        var proxy = target.Proxy!;
        var (addresses, exitCode, message) = await ResolveProxyAsync(firstHop, target, QuicResolveFailureEvents(target), cancellationToken).ConfigureAwait(false);
        if (message is not null)
        {
            return (null, MultiplexedConnectResult.Failed(exitCode, message));
        }

        var nameResolved = timeProvider.GetTimestamp();
        var request = new TunnelRequest(target, destination, proxy, started, nameResolved, false, new SspiFailureRecordingTransferEvents(target.Events)) { ReplyHeadBytes = route.ReplyHeadBytes, LastWrittenReply = route.LastWrittenReply };
        var proxyAuthorization = await CreateProxyAuthorizationAsync(destination, proxy, [], request.AuthenticatorEvents, cancellationToken).ConfigureAwait(false);
        for (var reconnects = 0; ; reconnects++)
        {
            var (tunnel, failure, redialAuthorization) = await DialAndRequestUdpTunnelAsync(addresses, request, route, proxyAuthorization, cancellationToken).ConfigureAwait(false);
            if (redialAuthorization is null)
            {
                return (tunnel, failure);
            }

            // A 407 answered on a connection the proxy closes is sent again on a new one, as a CONNECT's is.
            target.Events.ReportInfo(ConnectTunnelVerboseLines.ConnectAgain);
            if (reconnects >= MaxProxyReconnects)
            {
                return (null, MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server"));
            }

            proxyAuthorization = redialAuthorization;
            request = request with { AuthorizationAnswersChallenge = true };
        }
    }

    /// <summary>
    /// Dials the proxy once, through the pre-proxy when there is one, secures it and sends the CONNECT-UDP request with
    /// <paramref name="proxyAuthorization" />: the tunnel or the failure, or the
    /// <c>Proxy-Authorization</c> the same request is to be sent with on a new connection.
    /// </summary>
    private async ValueTask<(UdpTunnel? Tunnel, MultiplexedConnectResult? Failure, string? RedialAuthorization)> DialAndRequestUdpTunnelAsync(
        IReadOnlyList<IPAddress> addresses,
        TunnelRequest request,
        ProxyRoute route,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var (target, proxy) = (request.Target, request.Proxy);
        var (dialed, failed) = await DialProxyThroughFirstHopAsync(addresses, request, cancellationToken).ConfigureAwait(false);
        if (dialed is null)
        {
            return (null, MultiplexedConnectResult.Failed(failed!.ExitCode, failed.ErrorMessage!), null);
        }

        route.ProxyConnected.Value = true;
        target.ReportPhase(ConnectPhase.HandshakingOverTcp);
        var (connection, speaksHttp2, tlsFailure) = await SecureUdpTunnelProxyAsync(dialed, target, proxy, cancellationToken).ConfigureAwait(false);
        if (connection is null)
        {
            return (null, tlsFailure, null);
        }

        target.ReportPhase(ConnectPhase.AwaitingConnectReply);
        var (tunnelConnection, replyFailure, redialAuthorization) = await RequestTunnelOverProxyAsync(connection, speaksHttp2, request, route, proxyAuthorization, cancellationToken).ConfigureAwait(false);

        if (replyFailure is not null || redialAuthorization is not null)
        {
            return (null, replyFailure, redialAuthorization);
        }

        target.ReportPhase(ConnectPhase.HandshakingOverTcp);

        // A pre-proxy behind a Unix domain socket has no address of its own; it is on this machine.
        var remoteEndPoint = dialed.RemoteEndPoint ?? new IPEndPoint(IPAddress.Loopback, route.FirstHop.Port);
        return (new UdpTunnel(new CapsuleDatagramChannel(tunnelConnection!, remoteEndPoint, dropsUnknownCapsules: route.RequiresUpgradeReply, reportInfo: target.Events.ReportInfo, isOverHttp2: speaksHttp2), remoteEndPoint, request.NameResolved), null, null);
    }

    // The CONNECT-UDP on the proxy's connection: an extended CONNECT on HTTP/2, else the HTTP/1.1 upgrade request. The
    // connection that carries the capsules, or the failure, or the Proxy-Authorization to dial again with.
    private async ValueTask<(IConnection? Tunnel, MultiplexedConnectResult? Failure, string? RedialAuthorization)> RequestTunnelOverProxyAsync(
        IConnection connection,
        bool speaksHttp2,
        TunnelRequest request,
        ProxyRoute route,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        if (speaksHttp2)
        {
            var (tunnel, failure) = await OpenHttp2UdpTunnelAsync(connection, request, proxyAuthorization, cancellationToken).ConfigureAwait(false);
            return (tunnel, failure, null);
        }

        var (replyFailure, redialAuthorization) = await RequestUdpTunnelAsync(connection, request, route, proxyAuthorization, cancellationToken).ConfigureAwait(false);
        return (connection, replyFailure, redialAuthorization);
    }

    /// <summary>
    /// The connection the CONNECT-UDP request goes on: the dialled one to an HTTP proxy, the
    /// proxy's TLS stream to an HTTPS proxy, its handshake run as the CONNECT path runs it and
    /// followed by curl 8.22.0's <c>CONNECT-UDP:</c> ALPN line (measured, BL-942), which an HTTP
    /// proxy's connection writes too. Under <see cref="TracesSetupFilter" /> the setup filter adds
    /// the tunnel filter first, after the HTTPS proxy's SSL filter, as for a CONNECT tunnel
    /// (measured through an HTTP proxy, BL-1320 Notes).
    /// </summary>
    private async ValueTask<(IConnection? Connection, bool SpeaksHttp2, MultiplexedConnectResult? Failure)> SecureUdpTunnelProxyAsync(
        DialedSocket dialed,
        ConnectTarget target,
        ProxyEndpoint proxy,
        CancellationToken cancellationToken)
    {
        if (proxy.Kind != ProxyKind.Https)
        {
            ReportSetupFilterAdded(target.Events, HttpProxyTunnelFilterAddedLine);
            target.Events.ReportInfo("CONNECT-UDP: no ALPN negotiated");
            return (dialed.Connection, false, null);
        }

        ReportSetupFilterAdded(target.Events, HttpsProxySslFilterAddedLine);
        ReportSetupFilterAdded(target.Events, HttpProxyTunnelFilterAddedLine);
        var secured = await AuthenticateAsync(_proxyTlsProvider, dialed.Connection, proxy.Host, target, TlsSessionPeerOfProxy(proxy, dialed), isProxy: true, applicationProtocols: _proxyTunnelOptions.ProxyHttp2 ? HttpApplicationProtocols.H2ThenHttp11 : HttpApplicationProtocols.Http11Only, cancellationToken).ConfigureAwait(false);
        if (secured.Connection is null)
        {
            return (null, false, MultiplexedConnectResult.Failed(secured.ExitCode, secured.ErrorMessage!));
        }

        target.Events.ReportInfo(secured.ApplicationProtocol is { } agreed
            ? $"CONNECT-UDP: '{agreed}' negotiated"
            : "CONNECT-UDP: no ALPN negotiated");
        return (secured.Connection, secured.ApplicationProtocol == Http2ApplicationProtocol, null);
    }

    private void ReportSetupFilterAdded(ITransferEvents events, string addedLine)
    {
        if (TracesSetupFilter)
        {
            events.ReportInfo(addedLine);
        }
    }

    /// <summary>
    /// Sends the CONNECT-UDP request with the pre-emptive <c>Proxy-Authorization</c> and reads
    /// the proxy's reply, whose head goes to the header output as a CONNECT reply's does:
    /// <see langword="null" /> once a <c>101</c> or <c>2xx</c> opened the tunnel, reported as
    /// <c>CONNECT-UDP phase completed for HTTP proxy</c> and <c>CONNECT-UDP tunnel established,
    /// response &lt;n&gt;</c>; else the connection is disposed and the failure returned - exit 56
    /// for a reply curl gives up on, exit 7 <c>CONNECT-UDP tunnel failed, response &lt;n&gt;</c>
    /// for any other status, also reported as <c>-v</c> repeats it (measured, BL-942).
    /// </summary>
    private async ValueTask<(MultiplexedConnectResult? Failure, string? RedialAuthorization)> RequestUdpTunnelAsync(
        IConnection connection,
        TunnelRequest request,
        ProxyRoute route,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var target = request.Target;
        var answersChallenge = request.AuthorizationAnswersChallenge;
        while (true)
        {
            var (reply, exception) = await ExchangeUdpTunnelRequestAsync(connection, request, route, proxyAuthorization, cancellationToken).ConfigureAwait(false);
            if (OpenedUdpTunnel(reply, exception, route))
            {
                EndProxyAuthorization(proxyAuthorization);
                target.Events.ReportInfo("CONNECT-UDP phase completed for HTTP proxy");
                target.Events.ReportInfo($"CONNECT-UDP tunnel established, response {reply.StatusCode}");
                return (null, null);
            }

            // A 407 is answered as a CONNECT's is (--proxy-digest, --proxy-anyauth, NTLM): on this connection
            // when the reply leaves it reusable, else on a new one.
            var (answer, onThisConnection, answerFailure) = await AnswerUdpTunnelRefusalAsync(connection, (reply, exception), request, (proxyAuthorization, answersChallenge), cancellationToken).ConfigureAwait(false);
            if (answer is null || !onThisConnection)
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                exception?.Throw();
                return (UdpTunnelFailureUnlessRedialed(target, reply, answer, answerFailure), answer);
            }

            proxyAuthorization = answer;
            answersChallenge = true;
        }
    }

    private static bool OpenedUdpTunnel(HttpProxyTunnelReply reply, ExceptionDispatchInfo? exception, ProxyRoute route) =>
        exception is null && (route.RequiresUpgradeReply ? reply.UpgradesToConnectUdp : reply.OpensUdpTunnel);

    /// <summary>
    /// Answers the refusal of a CONNECT-UDP as <see cref="AnswerProxyChallengeAsync" /> answers a CONNECT's: nothing
    /// when the exchange threw.
    /// </summary>
    private ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> AnswerUdpTunnelRefusalAsync(
        IConnection connection,
        (HttpProxyTunnelReply Reply, ExceptionDispatchInfo? Exception) exchange,
        TunnelRequest request,
        (string? Sent, bool AnswersChallenge) authorization,
        CancellationToken cancellationToken) =>
        exchange.Exception is null
            ? AnswerProxyChallengeAsync(connection, exchange.Reply, request, authorization.Sent, authorization.AnswersChallenge, negotiate: null, cancellationToken)
            : ValueTask.FromResult<(string?, bool, ConnectResult?)>((null, false, null));

    /// <summary>
    /// The failure of a CONNECT-UDP that did not open a tunnel and has no answer to try: the
    /// authenticator's own <paramref name="answerFailure" /> when it gave one, else the reply's own exit code for one
    /// curl gives up on, exit 7 <c>CONNECT-UDP tunnel failed, response &lt;n&gt;</c> for any other
    /// status, also reported as <c>-v</c> repeats it (measured, BL-942), or exit 22 when <c>-f</c> fails the
    /// transfer on it, as for a CONNECT (measured with curl 8.24.0, BL-7587).
    /// </summary>
    private static MultiplexedConnectResult? UdpTunnelFailureUnlessRedialed(ConnectTarget target, HttpProxyTunnelReply reply, string? redialAuthorization, ConnectResult? answerFailure)
    {
        if (redialAuthorization is not null)
        {
            return null;
        }

        if (answerFailure is not null)
        {
            return MultiplexedConnectResult.Failed(answerFailure.ExitCode, answerFailure.ErrorMessage!);
        }

        if (reply.FailureMessage is { } failureMessage)
        {
            ConnectTunnelVerboseLines.ReportReplyFailure(target.Events, reply);
            return MultiplexedConnectResult.Failed(reply.FailureExitCode, failureMessage);
        }

        var (exitCode, message) = RefusalOf(target, "CONNECT-UDP", reply.StatusCode, reply.DrewAuthenticationProblem);
        if (message != HttpResponseCodeSaidError)
        {
            target.Events.ReportInfo(message);
        }

        return MultiplexedConnectResult.Failed(exitCode, message);
    }

    /// <summary>
    /// Writes the CONNECT-UDP request and reads the reply, its head written to the header
    /// output the route carries: the reply, or what was thrown along the way. <c>-v</c> shows
    /// <c>Establishing HTTP proxy UDP tunnel to &lt;host&gt;:&lt;port&gt;</c>, the request head and
    /// the reply's header lines, as curl 8.22.0 writes them (measured, BL-1320 Notes).
    /// </summary>
    private async ValueTask<(HttpProxyTunnelReply Reply, ExceptionDispatchInfo? Exception)> ExchangeUdpTunnelRequestAsync(
        IConnection connection,
        TunnelRequest tunnel,
        ProxyRoute route,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        try
        {
            var (proxy, headOutput) = (tunnel.Proxy, route.HeadOutput);
            var (events, destination) = (tunnel.Target.Events, tunnel.Destination);
            events.ReportInfo($"Establishing HTTP proxy UDP tunnel to {HttpProxyTunnel.FormatAuthority(destination.Host, destination.Port)}");
            var request = HttpProxyTunnel.BuildConnectUdpRequest(destination.Host, destination.Port, proxy, _proxyTunnelOptions, proxyAuthorization);
            events.ReportRequestHeader(request);
            await connection.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
            var reply = await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp: true, ignoresHeaderLinesWithoutColon: IgnoresHeaderLinesWithoutColon(tunnel.Target), cancellationToken).ConfigureAwait(false);
            reply = reply with { DrewAuthenticationProblem = DrawsAuthenticationProblem(reply, tunnel, proxyAuthorization) };
            var storedHead = ConnectTunnelVerboseLines.UnfoldedHead(reply.Head.Span);
            CountReplyHead(tunnel, reply, storedHead.Length);
            ConnectTunnelVerboseLines.ReportReplyHead(events, reply.Head.Span, RefusedSchemes(reply, tunnel, proxyAuthorization), reply.StatusCode, forConnectUdp: true);
            if (headOutput is not null && storedHead.Length > 0)
            {
                await headOutput.WriteConnectReplyHeadAsync(storedHead, cancellationToken).ConfigureAwait(false);
            }

            return (reply, null);
        }
        catch (Exception exception)
        {
            MarkIfCanceledAwaitingConnectReply(exception);
            await KeepCutShortReplyHeadAsync(exception, tunnel, route.HeadOutput, forConnectUdp: true).ConfigureAwait(false);
            return (default, ExceptionDispatchInfo.Capture(exception));
        }
    }

    /// <summary>
    /// An open CONNECT-UDP tunnel: the datagram channel it carries, the proxy's address, and
    /// when the proxy's name was resolved.
    /// </summary>
    private sealed record UdpTunnel(CapsuleDatagramChannel Channel, IPEndPoint ProxyEndPoint, long NameResolved);
}
