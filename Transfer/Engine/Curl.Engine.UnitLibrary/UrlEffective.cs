using Curl.Api.Options.Network;
using Curl.Core;

namespace Curl.Engine;

/// <summary>
/// The <c>%{url_effective}</c> of a transfer: the URL as <see cref="EffectiveUrlText" /> rebuilds it, without the
/// port <c>CURLOPT_PORT</c> wrote into it.
/// </summary>
internal static class UrlEffective
{
    /// <summary>Rebuilds <paramref name="url" /> as <see cref="EffectiveUrlText.Normalize(string, bool)" /> does.</summary>
    /// <param name="url">The URL transferred, with its query.</param>
    /// <param name="pathAsIs">Whether <c>--path-as-is</c> keeps the path's dot segments.</param>
    /// <returns>The URL <c>%{url_effective}</c> prints; <paramref name="url" /> when curl rejects it.</returns>
    internal static string Normalize(string url, bool pathAsIs) => EffectiveUrlText.Normalize(url, pathAsIs);

    /// <summary>Rebuilds <paramref name="url" /> as <see cref="EffectiveUrlText.Normalize(string, string, bool)" /> does.</summary>
    /// <param name="url">The URL transferred, with its guessed scheme and its query.</param>
    /// <param name="typedUrl">The URL as it was given, with its query.</param>
    /// <param name="pathAsIs">Whether <c>--path-as-is</c> keeps the path's dot segments.</param>
    /// <returns>The URL <c>%{url_effective}</c> prints.</returns>
    internal static string Normalize(string url, string typedUrl, bool pathAsIs) => EffectiveUrlText.Normalize(url, typedUrl, pathAsIs);

    /// <summary>
    /// Returns the URL set with <c>CURLOPT_URL</c>, normalised, in place of <paramref name="effectiveUrl" /> when that
    /// is the URL <c>CURLOPT_PORT</c> wrote its port into and the transfer followed no redirect: libcurl 8.22.0 fixes the
    /// effective URL before <c>parse_remote_port</c> sets the port on its URL handle, so the port is not shown (report 23,
    /// BL-3194). A URL from <c>CURLOPT_CURLU</c> keeps the port, as upstream test1906 shows.
    /// </summary>
    /// <param name="effectiveUrl">The normalised effective URL.</param>
    /// <param name="transferUrl">The URL the perform transferred, with <c>CURLOPT_PORT</c> written in.</param>
    /// <param name="network">The handle's network options, as set.</param>
    /// <returns>The effective URL <c>CURLINFO_EFFECTIVE_URL</c> answers.</returns>
    internal static string WithoutPortOverride(string effectiveUrl, string transferUrl, EasyNetworkOptions network) =>
        network is { Port: > 0, UrlHandle: null, Url: { } setUrl } && effectiveUrl == Normalize(transferUrl, network.PathAsIs)
            ? Normalize(setUrl, network.PathAsIs)
            : effectiveUrl;
}
