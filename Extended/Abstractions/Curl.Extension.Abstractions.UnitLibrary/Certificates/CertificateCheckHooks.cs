using System.Runtime.CompilerServices;
using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Certificates;

/// <summary>
/// The certificate check hooks of the extensions one option group activated (ADR-1016). A host builds them
/// from the group's <see cref="ExtensionOptionValues" /> and passes <see cref="ConnectorOver" /> and
/// <see cref="TlsProviderOver" /> to the engine. Every activated check runs, in the order of the activators,
/// on each chain curl accepted; the first refusal fails the connect with exit 60. A chain curl refused is
/// returned untouched, so no check can accept it. With no extension option given it holds no hook and gives
/// curl's connector and TLS provider back unchanged.
/// </summary>
public sealed class CertificateCheckHooks
{
    private CertificateCheckHooks(IReadOnlyList<ICertificateCheckHook> hooks) => Hooks = hooks;

    /// <summary>Gets the hooks of an option group that activated no extension.</summary>
    public static CertificateCheckHooks None { get; } = new([]);

    /// <summary>Gets the activated hooks, in the order their checks run.</summary>
    public IReadOnlyList<ICertificateCheckHook> Hooks { get; }

    /// <summary>Gets the activated hooks' options as the command line gives them, such as <c>--dane and --require-sct</c>.</summary>
    internal string OptionNames => string.Join(" and ", Hooks.Select(hook => $"--{hook.Option.Name}"));

    /// <summary>Gives the hooks the extensions' activators return for <paramref name="values" />.</summary>
    /// <param name="values">The extension options the option group gave.</param>
    /// <param name="activators">One per extension: its hook when its option was given, otherwise <see langword="null" />.</param>
    /// <returns>The activated hooks, or <see cref="None" />'s empty list.</returns>
    public static CertificateCheckHooks ActivatedBy(ExtensionOptionValues values, IEnumerable<Func<ExtensionOptionValues, ICertificateCheckHook?>> activators) =>
        new([.. activators.Select(activator => activator(values)).OfType<ICertificateCheckHook>()]);

    /// <summary>Gives the connector whose TLS connections the hooks check.</summary>
    /// <param name="curlConnector">The connector curl would use.</param>
    /// <returns><paramref name="curlConnector" /> itself without a hook, otherwise a connector that checks its chains.</returns>
    public IConnector ConnectorOver(IConnector curlConnector) =>
        Hooks.Count == 0 ? curlConnector : new CertificateCheckingConnector(curlConnector, this);

    /// <summary>Gives the TLS provider whose in-place upgrades the hooks check.</summary>
    /// <param name="curlTlsProvider">The TLS provider curl would use.</param>
    /// <returns><paramref name="curlTlsProvider" /> itself without a hook, otherwise a provider that checks its chains.</returns>
    public ITlsProvider TlsProviderOver(ITlsProvider curlTlsProvider) =>
        Hooks.Count == 0 ? curlTlsProvider : new CertificateCheckingTlsProvider(curlTlsProvider, this);

    /// <summary>
    /// Gives the datagram connector whose unresolved host names the option of the check that refused the DNS resolver's
    /// own server (ADR-1703).
    /// </summary>
    /// <param name="curlDatagramConnector">The datagram connector the transfer would use.</param>
    /// <returns><paramref name="curlDatagramConnector" /> itself without a hook, otherwise a connector that adds the refusal to its failure.</returns>
    public IDatagramConnector DatagramConnectorOver(IDatagramConnector curlDatagramConnector) =>
        Hooks.Count == 0 ? curlDatagramConnector : new ResolverRefusalNamingDatagramConnector(curlDatagramConnector);

    /// <summary>
    /// Hands the checks the tunnel <paramref name="connectionHooks" /> carries the option group's transfers through, for the
    /// lookups they make themselves (ADR-1828). A host calls it once the group's connectors exist and before any transfer.
    /// A tunnel that
    /// carries no datagrams, and so leaves curl's connector for them, opens no channel for a check. Without a tunnel (<see cref="ConnectionHooks.OpensTunnel" />) the checks look up directly.
    /// </summary>
    /// <param name="connectionHooks">The connection hook the option group activated.</param>
    /// <param name="curlConnector">The connector curl would use.</param>
    /// <param name="curlTlsProvider">The TLS provider curl built from the option group's TLS options.</param>
    /// <param name="curlDatagramConnector">The datagram connector curl would use.</param>
    public void LookUpThroughTunnelOf(ConnectionHooks connectionHooks, IConnector curlConnector, ITlsProvider curlTlsProvider, IDatagramConnector curlDatagramConnector)
    {
        ArgumentNullException.ThrowIfNull(connectionHooks);
        if (connectionHooks.OpensTunnel)
        {
            IDatagramConnector datagrams = connectionHooks.DatagramConnectorOver(curlDatagramConnector);
            LookUpThrough(new CertificateCheckTunnel(
                connectionHooks.ConnectorOver(curlConnector, curlTlsProvider),
                ReferenceEquals(datagrams, curlDatagramConnector) ? CertificateCheckTunnel.CarryingNothing.DatagramConnector : datagrams));
        }
    }

