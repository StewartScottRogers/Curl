using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that fails Negotiate authentication to a forward proxy after a token was sent (STD-527, ADR-1707).
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Gives the Negotiate state of the forward proxy exchange <paramref name="plan" />'s request opens:
    /// <see cref="HttpNegotiateStage.Done" /> when it sends the proxy a Negotiate token, which a
    /// <c>--proxy-header</c> naming <c>Proxy-Authorization</c> replaces; otherwise <see langword="null" />,
    /// and a 407 then fails nothing.
    /// </summary>
    private static HttpNegotiateConnectionState? ProxyNegotiateStateOf(HttpRequestPlan plan) =>
        plan.ProxyAuthRequest is not null
            && SchemeOfAuthorization(plan.ProxyAuthorization) == HttpAuthSchemes.Negotiate
            && !ProxyHeadersReplaceAuthorization(plan.Options)
                ? new HttpNegotiateConnectionState { Stage = HttpNegotiateStage.Done }
                : null;

    /// <summary>
    /// Notes on the connection that the request about to go sends the proxy a Negotiate token, and
    /// decides whether it first cleans up the context of an earlier one: curl 8.24.0 does so for every
    /// request after a success, whatever <c>Persistent-Auth</c> the proxy answered (measured, BL-7104).
    /// </summary>
    /// <param name="kept">The connection's proxy Negotiate state, or <see langword="null" /> for none.</param>
    /// <param name="sent">The request's proxy Negotiate state, or <see langword="null" /> when it sends no token.</param>
    private static bool NoteProxyNegotiateTokenSent(HttpNegotiateConnectionState? kept, HttpNegotiateConnectionState? sent)
    {
        if (kept is null || sent is null)
        {
            return false;
        }

        bool cleansUp = kept.Stage == HttpNegotiateStage.Succeeded;
        kept.Stage = HttpNegotiateStage.Done;
        return cleansUp;
    }

    /// <summary>Notes the final head of an exchange that sent the proxy a token: any status but 407 means the proxy accepted it.</summary>
    private static void NoteProxyNegotiateResponse(HttpNegotiateConnectionState? kept, HttpResponseHead head)
    {
        if (kept is { Stage: HttpNegotiateStage.Done })
        {
            kept.Stage = head.StatusLine.StatusCode == 407 ? HttpNegotiateStage.None : HttpNegotiateStage.Succeeded;
        }
    }

    /// <summary>
    /// Decides whether <paramref name="header" /> of a final head is the proxy's Negotiate challenge to a
    /// request that sent it a token: a 407's <c>Proxy-Authenticate</c> offering Negotiate.
    /// </summary>
    private static bool IsProxyNegotiateRefusal(HttpNegotiateConnectionState? state, HttpStatusLine statusLine, HttpResponseHeader header) =>
        state is not null
            && statusLine.StatusCode == 407
            && string.Equals(header.Name, "Proxy-Authenticate", StringComparison.OrdinalIgnoreCase)
            && HttpNegotiateConnectionState.NegotiateTokenIn(header.Value) is not null;

    /// <summary>
    /// Fails the proxy's Negotiate exchange on a bare <c>Negotiate</c> challenge that answers a token, as
    /// curl 8.24.0's <c>Curl_input_negotiate</c> does: the closing line goes before the header and the
    /// connection is not kept. A challenge carrying a token is the authenticator's to step.
    /// </summary>
    private static void ReadProxyNegotiateHeader(HttpRequestPlan plan, HttpNegotiateConnectionState? state, HttpStatusLine statusLine, HttpResponseHeader header)
    {
        if (IsProxyNegotiateRefusal(state, statusLine, header) && HttpNegotiateConnectionState.NegotiateTokenIn(header.Value)!.Length == 0)
        {
            state!.FailAfterTokenSent(plan.Context.Events);
        }
    }
}
