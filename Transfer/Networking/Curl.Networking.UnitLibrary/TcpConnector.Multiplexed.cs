using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    private const string NotOverSocksProxy = "HTTP/3 is not supported over a SOCKS proxy";

    /// <inheritdoc />
    /// <remarks>
    /// <para>
    /// Without a <see cref="QuicDialer" /> this is the interface's answer: exit 7 <c>QUIC is not
    /// available on this connector</c>. With one, the <c>--resolve</c> entries load, a bad entry
    /// or matching <c>--connect-to</c> mapping fails with exit 49, and the (mapped) host resolves
    /// exactly as <see cref="ConnectAsync" /> resolves it, through the same DNS cache, <c>-4</c> or
    /// <c>-6</c> and <c>-v</c> lines, failing with exit 6 (ADR-0144 section 3). The addresses go
    /// to the <see cref="QuicDialer" /> with the connection's number, taken from the sequence
    /// <see cref="ConnectAsync" /> takes from.
    /// </para>
    /// <para>
    /// A <c>--connect-timeout</c> greater than zero bounds the handshakes; without one each
    /// handshake has QUIC's own 10 seconds (ADR-0144 section 5). An HTTP or HTTPS proxy on the
    /// target is tunnelled through with CONNECT-UDP, as curl 8.22.0 does (BL-942,
    /// <see cref="ConnectMultiplexedThroughProxyAsync" />); a SOCKS one is not used. Behind a pre-proxy the connect is
    /// refused before anything is dialled, exit 3 with a <c>-v</c> line, as curl 8.24.0 does (measured, ADR-1720).
    /// </para>
    /// <para>
    /// When the <see cref="QuicDialer" />'s channels go through a proxy that resolves host names
    /// (<see cref="IProxyDatagramConnector" />, <c>--masque</c>'s CONNECT-UDP), a host name is not resolved here:
    /// the proxy is handed the name, so a name the local resolver cannot find still reaches it (EXT-150, BL-6380).
    /// An IP literal goes the same way, so the proxy's refusal reaches the caller as its own exit code (EXT-151, BL-6412).
    /// </para>
    /// </remarks>
    public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (quicDialer is null)
        {
            return MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "QUIC is not available on this connector");
        }

        if (UdpTunnelProxyOf(target) is { } proxy)
        {
            return await ConnectMultiplexedOverSelectedProxyAsync(target, proxy, quicDialer, cancellationToken).ConfigureAwait(false);
        }

        var log = new NetworkDiagnosticLog(target.DiagnosticLog);
        var (traced, httpsConnect, attempt) = QuicConnectionFilters(target);
        var (request, failure) = await ResolveForQuicAsync(traced, cancellationToken).ConfigureAwait(false);
        if (request is null)
        {
            log.Failed(DiagnosticLogComponents.Quic, failure!.ExitCode, failure.ErrorMessage);
            ReportHttpsConnectAttemptFailure(httpsConnect, attempt, failure.ExitCode);
            return failure;
        }

        // The QUIC steps are logged around the dial, so Curl.Quic needs no diagnostic log (BL-920).
        log.QuicDialling(request.DestinationHost, request.Port, request.Addresses);
        // No addresses: the proxy resolves the name (EXT-150).
        var dialled = request.Addresses.Count == 0
            ? await quicDialer.DialByNameAsync(request, cancellationToken).ConfigureAwait(false)
            : await quicDialer.DialAsync(request, cancellationToken).ConfigureAwait(false);
        log.QuicDialled(request.DestinationHost, request.Port, dialled);
        if (dialled.Connection is null)
        {
            ReportHttpsConnectAttemptFailure(httpsConnect, attempt, dialled.ExitCode);
        }

        return dialled;
    }

    // Through the HTTP or HTTPS proxy, or the refusal curl gives when that proxy is itself behind a pre-proxy (ADR-1720).
    private ValueTask<MultiplexedConnectResult> ConnectMultiplexedOverSelectedProxyAsync(ConnectTarget target, ProxyEndpoint proxy, QuicDialer dialer, CancellationToken cancellationToken)
    {
        if (PreProxy is null)
        {
            return ConnectMultiplexedThroughProxyRedialingByHandAsync(target, proxy, dialer, cancellationToken);
        }

        target.Events.ReportInfo(NotOverSocksProxy);
        return ValueTask.FromResult(MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.UrlMalformat, NotOverSocksProxy));
    }

    // Everything ConnectMultiplexedAsync does before the QUIC dial: the --resolve entries, the
    // --connect-to mapping and the resolve, with ConnectAsync's failures for each.
    private ValueTask<(QuicDialRequest? Request, MultiplexedConnectResult? Failure)> ResolveForQuicAsync(
        ConnectTarget target,
        CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        LoadResolveEntriesUnlessLoaded(target.Events);
        var destination = DestinationOf(target);
        if ((_resolveOverrides.ParseError ?? destination.ParseError) is { } parseError)
        {
            ReportIllegalResolveAddress(target.Events);
            return ValueTask.FromResult<(QuicDialRequest?, MultiplexedConnectResult?)>((null, MultiplexedConnectResult.Failed(_resolveOverrides.ParseFailureCodeWith(destination), parseError)));
        }

        if (OnionAddress.IsRefused(destination.Host))
        {
            ReportOnionRefused(target.Events, destination);
            return ValueTask.FromResult<(QuicDialRequest?, MultiplexedConnectResult?)>((null, MultiplexedConnectResult.Failed(CurlExitCode.CouldntResolveHost, OnionAddress.RefusalMessage)));
        }

        return quicDialer!.ProxyResolvesHostNames
            ? ValueTask.FromResult<(QuicDialRequest?, MultiplexedConnectResult?)>((UnresolvedRequest(target, destination, started), null))
            : ResolveQuicDestinationAsync(target, destination, started, cancellationToken);
    }

    // --connect-timeout for a QUIC dial: none unless it is greater than zero.
    private TimeSpan? QuicConnectTimeout => connectTimeout > TimeSpan.Zero ? connectTimeout : null;

    // The request for a host name the proxy resolves (EXT-150, BL-6380): no addresses, and the name counted as
    // resolved at once, since nothing is looked up here.
    private QuicDialRequest UnresolvedRequest(ConnectTarget target, ConnectDestination destination, long started) =>
        new(
            target,
            destination.Host,
            destination.Port,
            [],
            started,
            timeProvider.GetTimestamp(),
            QuicConnectTimeout,
            TakeConnectionNumber(),
            LocalAddressChooser(),
            IsConnectLimitMaxTime)
        { IsMapped = destination.IsMapped, GivenConnectTimeout = GivenConnectTimeout };

    private static bool IsAnsweredWithoutALookUp(string host) => IPAddress.TryParse(host, out _) || IsLocalhost(host);

    private async ValueTask<(QuicDialRequest? Request, MultiplexedConnectResult? Failure)> ResolveQuicDestinationAsync(
        ConnectTarget target,
        ConnectDestination destination,
        long started,
        CancellationToken cancellationToken)
    {
        var failureEvents = QuicResolveFailureEvents(target);

        // Not cut off by a limit that has already passed, since nothing is waited for: curl's lines then name the address (BL-7279).
        var resolveCancellation = IsAnsweredWithoutALookUp(destination.Host) ? CancellationToken.None : cancellationToken;
        var ((addresses, failure), fromCache) = await ResolveNotingCacheAsync(destination.Host, destination.Port, target, failureEvents, resolveCancellation).ConfigureAwait(false);
        if (addresses.Count == 0)
        {
            var (exitCode, message) = ReportNotResolved(failureEvents, destination, CurlExitCode.CouldntResolveHost, failure, fromCache);
            return (null, MultiplexedConnectResult.Failed(exitCode, message));
        }

        return (new QuicDialRequest(
            target,
            destination.Host,
            destination.Port,
            addresses,
            started,
            timeProvider.GetTimestamp(),
            QuicConnectTimeout,
            TakeConnectionNumber(),
            LocalAddressChooser(),
            IsConnectLimitMaxTime)
        { HappyEyeballsTimeout = HappyEyeballsTimeout, IsMapped = destination.IsMapped, GivenConnectTimeout = GivenConnectTimeout }, null);
    }
}
