using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// An <see cref="ITlsProvider" /> that can hand out a copy of itself that checks the server
/// certificate and host name whatever <c>-k</c> says, for a <see cref="ConnectTarget" /> whose
/// <see cref="ConnectTarget.IgnoresInsecure" /> is set (EXT-189, ADR-1596).
/// </summary>
internal interface IInsecureIgnoringTlsProvider : ITlsProvider
{
    /// <summary>
    /// Returns a provider of the same build and settings, except that <c>-k</c> is off, so the
    /// server certificate must verify (against <c>--cacert</c>, <c>--capath</c> or the system
    /// store, as the settings say) and the host name must match.
    /// </summary>
    /// <returns>The provider that ignores <c>-k</c>.</returns>
    ITlsProvider WithInsecureIgnored();

    /// <summary>
    /// Returns <paramref name="options" /> with <c>-k</c> and libcurl's host-name-only check under it
    /// turned off; every other setting is kept.
    /// </summary>
    /// <param name="options">The settings a provider was built with.</param>
    /// <returns>The settings that check the server.</returns>
    static TlsClientOptions InsecureIgnored(TlsClientOptions options) =>
        options with
        {
            Insecure = false,
            ChecksHostNameWhenInsecure = false,
        };
}
