namespace Curl.Protocol.Abstractions;

/// <summary>
/// Opens each datagram channel through one SOCKS5 or SOCKS5h proxy's UDP relay (RFC 1928 section 7, UDP ASSOCIATE), by
/// asking <see cref="IConnector.OpenUdpTunnelAsync" /> for it, so a UDP-based protocol's datagrams go through <c>-x</c>
/// or <c>ALL_PROXY</c> instead of straight to the server (BL-6469, ADR-1546).
/// </summary>
/// <remarks>
/// A caller hands <see cref="OpenAsync" /> the target's host name unresolved: curl's connector resolves it locally for a
/// SOCKS5 proxy, and sends it for the proxy to resolve (address type 3) for a SOCKS5h one, as a SOCKS TCP tunnel does.
/// An IPv6 literal's brackets are taken off before it is sent.
/// </remarks>
/// <param name="connector">curl's connector, which reaches the proxy and opens the association.</param>
/// <param name="proxy">The SOCKS5 or SOCKS5h proxy the transfer selected.</param>
/// <param name="events">Where the proxy's connect and the association are reported, for <c>-v</c>.</param>
public sealed class Socks5ProxyUdpAssociateConnector(IConnector connector, ProxyEndpoint proxy, ITransferEvents events) : IProxyDatagramConnector
{
    /// <summary>
    /// Gets a value indicating whether the proxy resolves a target's host name: <see langword="true" /> for a SOCKS5h
    /// proxy (<see cref="ProxyKind.Socks5Hostname" />), <see langword="false" /> for a SOCKS5 one, whose target curl's
    /// connector resolves.
    /// </summary>
    public bool ProxyResolvesHostNames => proxy.Kind == ProxyKind.Socks5Hostname;

    /// <summary>Gets the proxy every channel is relayed through.</summary>
    public ProxyEndpoint Proxy => proxy;

    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        return connector.OpenUdpTunnelAsync(new ConnectTarget(host.Trim('[', ']'), port, UseTls: false) { Proxy = proxy, Events = events }, cancellationToken);
    }
}
