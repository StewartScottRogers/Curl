using System.Net;
using System.Runtime.ExceptionServices;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// Opens the tunnel through a plain HTTP proxy after saying no ALPN was negotiated, as both
    /// builds of curl 8.21.0 do on every dial, before the CONNECT's lines (measured, BL-863, BL-1145).
    /// </summary>
    /// <remarks>
    /// The setup filter's line adding the tunnel filter and the tunnel's
    /// <see cref="HttpProxyTunnelTrace" /> lines go around it, each when traced (measured, BL-1193 Notes).
    /// </remarks>
    private ValueTask<(ConnectResult? Result, string? RedialAuthorization)> OpenPlainTunnelAsync(
        DialedSocket dialed,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var events = tunnel.Target.Events;
        var trace = new HttpProxyTunnelTrace(TracesHttpProxyFilter, TracesH1ProxyFilter);
        if (TracesSetupFilter)
        {
            events.ReportInfo(HttpProxyTunnelFilterAddedLine);
        }

        trace.ReportConnecting(events);
        events.ReportInfo(ConnectTunnelVerboseLines.NoAlpnNegotiated);
        trace.ReportSubfilterInstalled(events);
        return OpenTunnelAsync(dialed with { TunnelTrace = trace }, trace, tunnel, proxyAuthorization, cancellationToken);
    }

    private async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> OpenTunnelOverTlsAsync(
        DialedSocket dialed,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        tunnel = tunnel with { Target = tunnel.Target with { Events = new SharedTrustAnchorNotingTransferEvents(tunnel.Target.Events) } };

        // The setup filter adds the proxy's SSL filter and the tunnel filter once the socket
        // connected, and the HTTP proxy filter polls its CONNECT before, during and after the
        // proxy's handshake (measured, BL-1255 Notes; the poll rounds fixed, ADR-0357).
        var events = tunnel.Target.Events;
        var trace = new HttpProxyTunnelTrace(TracesHttpProxyFilter, TracesH1ProxyFilter);
        if (TracesSetupFilter)
        {
            events.ReportInfo(HttpsProxySslFilterAddedLine);
            events.ReportInfo(HttpProxyTunnelFilterAddedLine);
        }

        trace.ReportConnecting(events);
        var sslTrace = new SslFilterTrace(SslProxyFilterName, TracesSslProxyFilter, trace);
        sslTrace.ReportConnecting(events);

        // curl 8.21.0 verifies the proxy against its own host name and reports a failed
        // handshake to it with the same exit code and message as one to a target (measured).
        // It verifies with the --proxy-* TLS options, not -k or --cacert, so the proxy's own
        // provider runs this handshake (ADR-0061). It offers http/1.1 through ALPN whatever the
        // HTTP version options say, and none under --no-alpn (measured on both builds, ADR-0190);
        // under --proxy-http2 it offers h2,http/1.1 (measured, BL-1413 Notes, ADR-0408).
        var proxyApplicationProtocols = _proxyTunnelOptions.ProxyHttp2 ? HttpApplicationProtocols.H2ThenHttp11 : HttpApplicationProtocols.Http11Only;
        var securedProxy = await AuthenticateProxyAsync(dialed, tunnel, proxyApplicationProtocols, cancellationToken).ConfigureAwait(false);
        sslTrace.ReportFinished(events, securedProxy);
        if (securedProxy.Connection is not { } proxyConnection)
        {
            return (securedProxy, null);
        }

        // Both builds say what the proxy's ALPN agreed before the CONNECT, with and without
        // --no-alpn (measured, BL-872); the proxy's SSL filter answers the tunnel's ALPN query first
        // (measured, BL-1287 Notes).
        sslTrace.ReportAlpnQueried(events, securedProxy.ApplicationProtocol);
        events.ReportInfo(securedProxy.ApplicationProtocol is { } agreed
            ? $"CONNECT: '{agreed}' negotiated"
            : ConnectTunnelVerboseLines.NoAlpnNegotiated);
        if (securedProxy.ApplicationProtocol == Http2ApplicationProtocol)
        {
            tunnel.AuthenticatorEvents.ReleaseHeldInfoLines();
            return (await OpenHttp2TunnelAsync(dialed with { Connection = proxyConnection }, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false), null);
        }

        trace.ReportSubfilterInstalled(events);

        // CONNECT and the target's TLS run over the proxy's TLS; the socket's local end point stays.
        var securedDialed = dialed with { Connection = proxyConnection, TunnelTrace = trace };
        return await OpenTunnelAsync(securedDialed, trace, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false);
    }

    // The HTTPS proxy's handshake. A time limit that ends it is curl's "Connection timed out after N milliseconds", the TCP
    // connection being open (measured with curl 8.24.0, BL-7551).
    private async ValueTask<ConnectResult> AuthenticateProxyAsync(DialedSocket dialed, TunnelRequest tunnel, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken)
    {
        tunnel.Target.ReportPhase(ConnectPhase.HandshakingOverTcp);
        try
        {
            return await AuthenticateAsync(_proxyTlsProvider, dialed.Connection, tunnel.Proxy.Host, tunnel.Target, TlsSessionPeerOfProxy(tunnel.Proxy, dialed), isProxy: true, applicationProtocols, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled)
        {
            MarkCanceledOverOpenProxyConnection(ExceptionDispatchInfo.Capture(canceled), dialed);
            throw;
        }
    }

    /// <summary>
    /// Sends CONNECT with <paramref name="proxyAuthorization" /> and, when the proxy answers
    /// <c>407</c> and the authenticator answers its challenge, sends it again with that answer,
    /// as curl 8.21.0 does (BL-602): on this connection when the reply leaves it reusable, else
    /// by returning the answer for a new one. A <c>407</c> to a CONNECT that sent a credential
    /// is answered only by a handshake of more than one leg - NTLM's Type 3 for its Type 2, a
    /// Negotiate context's next token (BL-604, ADR-0270) - and is else the tunnel's failure.
    /// </summary>
    private async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> OpenTunnelAsync(
        DialedSocket dialed,
        HttpProxyTunnelTrace trace,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var connection = dialed.Connection;
        var log = new NetworkDiagnosticLog(tunnel.Target.DiagnosticLog);
        var answersChallenge = tunnel.AuthorizationAnswersChallenge;
        var resendsOnSameConnection = false;
        while (true)
        {
            log.TunnelRequested(tunnel.Proxy, tunnel.Destination.Host, tunnel.Destination.Port);
            var (reply, exception, negotiate) = await RequestTunnelAsync(connection, tunnel, trace, proxyAuthorization, answersChallenge, resendsOnSameConnection, cancellationToken).ConfigureAwait(false);
            if (exception is null && reply.OpensTunnel)
            {
                var securing = SecureOpenedTunnelAsync(dialed, trace, tunnel, reply.StatusCode, proxyAuthorization, cancellationToken);
                var opened = await CarryingConnectReplyAsync(securing, dialed, new ConnectReply(reply.StatusCode, reply.HeaderCount, tunnel.ReplyHeadBytes.Value)).ConfigureAwait(false);
                return (opened.WithProxyAuthenticatedWithNegotiate(IsNegotiateValue(proxyAuthorization)).WithProxyAuthorizationSent(proxyAuthorization), null);
            }

            var (answer, onThisConnection, failure) = exception is null
                ? await AnswerProxyChallengeCarryingReplyAsync(dialed, reply, tunnel, proxyAuthorization, answersChallenge, negotiate, cancellationToken).ConfigureAwait(false)
                : (null, false, null);
            if (failure is not null)
            {
                await connection.DisposeAsync().ConfigureAwait(false);
                return (WithConnectReply(failure, dialed, new ConnectReply(reply.StatusCode, reply.HeaderCount, tunnel.ReplyHeadBytes.Value)).WithProxyAuthorizationSent(proxyAuthorization), null);
            }

            MarkCanceledAwaitingConnectReply(exception, dialed, tunnel);

            if (!onThisConnection)
            {
                HoldUnansweredChallenges(tunnel, answer, reply.ProxyAuthenticate);
                return await CloseUnopenedTunnelAsync(connection, dialed.LocalEndPoint, dialed.RemoteEndPoint, reply, proxyAuthorization, exception, answer, tunnel.AuthenticatorEvents.FirstSspiFailure, tunnel.Target, tunnel.ReplyHeadBytes.Value, tunnel.LastWrittenReply.Value, negotiate).ConfigureAwait(false);
            }

            proxyAuthorization = answer;
            answersChallenge = true;
            // Only a refusal that gave its body no length leaves the next read's reset worded as an aborted CONNECT (STD-494, STD-555).
            resendsOnSameConnection = !reply.HasBodyLength;
        }
    }

    // A 407 with an answer to send on a new connection stays unanswered until that connection sends it (BL-7641).
    private static void HoldUnansweredChallenges(TunnelRequest tunnel, string? answer, IReadOnlyList<string> challenges) =>
        tunnel.UnansweredChallenges.Value = answer is null ? [] : challenges;

    // Says on a cancellation that it came while the proxy's reply to a CONNECT was awaited, over an open TCP connection.
    private static void MarkCanceledAwaitingConnectReply(ExceptionDispatchInfo? exception, DialedSocket dialed, TunnelRequest tunnel)
    {
        if (exception?.SourceException is OperationCanceledException canceled)
        {
            var (statusCode, headerCount) = tunnel.LastWrittenReply.Value;
            var carried = ConnectResult.Failed(CurlExitCode.OperationTimedOut, canceled.Message);
            canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] = WithConnectReply(carried, dialed, new ConnectReply(statusCode, headerCount, tunnel.ReplyHeadBytes.Value));
            canceled.Data[AwaitingConnectReplyKey] = true;
        }
    }

    /// <summary>
    /// Answers the proxy's challenge as <see cref="AnswerProxyChallengeAsync" /> does; a cancellation while it
    /// reads the refusal's body, such as <c>-m</c> passing, carries the reply's status and the open connection, so the
    /// timeout's failure still reports <c>%{http_connect}</c> and counts the connection in <c>%{num_connects}</c> (STD-475).
    /// </summary>
    private async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> AnswerProxyChallengeCarryingReplyAsync(
        DialedSocket dialed,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        bool answersChallenge,
        ProxyNegotiateStep? negotiate,
        CancellationToken cancellationToken)
    {
        tunnel.Target.ReportPhase(ConnectPhase.HandshakingOverTcp);
        try
        {
            return await AnswerProxyChallengeAsync(dialed.Connection, reply, tunnel, proxyAuthorization, answersChallenge, negotiate, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled)
        {
            var carried = ConnectResult.Failed(CurlExitCode.OperationTimedOut, canceled.Message);
            canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] = WithConnectReply(carried, dialed, new ConnectReply(reply.StatusCode, reply.HeaderCount, tunnel.ReplyHeadBytes.Value));
            throw;
        }
    }

    /// <summary>
    /// Disposes the proxy connection whether CONNECT failed, could not be sent or read, or is
    /// to be sent again on a new connection; then rethrows, or returns the tunnel's failure, or
    /// <paramref name="redialAuthorization" /> for the new connection. The failure's message is
    /// <paramref name="firstSspiFailure" /> when the authenticator reported one, as curl
    /// 8.21.0's error buffer keeps the transfer's first <c>failf</c> (BL-1033).
    /// </summary>
    private static async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> CloseUnopenedTunnelAsync(
        IConnection connection,
        IPEndPoint? localEndPoint,
        IPEndPoint? remoteEndPoint,
        HttpProxyTunnelReply reply,
        string? proxyAuthorization,
        ExceptionDispatchInfo? exception,
        string? redialAuthorization,
        string? firstSspiFailure,
        ConnectTarget target,
        long headBytes,
        (int StatusCode, int HeaderCount) lastWrittenReply,
        ProxyNegotiateStep? negotiate)
    {
        await connection.DisposeAsync().ConfigureAwait(false);
        exception?.Throw();
        return redialAuthorization is null ? (TunnelFailure(reply, firstSspiFailure, target, headBytes, lastWrittenReply, negotiate is { Failed: true }).WithTcpConnectedBeforeFailure(true).WithEndPointsBeforeFailure(localEndPoint, remoteEndPoint).WithProxyAuthorizationSent(proxyAuthorization).WithProxyRefusingChallenges(RefusingChallengesOf(reply)), null) : (null, redialAuthorization);
    }

    // What the handle's next transfer is told of a tunnel a 407 ended (BL-7609).
    private static IReadOnlyList<string> RefusingChallengesOf(HttpProxyTunnelReply reply) =>
        reply.StatusCode == 407 ? reply.ProxyAuthenticate : [];

    /// <summary>
    /// Sends one CONNECT and reads the proxy's reply, whose complete head goes to the
    /// transfer's header output when its events take it (<see cref="IConnectReplyHeadWritingEvents" />),
    /// whatever the status, as curl 8.21.0 writes a <c>407</c>'s and a <c>403</c>'s too (BL-613 Notes).
    /// The CONNECT's <c>-v</c> lines, its request head and the reply's header lines go to the
    /// target's events as <see cref="ConnectTunnelVerboseLines" /> words them (BL-863).
    /// </summary>
    private async ValueTask<(HttpProxyTunnelReply Reply, ExceptionDispatchInfo? Exception, ProxyNegotiateStep? Negotiate)> RequestTunnelAsync(
        IConnection connection,
        TunnelRequest tunnel,
        HttpProxyTunnelTrace trace,
        string? proxyAuthorization,
        bool answersChallenge,
        bool resendsOnSameConnection,
        CancellationToken cancellationToken)
    {
        var head = new ConnectReplyHeadOutput(tunnel.HeadOutput);
        try
        {
            var destination = tunnel.Destination;
            var events = tunnel.Target.Events;
            tunnel.Target.ReportPhase(ConnectPhase.AwaitingConnectReply);
            tunnel.AuthenticatorEvents.ReleaseHeldInfoLines();
            ConnectTunnelVerboseLines.ReportBeforeConnect(events, ProxyAuthRequestOf(destination, tunnel.Proxy), proxyAuthorization, answersChallenge);
            trace.ReportSending(events);
            var request = HttpProxyTunnel.BuildConnectRequest(destination.Host, destination.Port, tunnel.Proxy, _proxyTunnelOptions, proxyAuthorization);
            events.ReportRequestHeader(request);
            tunnel.UnansweredChallenges.Value = [];
            if (await HttpProxyTunnelRequestSender.SendAsync(connection, request, cancellationToken).ConfigureAwait(false) is { } sendFailure)
            {
                return (sendFailure, null, null);
            }

            trace.ReportReceiving(events);
            var reply = await HttpProxyTunnel.ReadReplyAsync(connection, forConnectUdp: false, ignoresHeaderLinesWithoutColon: IgnoresHeaderLinesWithoutColon(tunnel.Target), resendsOnSameConnection, head, cancellationToken).ConfigureAwait(false);
            reply = ProxyConnectClosure.Judge(reply, request, proxyAuthorization, tunnel.HoldsDigestNonce.Value) with
            {
                DrewAuthenticationProblem = DrawsAuthenticationProblem(reply, tunnel, proxyAuthorization),
            };
            var storedHead = ConnectTunnelVerboseLines.UnfoldedHead(reply.Head.Span);
            CountReplyHead(tunnel, reply, storedHead.Length);
            var negotiate = await StepProxyNegotiateAsync(reply, tunnel, proxyAuthorization, answersChallenge, cancellationToken).ConfigureAwait(false);
            ConnectTunnelVerboseLines.ReportReplyHead(events, reply.Head.Span, RefusedSchemes(reply, tunnel, proxyAuthorization), reply.StatusCode, forConnectUdp: false, negotiate is null ? null : () => negotiate.Lines.ReportTo(tunnel.AuthenticatorEvents));
            ConnectTunnelVerboseLines.ReportReplyFailure(events, reply);
            trace.ReportResponse(events, reply.OpensTunnel);
            reply = await head.WriteRestAsync(storedHead, cancellationToken).ConfigureAwait(false) ?? reply;
            return (reply, null, negotiate);
        }
        catch (Exception exception)
        {
            await KeepCutShortReplyHeadAsync(exception, tunnel, head, forConnectUdp: false).ConfigureAwait(false);
            return (default, ExceptionDispatchInfo.Capture(exception), null);
        }
    }

    // Counts a reply's written lines: a reply with none leaves the counts of the one before it, and one whose first
    // line is refused leaves the status before it, for %{http_connect}, but not its header count (curl 8.24.0, BL-7581).
    private static void CountReplyHead(TunnelRequest tunnel, HttpProxyTunnelReply reply, int storedHeadBytes)
    {
        if (storedHeadBytes == 0)
        {
            return;
        }

        tunnel.ReplyHeadBytes.Value += storedHeadBytes;
        var statusCode = reply.StatusCode > 0 ? reply.StatusCode : tunnel.LastWrittenReply.Value.StatusCode;
        tunnel.LastWrittenReply.Value = (statusCode, reply.HeaderCount);
    }

    private static bool DrawsAuthenticationProblem(HttpProxyTunnelReply reply, TunnelRequest tunnel, string? sentAuthorization) =>
        ConnectTunnelVerboseLines.DrawsAuthenticationProblem(reply.StatusCode, reply.ProxyAuthenticate, sentAuthorization, tunnel.HoldsDigestNonce.Value);

    private static IReadOnlyList<string> RefusedSchemes(HttpProxyTunnelReply reply, TunnelRequest tunnel, string? sentAuthorization) =>
        reply.StatusCode == 407
            ? ConnectTunnelVerboseLines.RefusedSchemes(sentAuthorization, DigestStaleChallenge.IsOfferedIn(reply.ProxyAuthenticate), tunnel.HoldsDigestNonce.Value)
            : [];

    // curl 8.23.0 refuses a CONNECT reply's header line with no colon only for a transfer of the HTTP
    // family (http, https, ws, wss), exit 43; for any other scheme it skips the line and keeps the
    // tunnel (measured, STD-260).
    private static bool IgnoresHeaderLinesWithoutColon(ConnectTarget target) => !target.SpeaksHttp;

    /// <summary>
    /// Awaits <paramref name="securing" />, what runs inside an opened tunnel, and puts the proxy's
    /// <paramref name="reply" /> on its result, or on what a cancellation of it carries, so a TLS
    /// handshake that fails or times out inside the tunnel still reports <c>%{http_connect}</c> and
    /// counts the connection in <c>%{num_connects}</c>, as curl 8.22.0 does (STD-238).
    /// </summary>
    private static async ValueTask<ConnectResult> CarryingConnectReplyAsync(ValueTask<ConnectResult> securing, DialedSocket dialed, ConnectReply reply)
    {
        try
        {
            return WithConnectReply(await securing.ConfigureAwait(false), dialed, reply);
        }
        catch (OperationCanceledException canceled) when (ConnectResult.CarriedBy(canceled) is { } carried)
        {
            canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] = WithConnectReply(carried, dialed, reply);
            throw;
        }
    }

    /// <summary>
    /// Gives an opened tunnel's result carrying how many header lines the proxy's opening reply
    /// held, which curl 8.21.0 counts toward its 5000 response headers (measured, BL-1609 Notes),
    /// and how many bytes every reply head to the tunnel's CONNECTs held, which it adds to
    /// <c>%{size_header}</c> (BL-2010); a failed result, such as a refused TLS handshake inside
    /// the tunnel, also carrying the reply's status and that the proxy connection was open.
    /// </summary>
    private static ConnectResult WithConnectReply(ConnectResult secured, DialedSocket dialed, ConnectReply reply) =>
        secured.Connection is { } connection
            ? ConnectResult.Connected(
                connection,
                secured.Timings,
                secured.LocalEndPoint,
                secured.ProxyConnectResponseCode,
                secured.PeerCertificates,
                secured.IsReused,
                secured.ConnectionNumber,
                secured.ApplicationProtocol,
                secured.UnixSocketPath,
                secured.MappedHost,
                secured.MappedPort,
                reply.HeaderCount,
                reply.HeadBytes,
                lastSocketError: secured.LastSocketError)
                .WithTlsSessionPeer(secured.TlsSessionPeer)
            : ConnectResult.Failed(
                    secured.ExitCode,
                    secured.ErrorMessage!,
                    secured.Timings,
                    secured.ConnectionNumber,
                    reply.StatusCode,
                    secured.LastSocketError,
                    secured.ProxyError,
                    reply.HeaderCount,
                    reply.HeadBytes)
                .WithTcpConnectedBeforeFailure(true)
                .WithEndPointsBeforeFailure(dialed.LocalEndPoint, dialed.RemoteEndPoint)
                .WithProxyAuthorizationSent(secured.ProxyAuthorizationSent);

    /// <summary>
    /// The proxy's reply that opened a tunnel: its status, how many header lines it held, and the
    /// bytes of every reply head to the tunnel's CONNECTs.
    /// </summary>
    private readonly record struct ConnectReply(int StatusCode, int HeaderCount, long HeadBytes);
}
