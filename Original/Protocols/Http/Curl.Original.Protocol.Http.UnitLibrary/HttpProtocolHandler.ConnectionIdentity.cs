using System.Net;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that ties a connection to the identity NTLM or Negotiate authenticates it for (STD-520, ADR-1677).
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Gives who <paramref name="plan" />'s request acts as at the origin, by the values curl 8.24.0 compares
    /// (measured): the credential, the bearer token, <c>--service-name</c> and <c>--sasl-authzid</c>.
    /// </summary>
    private static HttpRequestIdentity IdentityOf(HttpRequestPlan plan)
    {
        NetworkCredential? credential = IdentityCredentialOf(plan);
        return new HttpRequestIdentity(
            credential?.UserName,
            credential?.Password,
            credential?.Domain,
            plan.AuthRequest.BearerToken,
            plan.Options.ServiceName,
            plan.Options.SaslAuthorizationIdentity);
    }

    /// <summary>
    /// Gives the credential <paramref name="plan" />'s request acts as, or <see langword="null" /> without one.
    /// An empty user name in the URL, <c>http://:@host/</c> or <c>http://@host/</c>, is <c>-u :</c>.
    /// </summary>
    private static NetworkCredential? IdentityCredentialOf(HttpRequestPlan plan) =>
        plan.AuthRequest.Credential
            ?? (plan.Context.Url.User is { Length: 0 } ? new NetworkCredential(string.Empty, string.Empty) : null);

    /// <summary>
    /// Marks <paramref name="transport" /> before a request goes out on it whose <c>Authorization</c> is an
    /// NTLM or Negotiate value, or whose <c>Proxy-Authorization</c> to a forward proxy is a Negotiate one:
    /// from then on the server may take the connection itself as authenticated, whatever it answers.
    /// </summary>
    private static void MarkAuthenticatedConnection(HttpRequestPlan plan, IConnection transport)
    {
        HttpAuthSchemes scheme = SchemeOfAuthorization(plan.Authorization);
        if (scheme is HttpAuthSchemes.Negotiate or HttpAuthSchemes.Ntlm)
        {
            transport.MarkAuthenticatedAs(IdentityOf(plan), scheme);
        }

        if (SchemeOfAuthorization(plan.ProxyAuthorization) == HttpAuthSchemes.Negotiate && !ProxyHeadersReplaceAuthorization(plan.Options))
        {
            transport.MarkProxyAuthenticatedWithNegotiate();
        }
    }

    /// <summary>
    /// Tells whether a <c>--proxy-header</c> value names <c>Proxy-Authorization</c>, so the request goes out
    /// without the authenticator's Negotiate one (<see cref="HttpRequestHeadFormatter" />).
    /// </summary>
    private static bool ProxyHeadersReplaceAuthorization(HttpRequestOptions options) =>
        HttpRequestHeadFormatter.CustomHeadersOf(options.ProxyHeaders, options).Any(header => header.Names("Proxy-Authorization"));
}
