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

    /// <summary>
    /// Gives a selector for lookups about the servers of <paramref name="transferUrls" /> (ADR-2004): it chooses as
    /// <paramref name="selectProxy" /> does for the endpoint, and when that is no proxy, as it does for the same host and port under
    /// each URL's own scheme. So a lookup about an <c>ftps</c> server goes through the <c>ftps_proxy</c> its transfer uses, and an
    /// endpoint <c>--noproxy</c> exempts is still asked directly.
    /// </summary>
    /// <param name="selectProxy">The host's selector.</param>
    /// <param name="transferUrls">The option group's URLs, each with its scheme. An <c>http</c> URL has no certificate to look up, so it adds nothing.</param>
    /// <returns>The selector.</returns>
    public static EndpointProxySelector AlsoBySchemesOf(EndpointProxySelector selectProxy, IEnumerable<string> transferUrls)
    {
        string[] schemes = [.. transferUrls.Select(url => url.Split(':')[0].ToLowerInvariant()).Where(LeadsToAServerWithACertificate).Distinct()];
        return (Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure) =>
        {
            bool selected = selectProxy(endpoint, out proxy, out failure);
            foreach (string scheme in schemes)
            {
                if (!selected || proxy is not null)
                {
                    break;
                }

                selected = selectProxy(new UriBuilder(endpoint) { Scheme = scheme }.Uri, out proxy, out failure);
            }

            return selected;
        };
    }

    private static bool LeadsToAServerWithACertificate(string scheme) =>
        Uri.CheckSchemeName(scheme) && scheme != Uri.UriSchemeHttp && scheme != Uri.UriSchemeFile;
}
