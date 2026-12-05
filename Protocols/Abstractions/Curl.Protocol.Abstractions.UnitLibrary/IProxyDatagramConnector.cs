namespace Curl.Protocol.Abstractions;

/// <summary>
/// An <see cref="IDatagramConnector" /> that reaches every target through a proxy, such as <c>--masque</c>'s
/// CONNECT-UDP tunnel, and says whether that proxy resolves the target's host name itself.
/// </summary>
/// <remarks>
/// When <see cref="ProxyResolvesHostNames" /> is <see langword="true" />, a caller hands
/// <see cref="IDatagramConnector.OpenAsync" /> the target's host name as the URL gives it and resolves nothing
/// locally, so the local resolver never sees the name (RFC 9298 section 2 lets <c>target_host</c> be a DNS name;
/// EXT-150, BL-6380). An IP literal is handed over as the address it is.
/// </remarks>
public interface IProxyDatagramConnector : IDatagramConnector
{
    /// <summary>
    /// Gets a value indicating whether the proxy resolves a target's host name, so the caller sends the name
    /// instead of resolving it: <see langword="false" /> for a proxy that needs an address, such as CONNECT-IP.
    /// </summary>
    bool ProxyResolvesHostNames { get; }
}
