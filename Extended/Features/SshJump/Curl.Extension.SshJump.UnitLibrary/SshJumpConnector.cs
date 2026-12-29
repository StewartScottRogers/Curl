using Curl.Extension.Abstractions;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Ssh;

namespace Curl.Extension.SshJump;

/// <summary>
/// Opens every connection of a transfer through the SSH jump host (ADR-1167): curl's connector reaches the jump
/// host, <see cref="SshJumpSession" /> opens a <c>direct-tcpip</c> channel from there to the URL's host and port,
/// and a TLS target runs curl's TLS handshake over the channel, offering curl's ALPN list for an <c>https://</c>
/// one (ADR-1055, ADR-1066). SFTP and SCP run their own SSH session over the channel, as OpenSSH's
/// <c>ProxyJump</c> does. A SOCKS proxy or a <c>CONNECT</c> tunnel is run by curl's connector over a channel to the
/// proxy, and <c>--connect-to</c> and <c>--resolve</c> change the address the channel is asked for (ADR-2027); the
/// forward proxy of a plain <c>http://</c> URL is itself the target.
/// </summary>
/// <param name="jumpHost">The jump host.</param>
/// <param name="curlConnector">The connector curl would use, which reaches the jump host.</param>
/// <param name="services">The file system, environment, random numbers and agent the session draws on.</param>
/// <param name="hostKeyTrust">How the jump host's key is checked (ADR-1619); with <see langword="null" />, against <c>.ssh/known_hosts</c>.</param>
/// <param name="tlsProvider">
/// The TLS provider curl built from the option group's TLS options; with <see langword="null" />, a host that
/// hands none, a TLS target is refused as not built in.
/// </param>
/// <param name="routing">What <c>--connect-to</c> and <c>--resolve</c> ask for; with <see langword="null" />, neither was given.</param>
/// <param name="timeProvider">The clock a close of the tunnel waits on; <see cref="TimeProvider.System" /> when <see langword="null" />.</param>
internal sealed class SshJumpConnector(SshJumpHost jumpHost, IConnector curlConnector, SshJumpServices services, ITlsProvider? tlsProvider = null, SshJumpHostKeyTrust? hostKeyTrust = null, TunnelRouting? routing = null, TimeProvider? timeProvider = null) : IConnector
{
    /// <inheritdoc />
    public IReadOnlyList<string> HttpOverTlsApplicationProtocols => curlConnector.HttpOverTlsApplicationProtocols;

