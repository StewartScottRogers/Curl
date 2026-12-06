namespace Curl.Protocol.Abstractions;

/// <summary>
/// Opens each datagram channel as a CONNECT-UDP tunnel (RFC 9298) through one HTTP or HTTPS proxy, by asking
/// <see cref="IConnector.OpenUdpTunnelAsync" /> for it, so a UDP-based protocol's datagrams go through <c>-x</c> or
/// <c>ALL_PROXY</c> instead of straight to the server (BL-6468, ADR-1546).
/// </summary>
/// <remarks>
/// The proxy resolves the target's host name (RFC 9298 section 2 lets <c>target_host</c> be a DNS name), so a caller
/// hands <see cref="OpenAsync" /> the name unresolved; an IPv6 literal's brackets are taken off before it is sent.
/// </remarks>
/// <param name="connector">curl's connector, which reaches the proxy and opens the tunnel.</param>
/// <param name="proxy">The HTTP or HTTPS proxy the transfer selected.</param>
/// <param name="events">Where the proxy's connect, the tunnel's request and its reply are reported, for <c>-v</c>.</param>
public sealed class HttpProxyUdpTunnelConnector(IConnector connector, ProxyEndpoint proxy, ITransferEvents events) : IProxyDatagramConnector
{
    /// <summary>Gets a value indicating that the proxy resolves a target's host name: always <see langword="true" />.</summary>
    public bool ProxyResolvesHostNames => true;

    /// <summary>Gets the proxy every channel is tunnelled through.</summary>
    public ProxyEndpoint Proxy => proxy;

    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(host);
        return connector.OpenUdpTunnelAsync(new ConnectTarget(host.Trim('[', ']'), port, UseTls: false) { Proxy = proxy, Events = events }, cancellationToken);
    }
}
