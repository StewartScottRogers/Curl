using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that answers a 401 to a Basic or Digest answer with the other of the two schemes.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Decides whether <paramref name="head" />, a 401 to a request that sent a Basic or a Digest
    /// answer, is answered afresh with the other of the two: curl 8.24.0 picks again from what the
    /// new 401 offers, so with <c>--anyauth</c> a server that asks for Basic first and for Digest
    /// next gets both answers, within a transfer, after a redirect and in a <c>--retry</c> attempt.
    /// It ends the transfer when the 401 offers the refused scheme again, or offers Digest without
    /// <c>stale=true</c> while a nonce is held (measured, BL-7518 Notes, ADR-2024).
    /// </summary>
    private static bool AnswersWithTheOtherScheme(HttpRequestPlan plan, HttpResponseHead head)
    {
        HttpAuthSchemes other = SchemeOfAuthorization(plan.Authorization) switch
        {
            HttpAuthSchemes.Basic => HttpAuthSchemes.Digest,
            HttpAuthSchemes.Digest => HttpAuthSchemes.Basic,
            _ => HttpAuthSchemes.None,
        };
        return other != HttpAuthSchemes.None
            && (SchemesChallengedBy(head, 401, "WWW-Authenticate") & plan.Options.AuthSchemes) == other
            && (other == HttpAuthSchemes.Basic || !SetsAuthProblem(plan.HoldsDigestNonce, sentNtlmAuthorization: false, ValuesOf(head, "WWW-Authenticate")));
    }
}
