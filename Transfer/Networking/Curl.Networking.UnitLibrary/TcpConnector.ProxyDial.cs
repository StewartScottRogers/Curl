using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// Dials the proxy and opens the tunnel through it, sending
    /// <paramref name="proxyAuthorization" /> on the first CONNECT: the connect's result, or
    /// <see langword="null" /> with the <c>Proxy-Authorization</c> to send on a new connection
    /// when the proxy challenged and closed this one.
    /// </summary>
    private async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> DialAndOpenThroughProxyAsync(
        IReadOnlyList<IPAddress> addresses,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var (dialed, failure) = await DialProxyThroughFirstHopAsync(addresses, tunnel, cancellationToken).ConfigureAwait(false);
        if (dialed is null)
        {
            return (failure, null);
        }

        return await OpenThroughProxyKindAsync(dialed, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Dials the first hop to the <paramref name="tunnel" />'s proxy and, when that hop is the pre-proxy, opens its
    /// SOCKS tunnel to the proxy: a connection that reaches the proxy, or the failure with nothing left open.
    /// </summary>
    private async ValueTask<(DialedSocket? Dialed, ConnectResult? Failure)> DialProxyThroughFirstHopAsync(
        IReadOnlyList<IPAddress> addresses,
        TunnelRequest tunnel,
        CancellationToken cancellationToken)
    {
        var (target, proxy) = (tunnel.Target, tunnel.Proxy);
        var firstHop = FirstHopTo(proxy);
        var (dialed, failure) = target.OpenFirstHop is { } open
            ? await OpenFirstHopThroughAsync(open, firstHop, cancellationToken).ConfigureAwait(false)
            : await DialFirstHopOrFailAsync(addresses, tunnel, firstHop, cancellationToken).ConfigureAwait(false);
        if (dialed is null)
        {
            return (null, failure);
        }

        if (!ReferenceEquals(firstHop, proxy)
            && await OpenSocksHopAsync(dialed, target, new ConnectDestination(proxy.Host, proxy.Port, IsMapped: false, ParseError: null), firstHop, cancellationToken).ConfigureAwait(false) is { } preProxyFailure)
        {
            return (null, preProxyFailure);
        }

        return (dialed, null);
    }

    private async ValueTask<(DialedSocket? Dialed, ConnectResult? Failure)> DialFirstHopOrFailAsync(
        IReadOnlyList<IPAddress> addresses,
        TunnelRequest tunnel,
        ProxyEndpoint firstHop,
        CancellationToken cancellationToken)
    {
        var (dialed, lastDialError, lastBindFailure) = await DialFirstHopAsync(addresses, firstHop, tunnel.Target, cancellationToken).ConfigureAwait(false);
        return dialed is null
            ? (null, ProxyDialFailure(tunnel, firstHop, lastDialError, lastBindFailure))
            : (dialed, null);
    }

    // The target's own opener reaches the first hop: a connection with no end points of this computer's, or its failure as it is.
    private static async ValueTask<(DialedSocket? Dialed, ConnectResult? Failure)> OpenFirstHopThroughAsync(
        Func<string, int, CancellationToken, ValueTask<ConnectResult>> open,
        ProxyEndpoint firstHop,
        CancellationToken cancellationToken)
    {
        var opened = await open(firstHop.Host, firstHop.Port, cancellationToken).ConfigureAwait(false);
        return opened.Connection is { } connection
            ? (new DialedSocket(connection, null, firstHop.Host, null, UnixSocketRemoteIp: firstHop.Host), null)
            : (null, opened);
    }

    // Dials the Unix domain socket the first hop names, else the first of its addresses that answers.
    private ValueTask<(DialedSocket? Dialed, SocketError LastError, LocalBindFailure? LastBindFailure)> DialFirstHopAsync(
        IReadOnlyList<IPAddress> addresses,
        ProxyEndpoint firstHop,
        ConnectTarget target,
        CancellationToken cancellationToken) =>
        firstHop.UnixSocketPath is { } socketPath
            ? DialProxyUnixSocketAsync(socketPath, firstHop.Host, target, cancellationToken)
            : DialFirstReachableAsync(addresses, firstHop.Port, firstHop.Host, target, cancellationToken);

    /// <summary>
    /// The failure of a dial that reached no address of the first hop. Through a pre-proxy curl
    /// 8.21.0 names the HTTP proxy as what it failed to reach (measured, BL-614).
    /// </summary>
    private ConnectResult ProxyDialFailure(TunnelRequest tunnel, ProxyEndpoint firstHop, SocketError lastDialError, LocalBindFailure? lastBindFailure)
    {
        var (target, _, proxy, started, nameResolved, _, _) = tunnel;
        var elapsedMilliseconds = (long)timeProvider.GetElapsedTime(nameResolved).TotalMilliseconds;
        return DialFailure(
            target.Events,
            lastDialError,
            lastBindFailure,
            new ConnectTimings(started, nameResolved, null, null),
            FailedToConnectOverProxy(target, proxy, firstHop, elapsedMilliseconds, DialFailureText(lastBindFailure)));
    }

    // curl's closing line of a connect that dialled a proxy's first hop: it names the destination, or through a pre-proxy the proxy.
    private static string FailedToConnectOverProxy(ConnectTarget target, ProxyEndpoint proxy, ProxyEndpoint firstHop, long elapsedMilliseconds, string reason)
    {
        var reached = ReferenceEquals(firstHop, proxy) ? $"{target.Host}:{target.Port}" : $"{proxy.Host}:{proxy.Port}";
        return $"Failed to connect to {reached} over proxy {firstHop.Host} after {elapsedMilliseconds} ms: {reason}";
    }

    /// <summary>
    /// Opens the tunnel over the socket dialled to the proxy the way its kind does: CONNECT in the
    /// clear or over TLS to an HTTP or HTTPS proxy, a SOCKS handshake to any other.
    /// </summary>
    private async ValueTask<(ConnectResult? Result, string? RedialAuthorization)> OpenThroughProxyKindAsync(
        DialedSocket dialed,
        TunnelRequest tunnel,
        string? proxyAuthorization,
        CancellationToken cancellationToken)
    {
        var (target, destination, proxy, started, nameResolved, _, _) = tunnel;
        if (proxy.Kind is ProxyKind.Https)
        {
            return await OpenTunnelOverTlsAsync(dialed, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false);
        }

        if (proxy.Kind is ProxyKind.Http or ProxyKind.Http10)
        {
            return await OpenPlainTunnelAsync(dialed, tunnel, proxyAuthorization, cancellationToken).ConfigureAwait(false);
        }

        return (await OpenSocksTunnelAsync(dialed, target, destination, proxy, new ConnectTimings(started, nameResolved, 0, null), cancellationToken).ConfigureAwait(false), null);
    }

    /// <summary>
    /// What a CONNECT tunnel is opened for: the target, the destination named in the CONNECT,
    /// the proxy, the connect's start and lookup timestamps, and whether the first CONNECT's
    /// <c>Proxy-Authorization</c> answers a <c>407</c> the proxy sent on a connection it closed,
    /// rather than being the value made before any challenge, and the events the proxy
    /// authenticator reports to, which keep its first SSPI failure for the tunnel's (BL-1033).
    /// </summary>
    private sealed record TunnelRequest(
        ConnectTarget Target,
        ConnectDestination Destination,
        ProxyEndpoint Proxy,
        long Started,
        long NameResolved,
        bool AuthorizationAnswersChallenge,
        SspiFailureRecordingTransferEvents AuthenticatorEvents)
    {
        /// <summary>
        /// Gets the transfer's header output for the CONNECT reply heads: the target's events as
        /// given, before any trace filter wrapped them, when they take the heads.
        /// </summary>
        public IConnectReplyHeadWritingEvents? HeadOutput { get; init; }

        /// <summary>
        /// Gets the running count of the CONNECT reply heads' bytes, every reply on every
        /// connection the tunnel was asked for, shared by the redials, which curl 8.21.0 adds to
        /// <c>%{size_header}</c> (upstream test1288, BL-2010).
        /// </summary>
        public StrongBox<long> ReplyHeadBytes { get; init; } = new();

        /// <summary>
        /// Gets the last status code a reply carried and the header count of the last reply curl wrote a line of, shared by
        /// the redials, which curl still reports as <c>%{http_connect}</c> and <c>%{num_headers}</c> when a later
        /// CONNECT fails with no status, or no line, of its own (STD-168, BL-7581).
        /// </summary>
        public StrongBox<(int StatusCode, int HeaderCount)> LastWrittenReply { get; init; } = new();

        /// <summary>
        /// Gets whether a CONNECT or CONNECT-UDP for this tunnel was answered with Digest, shared by the redials: curl
        /// then holds the proxy's nonce, and a further Digest challenge without <c>stale=true</c> ends the tunnel,
        /// whatever was sent last (curl 8.24.0, BL-7549).
        /// </summary>
        public StrongBox<bool> HoldsDigestNonce { get; init; } = new();

        /// <summary>
        /// Gets whether the next <c>407</c>, the first CONNECT's, is answered by sending the kept answer once more
        /// (<see cref="ConnectTarget.ProxyDigestStaysAvailable" />), shared by the redials; the first <c>407</c> ends it (BL-7609).
        /// </summary>
        public StrongBox<bool> RepeatsKeptAnswer { get; init; } = new();

        /// <summary>
        /// Gets the <c>Proxy-Authenticate</c> values of a <c>407</c> whose answer waits for a new connection, shared by the
        /// redials; empty once a CONNECT is sent again. Left over when connecting again fails (BL-7641).
        /// </summary>
        public StrongBox<IReadOnlyList<string>> UnansweredChallenges { get; init; } = new([]);
    }
}
