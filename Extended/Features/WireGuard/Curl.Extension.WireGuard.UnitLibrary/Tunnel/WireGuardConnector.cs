using System.Net;
using System.Net.Sockets;
using Curl.Extension.WireGuard.Configuration;
using Curl.Extension.WireGuard.IpStack;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>
/// Opens each connection of a transfer inside a WireGuard tunnel (ADR-1159): the peer that cryptokey routing picks for
/// the target address, the tunnel to it, which every connection to that peer shares (ADR-1862), and a user-space TCP
/// connection through it; curl's TLS handshake runs over that for a TLS target (ADR-1055). A host name is resolved by DNS over TCP through
/// the tunnel to the configuration's first <c>DNS</c> address (ADR-1161), never by the system resolver. A SOCKS proxy or
/// a <c>CONNECT</c> tunnel is run by curl's connector over a connection to the proxy inside the tunnel, and
/// <c>--connect-to</c> and <c>--resolve</c> change the address connected to (ADR-2027).
/// </summary>
/// <param name="configuration">The wg-quick configuration.</param>
/// <param name="tunnels">The open tunnels.</param>
/// <param name="tlsProvider">The TLS provider curl built from the option group's TLS options; <see langword="null" /> refuses a TLS target.</param>
/// <param name="httpOverTlsApplicationProtocols">What curl's connector offers through ALPN for <c>https</c>; <see langword="null" /> offers <c>http/1.1</c> alone.</param>
/// <param name="quicConnector">
/// Curl's connector, whose QUIC dialer opens its UDP through the hook's datagram connector and so through the tunnel
/// (ADR-1163), and which runs a proxy exchange over the tunnel (ADR-2027); <see langword="null" /> refuses QUIC and a proxy.
/// </param>
/// <param name="routing">What <c>--connect-to</c> and <c>--resolve</c> ask for; with <see langword="null" />, neither was given.</param>
internal sealed class WireGuardConnector(
    WireGuardConfiguration configuration,
    WireGuardSharedTunnels tunnels,
    ITlsProvider? tlsProvider = null,
    IReadOnlyList<string>? httpOverTlsApplicationProtocols = null,
    IConnector? quicConnector = null,
    TunnelRouting? routing = null) : IConnector
{
    /// <summary>wg-quick's MTU when the configuration names none.</summary>
    public const int DefaultMtu = 1420;

    private static readonly IReadOnlyList<string> Http11Only = ["http/1.1"];

    /// <inheritdoc />
    public IReadOnlyList<string> HttpOverTlsApplicationProtocols => httpOverTlsApplicationProtocols ?? Http11Only;

    /// <summary>Opens a QUIC connection through curl's connector, whose datagrams the tunnel carries (ADR-1163).</summary>
    /// <param name="target">The target.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>Curl's connector's result, or a refusal without one.</returns>
    public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Proxy is { } proxy)
        {
            return MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, ProxyRefusal(target, proxy));
        }

        try
        {
            return quicConnector is null
                ? MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "QUIC through the WireGuard tunnel needs curl's connector")
                : await quicConnector.ConnectMultiplexedAsync(target, cancellationToken).ConfigureAwait(false);
        }
        catch (WireGuardTunnelDnsFailureException exception)
        {
            return MultiplexedConnectResult.Failed(exception.Failure.ExitCode, exception.Failure.ErrorMessage!);
        }
    }

    /// <summary>Opens a session on a QUIC connection through curl's connector, so its pool shares the connection (ADR-1163).</summary>
    /// <param name="target">The target.</param>
    /// <param name="openSession">Opens the session on the connection.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>Curl's connector's result, or a refusal without one.</returns>
    public async ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Proxy is { } proxy)
        {
            return ConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, ProxyRefusal(target, proxy));
        }

        try
        {
            return quicConnector is null
                ? ConnectResult.Failed(CurlExitCode.CouldntConnect, "QUIC through the WireGuard tunnel needs curl's connector")
                : await quicConnector.ConnectMultiplexedSessionAsync(target, openSession, cancellationToken).ConfigureAwait(false);
        }
        catch (WireGuardTunnelDnsFailureException exception)
        {
            return exception.Failure;
        }
    }

    /// <inheritdoc />
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        TunnelRouting routes = routing ?? TunnelRouting.None;
        if (target.Proxy is not { } proxy)
        {
            return await OpenAsync(routes.Routed(target), cancellationToken).ConfigureAwait(false);
        }

        if (TunnelRouting.ProxyRefusal("--wireguard", target, proxy) is { } refusal)
        {
            return ConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, refusal);
        }

        // curl's connector runs the proxy exchange over the connection OpenFirstHop opens through the tunnel (ADR-2027).
        return quicConnector is null
            ? ConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, ProxyRefusal(target, proxy))
            : await quicConnector.ConnectAsync(
                target with { OpenFirstHop = (host, port, token) => OpenAsync(new ConnectTarget(routes.Resolved(host, port), port, UseTls: false) { Events = target.Events, DiagnosticLog = target.DiagnosticLog }, token) },
                cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<ConnectResult> OpenAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        if (target.UseTls && tlsProvider is null)
        {
            return ConnectResult.Failed(CurlExitCode.NotBuiltIn, "TLS through the WireGuard tunnel is not built in");
        }

        return IPAddress.TryParse(target.Host.Trim('[', ']'), out IPAddress? destination)
            ? await ConnectToAsync(destination, target, cancellationToken).ConfigureAwait(false)
            : await ResolveAndConnectAsync(target, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gives what the handshake for <paramref name="target" /> offers through ALPN: for an <c>https://</c> forward
    /// proxy the target's own list or else <c>http/1.1</c> (BL-7255); for an origin the target's own list or else
    /// <see cref="HttpOverTlsApplicationProtocols" /> under an <c>https</c> pool scheme, and nothing for any other.
    /// </summary>
    /// <param name="target">The target whose handshake is about to run.</param>
    /// <returns>The protocols to offer, in preference order.</returns>
    internal IReadOnlyList<string> ApplicationProtocolsFor(ConnectTarget target) =>
        target.IsForwardProxy
            ? target.ApplicationProtocols ?? Http11Only
            : string.Equals(target.PoolScheme, "https", StringComparison.OrdinalIgnoreCase)
                ? target.ApplicationProtocols ?? HttpOverTlsApplicationProtocols
                : [];

    private static string ProxyRefusal(ConnectTarget target, ProxyEndpoint proxy) =>
        $"--wireguard cannot go through the proxy {proxy.Host}:{proxy.Port}, so {target.Host} port {target.Port} is not connected to";

    private static ConnectResult Unresolved(ConnectTarget target) =>
        ConnectResult.Failed(CurlExitCode.CouldntResolveHost, $"Could not resolve host: {target.Host}");

    private static IPAddress? AddressOrNull(string text) => IPAddress.TryParse(text, out IPAddress? address) ? address : null;

    private static async ValueTask<byte[]?> ReadExactlyAsync(IConnection connection, int count, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[count];
        for (int filled = 0; filled < count;)
        {
            int read = await connection.ReadAsync(buffer.AsMemory(filled), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return null;
            }

            filled += read;
        }

        return buffer;
    }

    /// <summary>
    /// Resolves the target's host name by DNS over TCP to the configuration's first <c>DNS</c> address, through the
    /// tunnel (ADR-1161), then connects to the first address of the answer; the system resolver is never asked.
    /// </summary>
    private async ValueTask<ConnectResult> ResolveAndConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        TunnelResolution resolution = await ResolveThroughTunnelAsync(target.Host, cancellationToken).ConfigureAwait(false);
        return resolution.Address is null
            ? resolution.Failure ?? Unresolved(target)
            : await ConnectToAsync(resolution.Address, target, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resolves <paramref name="host" /> by DNS over TCP to the configuration's first <c>DNS</c> address through the
    /// tunnel (ADR-1161), giving the first address of the answer.
    /// </summary>
    /// <param name="host">The host name.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>
    /// The address; no address and no failure when there is no DNS server to ask or no answer; or the failure to reach
    /// the DNS server through the tunnel, which is a connect failure and not an unresolved name.
    /// </returns>
    internal async ValueTask<TunnelResolution> ResolveThroughTunnelAsync(string host, CancellationToken cancellationToken)
    {
        IPAddress? server = configuration.Interface.DnsServers.Select(AddressOrNull).FirstOrDefault(address => address is not null);
        return server is null ? new TunnelResolution(null, null) : await ResolveAsync(server, host, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Asks <paramref name="server" /> for <paramref name="host" />'s A record, or AAAA when the interface has no IPv4 address.</summary>
    private async ValueTask<TunnelResolution> ResolveAsync(IPAddress server, string host, CancellationToken cancellationToken)
    {
        ushort type = configuration.Interface.Addresses.Any(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
            ? WireGuardDnsMessage.AddressType
            : WireGuardDnsMessage.Ipv6AddressType;
        byte[] idBytes = new byte[2];
        tunnels.Random.GetBytes(idBytes);
        ushort id = BitConverter.ToUInt16(idBytes);
        byte[] query;
        try
        {
            query = WireGuardDnsMessage.EncodeQuery(id, host, type);
        }
        catch (ArgumentException)
        {
            return new TunnelResolution(null, null);
        }

        ConnectTarget dnsTarget = new(server.ToString(), WireGuardDnsMessage.Port, false);
        ConnectResult opened = await ConnectToAsync(server, dnsTarget, cancellationToken).ConfigureAwait(false);
        return opened.Connection is { } connection
            ? await ExchangeAsync(connection, dnsTarget, query, id, type, cancellationToken).ConfigureAwait(false)
            : new TunnelResolution(null, opened);
    }

    internal static async ValueTask<TunnelResolution> ExchangeAsync(IConnection connection, ConnectTarget dnsTarget, byte[] query, ushort id, ushort type, CancellationToken cancellationToken)
    {
        await using (connection.ConfigureAwait(false))
        {
            try
            {
                await connection.WriteAsync(query, cancellationToken).ConfigureAwait(false);
                await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
                byte[]? length = await ReadExactlyAsync(connection, 2, cancellationToken).ConfigureAwait(false);
                byte[]? response = length is null ? null : await ReadExactlyAsync(connection, (length[0] << 8) | length[1], cancellationToken).ConfigureAwait(false);
                return new TunnelResolution(response is null ? null : WireGuardDnsMessage.AddressesIn(response, id, type).FirstOrDefault(), null);
            }
            catch (Exception exception) when (IsTunnelFailure(exception))
            {
                return new TunnelResolution(null, Unreachable(dnsTarget, exception));
            }
        }
    }

    private async ValueTask<ConnectResult> ConnectToAsync(IPAddress destination, ConnectTarget target, CancellationToken cancellationToken)
    {
        WireGuardPeer? peer = WireGuardRoute.PeerFor(configuration.Peers, destination);
        IPAddress? source = WireGuardRoute.SourceFor(configuration.Interface.Addresses, destination);
        return peer is null || source is null
            ? ConnectResult.Failed(CurlExitCode.CouldntConnect, $"Failed to connect to {target.Host} port {target.Port}: no WireGuard peer's AllowedIPs and interface Address cover it")
            : await ConnectThroughAsync(peer, source, new IPEndPoint(destination, target.Port), target, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Tells whether <paramref name="exception" /> is the tunnel not being reachable: a timeout, or an I/O or socket failure.</summary>
    internal static bool IsTunnelFailure(Exception exception) => exception is TimeoutException or IOException or SocketException;

    private static ConnectResult Unreachable(ConnectTarget target, Exception exception) =>
        ConnectResult.Failed(CurlExitCode.CouldntConnect, $"Failed to connect to {target.Host} port {target.Port} through the WireGuard tunnel: {exception.Message}");

    private ushort MaximumSegmentSizeFor(IPAddress destination) =>
        (ushort)((configuration.Interface.Mtu ?? DefaultMtu) - (destination.AddressFamily == AddressFamily.InterNetwork ? 40 : 60));

    private async ValueTask<ConnectResult> ConnectThroughAsync(WireGuardPeer peer, IPAddress source, IPEndPoint destination, ConnectTarget target, CancellationToken cancellationToken)
    {
        WireGuardTunnelPort port;
        try
        {
            port = await tunnels.OpenPortAsync(configuration.Interface, peer, IpPacketCodec.TcpProtocol, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsTunnelFailure(exception))
        {
            return Unreachable(target, exception);
        }

        Exception failure;
        try
        {
            return await ConnectOverAsync(port, new IPEndPoint(source, port.Number), destination, target, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        await port.DisposeAsync().ConfigureAwait(false);
        return IsTunnelFailure(failure) ? Unreachable(target, failure) : throw failure;
    }

    private async ValueTask<ConnectResult> ConnectOverAsync(WireGuardTunnelPort port, IPEndPoint local, IPEndPoint destination, ConnectTarget target, CancellationToken cancellationToken)
    {
        Stream stream = await UserSpaceTcpClient.ConnectAsync(port, local, destination, MaximumSegmentSizeFor(destination.Address), tunnels.TimeProvider, cancellationToken).ConfigureAwait(false);
        WireGuardConnection connection = new(stream, port, destination);
        return target.UseTls
            ? await tlsProvider!.TrustedFor(target).AuthenticateAsClientAsync(connection, TlsServerNameOf(target), target.Events, ApplicationProtocolsFor(target), cancellationToken).ConfigureAwait(false)
            : ConnectResult.Connected(connection);
    }

    private static string TlsServerNameOf(ConnectTarget target) => target.TlsServerName ?? target.Host;
}