    /// <inheritdoc />
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        TunnelRouting routes = routing ?? TunnelRouting.None;
        if (target.Proxy is { } proxy)
        {
            return TunnelRouting.ProxyRefusal("--ssh-jump", target, proxy) is { } refusal
                ? ConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, refusal)
                : await curlConnector.ConnectAsync(
                    target with { OpenFirstHop = (host, port, token) => OpenAsync(new ConnectTarget(routes.Resolved(host, port), port, UseTls: false) { Events = target.Events, DiagnosticLog = target.DiagnosticLog }, token) },
                    cancellationToken).ConfigureAwait(false);
        }

        return await OpenAsync(routes.Routed(target), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Opens no QUIC connection, the channel carrying TCP alone: through a proxy it is refused by name with exit 4
    /// (ADR-2027), and without one it fails as on any connector without QUIC.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="cancellationToken">Not used: nothing is opened.</param>
    /// <returns>The refusal or the failure.</returns>
    public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        return ValueTask.FromResult(target.Proxy is { } proxy
            ? MultiplexedConnectResult.RefusedBeforeOpening(CurlExitCode.NotBuiltIn, $"--ssh-jump cannot carry HTTP/3 through the proxy {proxy.Host}:{proxy.Port}, so {target.Host} port {target.Port} is not connected to")
            : MultiplexedConnectResult.Failed(CurlExitCode.CouldntConnect, "QUIC is not available on this connector"));
    }

    // The jump host, a channel from it to the target's host and port, and curl's TLS over that for a TLS target.
    private async ValueTask<ConnectResult> OpenAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        if (target.UseTls && tlsProvider is null)
        {
            return ConnectResult.Failed(CurlExitCode.NotBuiltIn, $"TLS through the SSH jump host {jumpHost} is not built in");
        }

        ConnectResult reached = await curlConnector.ConnectAsync(
            new ConnectTarget(jumpHost.Host, jumpHost.Port, UseTls: false) { Events = target.Events, DiagnosticLog = target.DiagnosticLog },
            cancellationToken).ConfigureAwait(false);
        return reached.Connection is { } jumpConnection
            ? await TunnelAsync(jumpConnection, target, cancellationToken).ConfigureAwait(false)
            : reached;
    }

    /// <summary>Tells whether <paramref name="exception" /> is the jump host's failure, which fails the connect rather than the run.</summary>
    /// <param name="exception">What the session threw.</param>
    /// <returns>
    /// <see langword="true" /> for a failed handshake, host key check, authentication or channel open, and for a
    /// jump host that closed or broke the protocol.
    /// </returns>
    internal static bool IsJumpHostFailure(Exception exception) =>
        exception is SshTransferException or EndOfStreamException or InvalidDataException or SshConnectionLostException;

    // The session to the jump host and its channel to the target, then curl's TLS over the channel for a TLS target.
    private async ValueTask<ConnectResult> TunnelAsync(IConnection jumpConnection, ConnectTarget target, CancellationToken cancellationToken)
    {
        SshJumpConnection tunnel;
        try
        {
            tunnel = new SshJumpConnection(await SshJumpSession.OpenChannelAsync(jumpConnection, jumpHost, target, services, hostKeyTrust ?? new SshJumpHostKeyTrust(), cancellationToken).ConfigureAwait(false), jumpConnection, timeProvider ?? TimeProvider.System);
        }
        catch (Exception exception) when (IsJumpHostFailure(exception))
        {
            await jumpConnection.DisposeAsync().ConfigureAwait(false);
            return ConnectResult.Failed(
                exception is SshTransferException transfer ? transfer.ExitCode : CurlExitCode.CouldntConnect,
                $"SSH jump host {jumpHost}: {ServerTextEscaping.EscapeControlCharacters(exception.Message)}");
        }

        target.Events.ReportInfo($"Connected to {target.Host} port {target.Port} through the SSH jump host {jumpHost}");
        return target.UseTls
            ? await tlsProvider!.TrustedFor(target).AuthenticateAsClientAsync(tunnel, target.TlsServerName ?? target.Host, target.Events, ApplicationProtocolsFor(target), cancellationToken).ConfigureAwait(false)
            : ConnectResult.Connected(tunnel);
    }

    /// <summary>
    /// Gives what the handshake for <paramref name="target" /> offers through ALPN, as curl's <c>TcpConnector</c>
    /// chooses it: for an <c>https://</c> forward proxy the target's own list or else <c>http/1.1</c> (BL-7255); for
    /// an origin the target's own list or else <see cref="HttpOverTlsApplicationProtocols" /> under an <c>https</c>
    /// pool scheme, and nothing for any other TLS scheme.
    /// </summary>
    /// <param name="target">The target whose handshake is about to run.</param>
    /// <returns>The protocols to offer, in preference order.</returns>
    internal IReadOnlyList<string> ApplicationProtocolsFor(ConnectTarget target) =>
        target.IsForwardProxy
            ? target.ApplicationProtocols ?? Http11Only
            : string.Equals(target.PoolScheme, "https", StringComparison.OrdinalIgnoreCase)
                ? target.ApplicationProtocols ?? HttpOverTlsApplicationProtocols
                : [];

    // What curl offers an https:// forward proxy unless the target names its own list (h2 first under --proxy-http2).
    private static readonly string[] Http11Only = ["http/1.1"];
}
