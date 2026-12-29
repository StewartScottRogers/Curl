using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that answers a 401 or a 407 to a Basic or Digest answer with the other of the two schemes.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Decides whether the next answer to <paramref name="head" />, a 401, may use any allowed scheme: no answer was sent
    /// yet, or it offers the other of Basic and Digest (<see cref="AnswersWithTheOtherScheme" />).
    /// </summary>
    private static bool AnswersAfresh(HttpRequestPlan plan, HttpResponseHead head) =>
        plan.Authorization is null || AnswersWithTheOtherScheme(plan, head);

    /// <summary>Decides the same as <see cref="AnswersAfresh" /> for a forward proxy's 407.</summary>
    private bool AnswersProxyAfresh(HttpRequestPlan plan, HttpResponseHead head) =>
        plan.ProxyAuthorization is null || AnswersProxyWithTheOtherScheme(plan, head);

    /// <summary>Tells whether a Digest nonce is held after a challenge that offered <paramref name="offered" />.</summary>
    private static bool HoldsNonceOnceOffered(bool held, HttpAuthSchemes offered) =>
        held || (offered & HttpAuthSchemes.Digest) != 0;

    /// <summary>
    /// Decides whether <paramref name="head" />, a 401 to a request that sent a Basic or a Digest
    /// answer, is answered afresh with the other of the two: curl 8.24.0 picks again from what the
    /// new 401 offers, so with <c>--anyauth</c> a server that asks for Basic first and for Digest
    /// next gets both answers, within a transfer, after a redirect and in a <c>--retry</c> attempt.
    /// It ends the transfer when the 401 offers the refused scheme again, or offers Digest without
    /// <c>stale=true</c> while a nonce is held (measured, BL-7518 Notes, ADR-2024).
    /// </summary>
    private static bool AnswersWithTheOtherScheme(HttpRequestPlan plan, HttpResponseHead head) =>
        head.StatusLine.StatusCode == 401
            && OffersOnlyTheOtherScheme(plan.Authorization, plan.Options.AuthSchemes, plan.HoldsDigestNonce, ValuesOf(head, "WWW-Authenticate"));

    /// <summary>
    /// Decides the same for a forward proxy's 407 and its <c>Proxy-Authenticate</c> challenges, by the same rule
    /// (measured, BL-7542 Notes).
    /// </summary>
    private bool AnswersProxyWithTheOtherScheme(HttpRequestPlan plan, HttpResponseHead head) =>
        head.StatusLine.StatusCode == 407
            && OffersOnlyTheOtherScheme(plan.ProxyAuthorization, ProxyAuthSchemes, plan.HoldsProxyDigestNonce, ValuesOf(head, "Proxy-Authenticate"));

    /// <summary>
    /// Decides whether <paramref name="challenges" /> offer, of the <paramref name="allowed" /> schemes, only the one of
    /// Basic and Digest that <paramref name="sent" /> is not, and Digest only with <c>stale=true</c> while
    /// <paramref name="holdsDigestNonce" />.
    /// </summary>
    private static bool OffersOnlyTheOtherScheme(string? sent, HttpAuthSchemes allowed, bool holdsDigestNonce, string[] challenges)
    {
        HttpAuthSchemes other = SchemeOfAuthorization(sent) switch
        {
            HttpAuthSchemes.Basic => HttpAuthSchemes.Digest,
            HttpAuthSchemes.Digest => HttpAuthSchemes.Basic,
            _ => HttpAuthSchemes.None,
        };
        return other != HttpAuthSchemes.None
            && (SchemesOfferedIn(challenges) & allowed) == other
            && (other == HttpAuthSchemes.Basic || !SetsAuthProblem(holdsDigestNonce, sentNtlmAuthorization: false, challenges));
    }
}
