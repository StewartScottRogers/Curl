using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that writes the -v lines about authentication.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Reports, just before the request is sent, what curl 8.21.0 writes while it picks the
    /// request's auth (measured, BL-843 and BL-954 Notes): <c>Proxy auth using ...</c> for a
    /// forward proxy, then the lines the authenticator reported while it made the request's
    /// <c>Authorization</c> value before any challenge, then <c>Server auth using ...</c>
    /// (<see cref="HttpAuthUsingLines" />). A request that cleans up the connection's Negotiate context
    /// (<paramref name="cleansUpNegotiateContext" />) writes <see cref="NegotiateCleanupLine" /> before the
    /// origin's lines, as curl 8.23.0's <c>Curl_output_negotiate</c> does (BL-6730), and before the
    /// proxy's when it is the proxy's context (<paramref name="cleansUpProxyNegotiateContext" />, BL-7104).
    /// </summary>
    private static void ReportAuthorizationLines(HttpRequestPlan plan, bool cleansUpNegotiateContext, bool cleansUpProxyNegotiateContext)
    {
        bool headerNamesAuthorization = NamesAuthorizationHeader(plan.Options);
        if (plan.ProxyAuthRequest is { } proxyRequest)
        {
            ReportInfoLines(plan.Context.Events, cleansUpProxyNegotiateContext ? [NegotiateCleanupLine] : []);
            ReportInfoLines(plan.Context.Events, plan.ProxyAuthorizationInfoLines);
            ReportAuthUsing(plan.Context.Events, HttpAuthUsingLines.AuthUsing(proxyRequest, plan.ProxyAuthorization, plan.ProxyAuthorizationAnswersChallenge, headerNamesAuthorization, plan.ProxyNtlmType3WentOut));
        }

        ReportInfoLines(plan.Context.Events, cleansUpNegotiateContext ? [NegotiateCleanupLine] : []);
        ReportInfoLines(plan.Context.Events, plan.AuthorizationInfoLines);
        ReportAuthUsing(plan.Context.Events, HttpAuthUsingLines.AuthUsing(plan.AuthRequest, plan.Authorization, plan.AuthorizationAnswersChallenge, headerNamesAuthorization, plan.NtlmType3WentOut));
    }

    /// <summary>
    /// Tells whether an <c>-H</c> value names <c>Authorization</c>, one withheld from a redirect
    /// to another host included (<see cref="HttpRequestOptions.AuthorizationHeaderWithheld" />):
    /// curl then writes no Basic, Bearer or Negotiate value of its own to the origin.
    /// </summary>
    private static bool NamesAuthorizationHeader(HttpRequestOptions options) =>
        options.AuthorizationHeaderWithheld || HttpRequestHeadFormatter.CustomHeadersOf(options.Headers, options).Any(header => header.Names("Authorization"));

    /// <summary>
    /// Reports <see cref="HttpNtlmInfoLines.AuthRestartedLine" /> before a bare <c>NTLM</c>
    /// challenge that starts the origin's or the proxy's handshake again
    /// (<see cref="HttpNtlmInfoLines.RestartsAuth" />, BL-5932).
    /// </summary>
    private static void ReportNtlmAuthRestart(HttpRequestPlan plan, HttpStatusLine statusLine, HttpResponseHeader header)
    {
        if (HttpNtlmInfoLines.RestartsAuth(plan.AuthRequest, plan.NtlmType3WentOut, statusLine, header)
            || (plan.ProxyAuthRequest is { } proxyRequest && HttpNtlmInfoLines.RestartsAuth(proxyRequest, plan.ProxyNtlmType3WentOut, statusLine, header)))
        {
            plan.Context.Events.ReportInfo(HttpNtlmInfoLines.AuthRestartedLine);
        }
    }

    /// <summary>
    /// Decides whether <paramref name="header" /> of a final head is a challenge the lines the
    /// authenticator reports while it answers are written before: a Negotiate one
    /// (<see cref="HttpNegotiateInfoLines.IsNegotiateChallenge" />), or an NTLM one to the origin's
    /// or the proxy's request (<see cref="HttpNtlmInfoLines.IsNtlmChallenge" />, BL-848).
    /// </summary>
    private static bool IsAuthChallenge(HttpRequestPlan plan, HttpStatusLine statusLine, HttpResponseHeader header) =>
        HttpNegotiateInfoLines.IsNegotiateChallenge(plan.AuthRequest, statusLine, header)
            || HttpNtlmInfoLines.IsNtlmChallenge(plan.AuthRequest, statusLine, header)
            || (plan.ProxyAuthRequest is { } proxyRequest && HttpNtlmInfoLines.IsNtlmChallenge(proxyRequest, statusLine, header));

    /// <summary>
    /// Reports the <c>authentication problem, ignoring.</c> lines curl writes just before a
    /// challenge header refusing the Basic, Bearer or Digest value the request sent to the proxy
    /// or the origin, and its duplicate Digest lines, each read by the head's own
    /// <see cref="HttpAuthProblemLines" /> (BL-1040, BL-1175).
    /// </summary>
    private static void ReportAuthProblemLines(
        HttpRequestPlan plan, HttpStatusLine statusLine, HttpResponseHeader header, HttpAuthProblemLines originProblems, HttpAuthProblemLines proxyProblems)
    {
        if (plan.ProxyAuthRequest is { } proxyRequest)
        {
            ReportInfoLines(plan.Context.Events, [.. proxyProblems.LinesBefore(proxyRequest, plan.ProxyAuthorization, statusLine, header, plan.HoldsProxyDigestNonce)]);
        }

        ReportInfoLines(plan.Context.Events, [.. originProblems.LinesBefore(plan.AuthRequest, plan.Authorization, statusLine, header, plan.HoldsDigestNonce)]);
    }

    /// <summary>Reports <paramref name="line" />, or nothing when it is <see langword="null" />.</summary>
    private static void ReportAuthUsing(ITransferEvents events, string? line)
    {
        if (line is not null)
        {
            events.ReportInfo(line);
        }
    }

    /// <summary>
    /// Reports <c>Need to rewind upload for next request</c> when a 401 or 407 is answered with
    /// <paramref name="retry" /> and the request sent a body that is not empty, as curl 8.21.0
    /// writes it after the head's last header, before <c>Ignoring the response-body</c>, for a
    /// <c>-T</c> file, a <c>-F</c> form or <c>-d</c> data, and not for an empty one (measured,
    /// BL-2001 Notes). Nothing for a body still held for <c>100 Continue</c>: curl 8.23.0 then gives it up and,
    /// when the response leaves the connection open, closes it instead
    /// (<see cref="ReportHeldUploadAbandonedForAuthRetry" />, measured, BL-6481 and BL-6534 Notes).
    /// The lines of a body cut short while it was being sent follow (<see cref="ReportRunningUploadAtAuthRetry" />).
    /// </summary>
    private static void ReportAuthRetryRewind(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload, HttpUploadDuringResponse? sending, IConnection responseConnection)
    {
        if (IsAuthChallengeRetried(head, retry) && SentNonEmptyBody(plan) && !AbandonsHeldUpload(plan, head, responseConnection))
        {
            plan.Context.Events.ReportInfo(HttpConnectionInfoLines.NeedToRewindUpload);
            ReportRunningUploadAtAuthRetry(plan, head, upload, sending);
        }
    }

    /// <summary>Tells whether <paramref name="head" /> is a 401 or 407 that is answered with <paramref name="retry" />.</summary>
    private static bool IsAuthChallengeRetried(HttpResponseHead head, HttpRequestPlan? retry) =>
        retry is not null && IsAuthChallengeResponse(head);

    /// <summary>Tells whether <paramref name="head" /> is a 401 or 407.</summary>
    private static bool IsAuthChallengeResponse(HttpResponseHead head) => head.StatusLine.StatusCode is 401 or 407;

    /// <summary>
    /// Tells whether the retry gives up a body <paramref name="responseConnection" /> still holds for
    /// <c>100 Continue</c>, which curl has read no byte of and so has nothing to rewind: one the
    /// response leaves the connection open for (<see cref="AbandonsHeldUploadForAuthRetry" />), or a
    /// body of known length, a file or a form, whose response closes it (measured, BL-6534 Notes).
    /// An upload of unknown length that closes keeps the line, as measured for stdin (BL-2337). Nothing was read either of a
    /// body an HTTP/2 or HTTP/3 stream left unsent (measured, BL-7440 Notes).
    /// </summary>
    private static bool AbandonsHeldUpload(HttpRequestPlan plan, HttpResponseHead head, IConnection responseConnection) =>
        responseConnection is HttpContinueWaitConnection waiting
            && (waiting.StoppedStreamUpload || (waiting.HoldsBody && (AbandonsHeldUploadForAuthRetry(plan, head) || plan.Framing.KnownLength is not null)));

    /// <summary>
    /// Tells whether the request carries a body that is not known to be empty.
    /// </summary>
    private static bool SentNonEmptyBody(HttpRequestPlan plan) =>
        plan.Framing.Body is not null && plan.Framing.KnownLength != 0;

    /// <summary>Reports each of <paramref name="lines" /> to <paramref name="events" />, in order.</summary>
    private static void ReportInfoLines(ITransferEvents events, IReadOnlyList<string> lines)
    {
        foreach (string line in lines)
        {
            events.ReportInfo(line);
        }
    }
}
