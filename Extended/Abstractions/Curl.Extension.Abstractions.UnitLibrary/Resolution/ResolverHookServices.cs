using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;

namespace Curl.Extension.Abstractions.Resolution;

/// <summary>
/// What a host gives a resolver hook for the connections its resolver makes to its own servers: the option group's
/// certificate checks (ADR-1695, ADR-1703) and the choice of proxy for each request by that request's own URL (ADR-1701).
/// </summary>
/// <param name="CertificateChecks">The certificate checks the option group activated.</param>
/// <param name="SelectProxy">Chooses the proxy for a request to one <c>http</c> or <c>https</c> URL, as curl chooses one for a URL it fetches (ADR-1662).</param>
public sealed record ResolverHookServices(CertificateCheckHooks CertificateChecks, EndpointProxySelector SelectProxy)
{
    /// <summary>Gets the services of a host that activates no certificate check and connects every endpoint directly.</summary>
    public static ResolverHookServices None { get; } = new(CertificateCheckHooks.None, EndpointProxySelection.Always(null));
}
