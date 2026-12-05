using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Works out which Basic or Digest scheme a <c>407</c> offers that a CONNECT has not yet been
/// answered with, so <c>--proxy-anyauth</c> goes on to it as curl 8.23.0 does after a Digest
/// answer draws a second <c>407</c> that offers Basic (upstream test2824, BL-6263).
/// </summary>
internal static class ProxyAuthSchemeRetry
{
    /// <summary>
    /// Gets the scheme a <c>Proxy-Authorization</c> value answers with, when it is Basic or Digest.
    /// </summary>
    /// <param name="authorization">The header value a CONNECT sent; <see langword="null" /> for none.</param>
    /// <returns>The scheme, or <see cref="HttpAuthSchemes.None" /> for no value or another scheme.</returns>
    internal static HttpAuthSchemes SchemeSent(string? authorization)
    {
        if (authorization is null)
        {
            return HttpAuthSchemes.None;
        }

        if (authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
        {
            return HttpAuthSchemes.Basic;
        }

        return authorization.StartsWith("Digest ", StringComparison.OrdinalIgnoreCase) ? HttpAuthSchemes.Digest : HttpAuthSchemes.None;
    }

    /// <summary>
    /// Gets the Basic and Digest schemes the challenges offer that are allowed and not yet tried.
    /// </summary>
    /// <param name="challenges">The <c>407</c>'s <c>Proxy-Authenticate</c> values, verbatim.</param>
    /// <param name="allowed">The schemes <c>--proxy-anyauth</c> or the proxy options allow.</param>
    /// <param name="tried">The schemes this CONNECT exchange has already answered with.</param>
    /// <returns>The schemes left to try; <see cref="HttpAuthSchemes.None" /> when none.</returns>
    internal static HttpAuthSchemes UntriedOffered(IReadOnlyList<string> challenges, HttpAuthSchemes allowed, HttpAuthSchemes tried)
    {
        var offered = HttpAuthSchemes.None;
        foreach (var challenge in challenges)
        {
            foreach (var element in challenge.Split(','))
            {
                var name = element.TrimStart(' ', '\t');
                offered |= StartsWithScheme(name, "Basic") ? HttpAuthSchemes.Basic
                    : StartsWithScheme(name, "Digest") ? HttpAuthSchemes.Digest
                    : HttpAuthSchemes.None;
            }
        }

        return offered & allowed & ~tried & (HttpAuthSchemes.Basic | HttpAuthSchemes.Digest);
    }

    private static bool StartsWithScheme(string element, string scheme) =>
        element.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)
        && (element.Length == scheme.Length || element[scheme.Length] is ' ' or '\t');
}