    /// <summary>
    /// Makes the checks of the DNS resolver's own server refuse every lookup when <paramref name="connectionHooks" /> opens a
    /// tunnel. A <c>--doh-url</c> or <c>--dns-over-tls</c> server is then asked only for the tunnel server's own name, before the
    /// tunnel is open, so a lookup about its certificate could leave only outside it (ADR-1828). Without a tunnel it changes nothing.
    /// </summary>
    /// <param name="connectionHooks">The connection hook the option group activated.</param>
    /// <returns>These hooks.</returns>
    public CertificateCheckHooks RefusingLookupsBesideTunnelOf(ConnectionHooks connectionHooks)
    {
        ArgumentNullException.ThrowIfNull(connectionHooks);
        if (connectionHooks.OpensTunnel)
        {
            LookUpThrough(CertificateCheckTunnel.CarryingNothing);
        }

        return this;
    }

    /// <summary>
    /// Hands the checks what chooses the proxy for the lookups they make themselves (ADR-2004), before any connection is
    /// checked. A tunnel handed to them comes first.
    /// </summary>
    /// <param name="selectProxy">Chooses the proxy for an endpoint by the option group's proxy options and the environment.</param>
    /// <returns>These hooks.</returns>
    public CertificateCheckHooks LookingUpThroughProxyOf(EndpointProxySelector selectProxy)
    {
        ArgumentNullException.ThrowIfNull(selectProxy);
        foreach (ICertificateCheckHook hook in Hooks)
        {
            hook.LookUpThroughProxyOf(selectProxy);
        }

        return this;
    }

    private void LookUpThrough(CertificateCheckTunnel tunnel)
    {
        foreach (ICertificateCheckHook hook in Hooks)
        {
            hook.LookUpThrough(tunnel);
        }
    }

    /// <summary>
    /// Keeps the port of each connection the checking connector opened, so an in-place upgrade of it is
    /// checked with that port (ADR-1141). Weak, so a connection's entry goes with the connection.
    /// </summary>
    private readonly ConditionalWeakTable<IConnection, ConnectTarget> _targetsOfConnections = new();

    /// <summary>
    /// The chains every check let stand, by the list the connect reported. A pooled connection reports the list its
    /// handshake did, so a reuse of a connection these checks accepted is not checked again, and one another option
    /// group opened without them is (ADR-1682). Weak, so an entry goes with its connection.
    /// </summary>
    private readonly ConditionalWeakTable<IReadOnlyList<ReadOnlyMemory<byte>>, CertificateCheckHooks> _acceptedChains = new();

    /// <summary>Remembers the port of a connect the checking connector made, then runs every check on its chain.</summary>
    /// <param name="result">The connect's result.</param>
    /// <param name="target">The host and port the connect was made to.</param>
    /// <param name="handshook">Whether the connect ran a TLS handshake even when it reported no certificate: one to a TLS target, and every QUIC one.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>What <see cref="CheckedAsync" /> returns for <paramref name="result" />.</returns>
    internal ValueTask<ConnectResult> CheckedConnectAsync(ConnectResult result, ConnectTarget target, bool handshook, CancellationToken cancellationToken)
    {
        if (result.Connection is { } connection)
        {
            _targetsOfConnections.AddOrUpdate(connection, target);
        }

        return CheckedAsync(result, target.Host, target.Port, handshook, cancellationToken);
    }

    /// <summary>
    /// Runs every check on the chain of the TLS an earlier transfer put on a kept connection in place, unless these checks
    /// accepted it before (ADR-1715), and closes the connection when one refuses. An accepted one's later data
    /// connections are checked with the port of <paramref name="target" />.
    /// </summary>
    /// <param name="result">The connect's result.</param>
    /// <param name="target">The host and port the connect was made to.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns><see langword="true" /> when a check refused the chain and the connection was closed; <see langword="false" /> when it may be used, or holds no such TLS.</returns>
    internal async ValueTask<bool> ClosesRefusedUpgradeAsync(ConnectResult result, ConnectTarget target, CancellationToken cancellationToken)
    {
        if (result.Connection is not { Session.TlsUpgrade: { } upgrade } connection)
        {
            return false;
        }

        if (!IsAccepted(upgrade.PeerCertificates)
            && await RefusalAfterDisposingAsync(upgrade.PeerCertificates, connection, target.Host, target.Port, cancellationToken).ConfigureAwait(false) is not null)
        {
            return true;
        }

        _targetsOfConnections.AddOrUpdate(upgrade.Connection, target);
        return false;
    }

    /// <summary>Runs every check on the chain of a QUIC connect curl accepted, one that reported no certificate included (ADR-1682).</summary>
    /// <param name="result">The connect's result.</param>
    /// <param name="target">The host and port the connect was made to.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns><paramref name="result" /> when it failed or every check let it stand; otherwise exit 60 with the refusal, after its connection is disposed.</returns>
    internal async ValueTask<MultiplexedConnectResult> CheckedMultiplexedConnectAsync(MultiplexedConnectResult result, ConnectTarget target, CancellationToken cancellationToken)
    {
        if (result.Connection is not { } connection)
        {
            return result;
        }

        return await RefusalAfterDisposingAsync(result.PeerCertificates, connection, target.Host, target.Port, cancellationToken).ConfigureAwait(false) is { } refusal
            ? MultiplexedConnectResult.Failed(CurlExitCode.PeerFailedVerification, refusal)
            : result;
    }

