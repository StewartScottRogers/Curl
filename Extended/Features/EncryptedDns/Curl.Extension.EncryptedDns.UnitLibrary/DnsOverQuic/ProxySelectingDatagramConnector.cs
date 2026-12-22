using Curl.Extension.Abstractions.Connection;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// Opens the datagram channel to a DNS-over-QUIC server through the proxy the transfer's options select for it (ADR-1716):
/// in a CONNECT-UDP tunnel through an HTTP or HTTPS proxy, through a SOCKS5 or SOCKS5h proxy's UDP relay, and directly only
/// when none is selected. An open whose proxy cannot be used or cannot carry UDP fails, with no datagram sent.
/// </summary>
/// <param name="direct">Opens the channel when no proxy is selected.</param>
/// <param name="tunnels">Reaches the proxy and opens the tunnel or the association.</param>
/// <param name="selectProxy">Chooses the proxy for the server's URL.</param>
/// <param name="isBehindPreProxy">Whether <c>--preproxy</c> names a proxy an HTTP or HTTPS one is to be reached through, which a CONNECT-UDP tunnel does not do (ADR-1716).</param>
internal sealed class ProxySelectingDatagramConnector(IDatagramConnector direct, IConnector tunnels, EndpointProxySelector selectProxy, bool isBehindPreProxy) : IDatagramConnector
{
    /// <inheritdoc />
    public ValueTask<DatagramOpenResult> OpenAsync(string host, int port, CancellationToken cancellationToken)
    {
        if (!EncryptedDnsProxyAccess.TrySelect(selectProxy, host, port, out ProxyEndpoint? proxy))
        {
            return Failed(CurlExitCode.CouldntResolveProxy, $"The proxy for the DNS-over-QUIC server {host} cannot be used");
        }

        return proxy switch
        {
            null => direct.OpenAsync(host, port, cancellationToken),
            { Kind: ProxyKind.Socks5 or ProxyKind.Socks5Hostname } => new Socks5ProxyUdpAssociateConnector(tunnels, proxy, NoTransferEvents.Instance).OpenAsync(host, port, cancellationToken),
            { Kind: ProxyKind.Http or ProxyKind.Http10 or ProxyKind.Https } when !isBehindPreProxy => new HttpProxyUdpTunnelConnector(tunnels, proxy, NoTransferEvents.Instance).OpenAsync(host, port, cancellationToken),
            _ => Failed(CurlExitCode.Proxy, $"DNS over QUIC cannot go through the proxy {proxy.Host}:{proxy.Port}"),
        };
    }

    private static ValueTask<DatagramOpenResult> Failed(CurlExitCode exitCode, string message) =>
        ValueTask.FromResult(DatagramOpenResult.Failed(exitCode, message));
}
