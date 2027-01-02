using System.Net;
using System.Runtime.CompilerServices;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    private async ValueTask<ConnectResult> ConnectThroughProxyAsync(
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint proxy,
        long started,
        CancellationToken cancellationToken)
    {
        var firstHop = FirstHopTo(proxy);
        var headOutput = target.Events as IConnectReplyHeadWritingEvents;
        (target, var httpsConnect) = TracingTunnelFilters(target, proxy, firstHop);
        var result = await ConnectThroughProxyTracedAsync(target, destination, proxy, new ProxyRoute(firstHop, headOutput, started), cancellationToken).ConfigureAwait(false);
        ReportHttpsConnectFailure(httpsConnect, result);
        return result;
    }

    /// <summary>
    /// Gives a failure that came after the TCP connect, such as a refused CONNECT, a failed SOCKS
    /// handshake or a refused TLS handshake, the timings the connector took before it, so
    /// <c>%{time_namelookup}</c> and <c>%{time_connect}</c> report them as curl does (STD-145);
    /// a success, and a failure that already carries timings, as they are.
    /// </summary>
    private static ConnectResult WithTimingsWhenFailedWithout(ConnectResult result, ConnectTimings timings) =>
        result.Connection is not null || result.Timings is not null
            ? result
            : ConnectResult.Failed(result.ExitCode, result.ErrorMessage!, timings, result.ConnectionNumber, result.ProxyConnectResponseCode, result.LastSocketError, result.ProxyError, result.ConnectReplyHeadersStored, result.ProxyConnectHeaderBytes).WithTcpConnectedBeforeFailure(result.IsTcpConnectedBeforeFailure).WithEndPointsBeforeFailure(result.LocalEndPointBeforeFailure, result.RemoteEndPointBeforeFailure).WithPeerCertificates(result.PeerCertificates).WithProxyAuthorizationSent(result.ProxyAuthorizationSent).WithProxyRefusingChallenges(result.ProxyRefusingChallenges);

    /// <summary>
    /// Awaits <paramref name="dial" />; a cancellation, such as the connect limit passing after
    /// the proxy resolved, leaves as a <see cref="CanceledAfterResolveException" /> carrying
    /// <paramref name="timings" />, so the timeout's failure reports <c>%{time_namelookup}</c> (STD-145),
    /// and what the cancellation carried of an open connection (<see cref="ConnectResult.CarriedBy" />).
    /// </summary>
    private static async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> CarryingTimingsIfCanceledAsync(
        ValueTask<(ConnectResult? Result, string? RedialAuthorization)> dial,
        ConnectTimings timings)
    {
        try
        {
            return await dial.ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled)
        {
            var carrying = new CanceledAfterResolveException(timings, canceled);
            carrying.Data[ConnectTimings.CarriedOnCancellationKey] = timings;
            if (ConnectResult.CarriedBy(canceled) is { } carried)
            {
                carrying.Data[ConnectResult.TcpConnectedOnCancellationKey] = carried;
            }

            carrying.Data[AwaitingConnectReplyKey] = canceled.Data[AwaitingConnectReplyKey];

            throw carrying;
        }
    }

    /// <summary>
    /// A cancellation that came after the name resolved, carrying the timings taken until then.
    /// </summary>
    private sealed class CanceledAfterResolveException(ConnectTimings timings, OperationCanceledException canceled)
        : OperationCanceledException(canceled.Message, canceled, canceled.CancellationToken)
    {
        public ConnectTimings Timings { get; } = timings;
    }

    private readonly record struct ProxyRoute(ProxyEndpoint FirstHop, IConnectReplyHeadWritingEvents? HeadOutput, long Started)
    {
        /// <summary>
        /// Gets a value indicating whether a CONNECT-UDP reply must be <c>101</c> upgrading to <c>connect-udp</c>
        /// (RFC 9298 section 3.3), as an extension tunnel requires; QUIC through a proxy takes curl 8.22.0's wider
        /// answer (<see cref="HttpProxyTunnelReply.OpensUdpTunnel" />).
        /// </summary>
        public bool RequiresUpgradeReply { get; init; }

        /// <summary>Gets the running count of the CONNECT-UDP reply heads' bytes, as <see cref="TunnelRequest.ReplyHeadBytes" /> is a CONNECT's.</summary>
        public StrongBox<long> ReplyHeadBytes { get; } = new();

        /// <summary>Gets what the last CONNECT-UDP reply said, as <see cref="TunnelRequest.LastWrittenReply" /> does of a CONNECT's.</summary>
        public StrongBox<(int StatusCode, int HeaderCount)> LastWrittenReply { get; } = new();

        /// <summary>Gets whether a TCP connection to the proxy of a CONNECT-UDP was opened, which curl counts in <c>%{num_connects}</c>.</summary>
        public StrongBox<bool> ProxyConnected { get; } = new();
    }

    private async ValueTask<ConnectResult> ConnectThroughProxyTracedAsync(
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint proxy,
        ProxyRoute route,
        CancellationToken cancellationToken)
    {
        var (firstHop, headOutput, started) = route;
        // A proxy reached through ConnectTarget.OpenFirstHop is looked up at the far side, never here.
        var (addresses, exitCode, message) = target.OpenFirstHop is null
            ? await ResolveProxyAsync(firstHop, target, target.Events, cancellationToken).ConfigureAwait(false)
            : ([], CurlExitCode.Ok, null);
        if (message is not null)
        {
            return ConnectResult.Failed(exitCode, message);
        }

        var nameResolved = timeProvider.GetTimestamp();
        var authenticatorEvents = new SspiFailureRecordingTransferEvents(target.Events);
        var (proxyAuthorization, answersChallenge, holdsNonce) = await CreateFirstConnectAuthorizationAsync(target, destination, proxy, authenticatorEvents, cancellationToken).ConfigureAwait(false);
        var repeatsKeptAnswer = new StrongBox<bool>(target.ProxyDigestStaysAvailable && answersChallenge);
        var reconnects = 0;
        var replyHeadBytes = new StrongBox<long>();
        var lastWrittenReply = new StrongBox<(int StatusCode, int HeaderCount)>();
        var holdsDigestNonce = new StrongBox<bool>(holdsNonce);
        var unansweredChallenges = new StrongBox<IReadOnlyList<string>>([]);
        while (true)
        {
            // A 407 answered on a connection the proxy closes is sent again on a new one, as
            // curl 8.21.0 connects again ("Connect me again please", BL-602 Notes).
            var (result, redialAuthorization) = await CarryingTimingsIfCanceledAsync(
                DialAndOpenThroughProxyAsync(
                    addresses,
                    new TunnelRequest(target, destination, proxy, started, nameResolved, answersChallenge, authenticatorEvents) { HeadOutput = headOutput, ReplyHeadBytes = replyHeadBytes, LastWrittenReply = lastWrittenReply, HoldsDigestNonce = holdsDigestNonce, RepeatsKeptAnswer = repeatsKeptAnswer, UnansweredChallenges = unansweredChallenges },
                    proxyAuthorization,
                    cancellationToken),
                new ConnectTimings(started, nameResolved, null, null)).ConfigureAwait(false);
            if (result is not null)
            {
                var ended = WithTimingsWhenFailedWithout(result, new ConnectTimings(started, nameResolved, timeProvider.GetTimestamp(), null)).WithReconnectCount(RedialsThatConnected(reconnects, unansweredChallenges.Value!));
                var (statusCode, headerCount) = lastWrittenReply.Value;
                return WithChallengesNeverAnswered(ended, unansweredChallenges.Value!, new ConnectReply(statusCode, headerCount, replyHeadBytes.Value));
            }

            target.Events.ReportInfo(ConnectTunnelVerboseLines.ConnectAgain);
            if (++reconnects > MaxProxyReconnects)
            {
                return ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server");
            }

            proxyAuthorization = redialAuthorization;
            answersChallenge = true;
        }
    }

    // curl counts a redial that connected, whatever became of its CONNECT (BL-7706). One whose answer never left did not
    // connect, so it is not counted (BL-7644).
    private static int RedialsThatConnected(int reconnects, IReadOnlyList<string> unanswered) =>
        unanswered.Count > 0 ? reconnects - 1 : reconnects;

    // A 407 whose answer never left, connecting again having failed, ended the tunnel too, so the handle's next transfer
    // answers it (BL-7641). curl 8.24.0 still reports that 407's status, header lines and bytes, and counts the
    // connection it came on (BL-7644).
    private static ConnectResult WithChallengesNeverAnswered(ConnectResult ended, IReadOnlyList<string> unanswered, ConnectReply reply) =>
        unanswered.Count > 0
            ? ended.WithConnectReply(reply.StatusCode, reply.HeaderCount, reply.HeadBytes)
                .WithTcpConnectedBeforeFailure(true)
                .WithProxyRefusingChallenges(unanswered)
            : ended;

    // The first CONNECT's Proxy-Authorization, whether it answers an earlier 407, as a kept credential or a kept challenge's
    // answer does, and whether the handle already holds the proxy's Digest nonce (BL-7609).
    private async ValueTask<(string? Authorization, bool AnswersChallenge, bool HoldsDigestNonce)> CreateFirstConnectAuthorizationAsync(
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint proxy,
        SspiFailureRecordingTransferEvents authenticatorEvents,
        CancellationToken cancellationToken)
    {
        // A credential kept from an earlier CONNECT answers that one's challenge already, as a stale or refused one shows.
        var kept = KeptProxyAuthorization(target, destination, proxy, authenticatorEvents);

        // curl makes this value as it builds the CONNECT, after "CONNECT: no ALPN negotiated", so what its making
        // reports waits until then (measured, BL-7103).
        authenticatorEvents.HoldInfoLines();
        if (kept is not null)
        {
            return (kept, true, false);
        }

        var made = await CreateProxyAuthorizationAsync(destination, proxy, target.ProxyChallengesKept, authenticatorEvents, cancellationToken).ConfigureAwait(false);
        var answersKeptChallenges = target.ProxyChallengesKept.Count > 0 && made is not null;
        return (made, answersKeptChallenges, answersKeptChallenges && IsDigest(made));
    }

    // The Basic or Digest value of an earlier tunnel of this transfer, sent at once, a Digest one with its nonce counted
    // on (curl 8.24.0, BL-7509). NTLM and Negotiate values belong to their connection and are not sent again.
    private string? KeptProxyAuthorization(ConnectTarget target, ConnectDestination destination, ProxyEndpoint proxy, ITransferEvents events) =>
        target.ProxyAuthorizationKept is { } kept && (kept.StartsWith("Basic ", StringComparison.Ordinal) || kept.StartsWith("Digest ", StringComparison.Ordinal))
            ? ProxyAuthenticator.RepeatAuthorization(ProxyAuthRequestOf(destination, proxy) with { Events = events }, kept)
            : null;

    // curl 8.21.0's DNS filter resolves the proxy it dials first (measured, BL-1181 Notes). Through
    // a plain HTTP proxy its setup filter writes happy eyeballing to proxy
    // before the first Trying (measured, BL-1193 Notes), through an HTTPS proxy too (BL-1255 Notes). Through a SOCKS proxy it eyeballs to origin,
    // the SOCKS proxy it dials (measured, BL-1254 Notes). An https:// origin's ALPN connect filter
    // goes around them as for a direct connect, its added line first (measured, BL-1254 Notes).
    private (ConnectTarget Target, HttpsConnectFilterTraceEvents? HttpsConnect) TracingTunnelFilters(ConnectTarget target, ProxyEndpoint proxy, ProxyEndpoint firstHop)
    {
        var peer = IsSocks(proxy) ? SetupFilterTraceEvents.ToOrigin : SetupFilterTraceEvents.ToProxy;
        var (events, httpsConnect) = SetupAndDnsFilterEvents(
            target.Events,
            IsHttpsOrigin(target),
            TracesSetupFilter,
            below => DnsFilterTraceEvents.Start(below, firstHop.Host, firstHop.Port, addressFamily, KindOfResolver is DohDnsResolver),
            below => new SetupFilterTraceEvents(below, firstHop.Host, firstHop.Port, peer),
            firstAttempt: TakeFirstHttpsConnectAttempt(target));
        return (target with { Events = events }, httpsConnect);
    }

    private static bool IsSocks(ProxyEndpoint proxy) =>
        proxy.Kind is ProxyKind.Socks4 or ProxyKind.Socks4a or ProxyKind.Socks5 or ProxyKind.Socks5Hostname;

    /// <summary>
    /// The proxy a connect to <paramref name="target" /> tunnels through: its own
    /// <see cref="ConnectTarget.Proxy" />, else the <see cref="PreProxy" /> for a forward proxy,
    /// which is opened as a SOCKS tunnel to the forward proxy (BL-614), else none.
    /// </summary>
    private ProxyEndpoint? TunnelProxyOf(ConnectTarget target) =>
        target.Proxy ?? (target.IsForwardProxy ? PreProxy : null);

    /// <summary>
    /// The proxy <paramref name="proxy" /> is reached through: the <see cref="PreProxy" /> for an
    /// HTTP or HTTPS proxy when there is one, as curl 8.21.0 opens the SOCKS connection first and
    /// speaks to the HTTP proxy inside it (measured, BL-614); else the proxy itself.
    /// </summary>
    private ProxyEndpoint FirstHopTo(ProxyEndpoint proxy) =>
        PreProxy is { } socks && proxy.Kind is ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https ? socks : proxy;
}