    /// <summary>
    /// Gives the port the checking connector opened <paramref name="connection" /> to, looking through a
    /// <see cref="KeptOpenConnection" /> to the connection it passes through to (ADR-1751).
    /// </summary>
    /// <param name="connection">The plaintext connection an in-place upgrade secures.</param>
    /// <returns>The port, or <see langword="null" /> when the checking connector did not open it.</returns>
    internal int? PortOf(IConnection connection) =>
        _targetsOfConnections.TryGetValue(connection is KeptOpenConnection kept ? kept.Plaintext : connection, out ConnectTarget? target) ? target.Port : null;

    /// <summary>
    /// Has <paramref name="receiver" /> checked with the port of <paramref name="holder" />, an FTPS control connection
    /// and its data connection or the same connection before and after its upgrade (ADR-1690).
    /// </summary>
    /// <param name="holder">The connection whose port is passed on; nothing is when its port is unknown.</param>
    /// <param name="receiver">The connection to check with that port.</param>
    internal void PassPortOn(IConnection holder, IConnection receiver)
    {
        if (_targetsOfConnections.TryGetValue(holder, out ConnectTarget? target))
        {
            _targetsOfConnections.AddOrUpdate(receiver, target);
        }
    }

    /// <summary>Runs every check on the chain of a connect curl accepted.</summary>
    /// <param name="result">The connect's result.</param>
    /// <param name="host">The host name the chain was verified against.</param>
    /// <param name="port">The port the connection was made to, or <see langword="null" /> when it is unknown.</param>
    /// <param name="handshook">Whether the connect was a TLS handshake even when it reported no certificate.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns><paramref name="result" /> when it failed, had no TLS, reused a connection these checks accepted or every check let it stand; otherwise exit 60 with the refusal, after its connection is disposed.</returns>
    internal async ValueTask<ConnectResult> CheckedAsync(ConnectResult result, string host, int? port, bool handshook, CancellationToken cancellationToken)
    {
        if (result.Connection is not { } connection || IsUnchecked(result, handshook))
        {
            return result;
        }

        return await RefusalAfterDisposingAsync(result.PeerCertificates, connection, host, port, cancellationToken).ConfigureAwait(false) is { } refusal
            ? ConnectResult.Failed(CurlExitCode.PeerFailedVerification, refusal)
            : result;
    }

    private bool IsUnchecked(ConnectResult result, bool handshook) =>
        result.PeerCertificates.Count == 0
            ? !handshook
            : result.IsReused && IsAccepted(result.PeerCertificates);

    /// <summary>Whether these checks let this very chain stand before. An empty chain never counts: one empty list serves every connection.</summary>
    private bool IsAccepted(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates) =>
        peerCertificates.Count > 0 && _acceptedChains.TryGetValue(peerCertificates, out _);

    /// <summary>Runs the checks in order until one refuses, disposing <paramref name="connection" /> when one refuses or throws.</summary>
    /// <returns>The first refusal, or <see langword="null" /> when every check let the chain stand.</returns>
    private async ValueTask<string?> RefusalAfterDisposingAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, IAsyncDisposable connection, string host, int? port, CancellationToken cancellationToken)
    {
        Exception? thrown = null;
        string? refusal = null;
        try
        {
            refusal = await FirstRefusalAsync(peerCertificates, host, port, ServerTransport.Tcp, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        if (thrown is null && refusal is null)
        {
            _acceptedChains.AddOrUpdate(peerCertificates, this);
            return null;
        }

        await connection.DisposeAsync().ConfigureAwait(false);
        return thrown is null ? refusal : throw thrown;
    }

    /// <summary>
    /// Runs the checks in order until one refuses, and notes the refusal for the transfer whose host name was being looked
    /// up when the server is its DNS resolver's (ADR-1703).
    /// </summary>
    /// <param name="peerCertificates">The DER certificates the server sent, its own first.</param>
    /// <param name="host">The host name the chain was verified against.</param>
    /// <param name="port">The server's port, or <see langword="null" /> when it is unknown.</param>
    /// <param name="transport">The transport protocol the service is named by.</param>
    /// <param name="cancellationToken">Cancels the checks.</param>
    /// <returns>The first refusal, or <see langword="null" /> when every check let the chain stand.</returns>
    internal async ValueTask<string?> FirstRefusalAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, ServerTransport transport, CancellationToken cancellationToken)
    {
        foreach (ICertificateCheckHook hook in Hooks)
        {
            if (await hook.RefusalOfAsync(peerCertificates, host, port, transport, cancellationToken).ConfigureAwait(false) is { } refusal)
            {
                ResolverCertificateRefusal.Note(hook.Option, refusal);
                return refusal;
            }
        }

        return null;
    }
}
