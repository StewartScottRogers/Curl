using System.Diagnostics.CodeAnalysis;

namespace Curl.Extension.Abstractions.Connection;

/// <summary>
/// Chooses the proxy an extension's own request to <paramref name="endpoint" /> goes through, as curl chooses one for a URL
/// it fetches (ADR-1662): <c>-x</c> or a SOCKS option when given, else the proxy variable of the endpoint's own scheme
/// (<c>http_proxy</c> for <c>http</c>, <c>https_proxy</c> or <c>HTTPS_PROXY</c> for <c>https</c>), then <c>ALL_PROXY</c>;
/// none for a host <c>--noproxy</c> or <c>NO_PROXY</c> exempts. The host fills it (<see cref="Transfer.TransferHookServices.EndpointProxySelector" />),
/// so no extension reads an environment variable itself (ADR-1297).
/// </summary>
/// <param name="endpoint">The endpoint, an absolute <c>http</c> or <c>https</c> URL.</param>
/// <param name="proxy">The proxy to go through, or <see langword="null" /> to connect directly or on a failure.</param>
/// <param name="failure">Why the proxy text that applies cannot be used, as curl fails a transfer with it; <see langword="null" /> otherwise.</param>
/// <returns><see langword="true" /> unless the request must fail with <paramref name="failure" />.</returns>
public delegate bool EndpointProxySelector(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure);

/// <summary>Makes <see cref="EndpointProxySelector" />s that need no host.</summary>
public static class EndpointProxySelection
{
    /// <summary>Gives a selector that chooses <paramref name="proxy" /> for every endpoint and never fails.</summary>
    /// <param name="proxy">The proxy, or <see langword="null" /> to connect every endpoint directly.</param>
    /// <returns>The selector.</returns>
    public static EndpointProxySelector Always(ProxyEndpoint? proxy) =>
        (Uri _, out ProxyEndpoint? chosen, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            chosen = proxy;
            failure = null;
            return true;
        };
}
