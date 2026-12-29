using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The <c>-v</c> lines curl 8.21.0 (Schannel) writes around each CONNECT to an HTTP proxy, as
/// measured with <c>Record-CurlExchange.ps1</c> as the proxy (BL-863 Notes): <c>CONNECT: no ALPN
/// negotiated</c> once the proxy is dialled (BL-1145), <c>Proxy auth using
/// &lt;scheme&gt; with user '&lt;user&gt;'</c> and <c>Establishing HTTP proxy tunnel to
/// &lt;host&gt;:&lt;port&gt;</c> before it, the request head, each reply header line, and after a
/// <c>407</c>'s <c>Proxy-Authenticate</c> line, when the CONNECT sent a Basic or Digest value,
/// <c>&lt;scheme&gt; authentication problem, ignoring.</c> once for each challenge offering that
/// scheme. After a <c>2xx</c> come <c>CONNECT phase completed for HTTP proxy</c> and
/// <c>CONNECT tunnel established, response &lt;code&gt;</c> (curl 8.24.0 writes no
/// <c>allocate connect buffer</c> line in either build, BL-6907).
/// A non-<c>2xx</c> chunked reply adds <c>CONNECT responded chunked</c> after its
/// <c>Transfer-Encoding</c> line, and a discarded chunked body <c>Ignore chunked response-body</c>
/// and how it ended (BL-1144); a discarded <c>Content-Length</c> body that is not empty
/// <c>Ignore &lt;n&gt; bytes of response-body</c> (BL-1146).
/// </summary>
internal static class ConnectTunnelVerboseLines
{
    /// <summary>The line curl writes before dialling the proxy again after a <c>407</c> that closed the connection.</summary>
    internal const string ConnectAgain = "Connect me again please";

    /// <summary>
    /// The line curl writes before a proxy connection's CONNECTs when ALPN agreed nothing: always
    /// through a plain HTTP proxy, and through an HTTPS proxy that selected no protocol (BL-872, BL-1145).
    /// </summary>
    internal const string NoAlpnNegotiated = "CONNECT: no ALPN negotiated";

    /// <summary>The line curl writes after a <c>407</c>'s head, before it discards the chunked body (BL-1144 Notes).</summary>
    internal const string IgnoreChunkedBody = "Ignore chunked response-body";

    /// <summary>The line curl writes once a discarded chunked body has ended (BL-1144 Notes).</summary>
    internal const string ChunkReadingDone = "chunk reading DONE";

    /// <summary>
    /// Reports the line curl writes after a <c>407</c>'s head, before it discards a
    /// <c>Content-Length</c> body: <c>Ignore &lt;n&gt; bytes of response-body</c>, and nothing for
    /// an empty body (measured with curl 8.21.0, BL-1146 Notes).
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="length">The body's <c>Content-Length</c>.</param>
    internal static void ReportIgnoredBody(ITransferEvents events, long length)
    {
        if (length > 0)
        {
            events.ReportInfo($"Ignore {length} bytes of response-body");
        }
    }

    /// <summary>
    /// Reports the line curl writes when it stops reading a discarded chunked body:
    /// <see cref="ChunkReadingDone" /> once it ended, else the failure's own message, which curl
    /// writes as a <c>-v</c> line too - except <see cref="HttpProxyTunnelChunkedBody.ReceiveFailureMessage" />,
    /// curl's text for an exit 56 nothing words, which it does not (measured, BL-1144 Notes).
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="failure">The exit 56 message, or <see langword="null" /> when the body ended.</param>
    internal static void ReportChunkedBodyEnd(ITransferEvents events, string? failure)
    {
        if (failure != HttpProxyTunnelChunkedBody.ReceiveFailureMessage)
        {
            events.ReportInfo(failure ?? ChunkReadingDone);
        }
    }

    /// <summary>
    /// Reports the lines curl writes once a CONNECT's <c>2xx</c> reply head has been read:
    /// <c>CONNECT phase completed for HTTP proxy</c> and <c>CONNECT tunnel established,
    /// response &lt;code&gt;</c> (curl 8.21.0, BL-964 Notes).
    /// </summary>
    /// <param name="events">Where the lines go.</param>
    /// <param name="statusCode">The reply's status code.</param>
    internal static void ReportTunnelEstablished(ITransferEvents events, int statusCode)
    {
        events.ReportInfo("CONNECT phase completed for HTTP proxy");
        events.ReportInfo($"CONNECT tunnel established, response {statusCode}");
    }

    /// <summary>
    /// Reports the lines curl writes before a CONNECT to <paramref name="request" />'s target: the
    /// <c>Proxy auth using</c> line when a scheme is picked, then <c>Establishing HTTP proxy tunnel to</c> (or <c>HTTP/2</c>).
    /// </summary>
    /// <param name="events">Where the lines go.</param>
    /// <param name="request">The CONNECT as the proxy's authenticator is asked about it.</param>
    /// <param name="authorization">The <c>Proxy-Authorization</c> value the CONNECT sends, or <see langword="null" />.</param>
    /// <param name="answersChallenge"><see langword="true" /> when the CONNECT answers a <c>407</c>.</param>
    /// <param name="protocol">The protocol the proxy is spoken to with, as the line names it: <c>HTTP</c> or <c>HTTP/2</c>.</param>
    internal static void ReportBeforeConnect(ITransferEvents events, HttpAuthRequest request, string? authorization, bool answersChallenge, string protocol = "HTTP")
    {
        if (PickedScheme(request, authorization, answersChallenge) is { } scheme)
        {
            events.ReportInfo($"Proxy auth using {scheme} with user '{request.Credential?.UserName}'");
        }

        events.ReportInfo($"Establishing {protocol} proxy tunnel to {request.RequestTarget}");
    }

    /// <summary>
    /// Reports each line of the reply head <paramref name="head" /> as a response header, and after
    /// a <c>407</c>'s <c>Proxy-Authenticate</c> line the <c>authentication problem</c> lines for
    /// the Basic or Digest value <paramref name="authorization" /> the CONNECT sent.
    /// </summary>
    /// <param name="events">Where the lines go.</param>
    /// <param name="head">The reply head, its final blank line included.</param>
    /// <param name="statusCode">The reply's status code.</param>
    /// <param name="authorization">The <c>Proxy-Authorization</c> value the CONNECT sent, or <see langword="null" />.</param>
    /// <param name="digestNonceIsStale">
    /// <see langword="true" /> when the reply marks the Digest nonce stale, which curl answers
    /// again without a problem line (BL-864 Notes).
    /// </param>
    /// <param name="afterNegotiateChallenge">
    /// Runs once, after the first <c>Proxy-Authenticate</c> line offering Negotiate, to write what Negotiate said of it.
    /// </param>
    internal static void ReportReplyHead(ITransferEvents events, ReadOnlySpan<byte> head, int statusCode, string? authorization, bool digestNonceIsStale = false, Action? afterNegotiateChallenge = null) =>
        ReportReplyHead(events, head, statusCode == 407 ? RefusedSchemes(authorization, digestNonceIsStale) : [], statusCode, forConnectUdp: false, afterNegotiateChallenge);

    /// <summary>
    /// Reports the reply head as <see cref="ReportReplyHead(ITransferEvents, ReadOnlySpan{byte}, int, string?, bool, Action?)" />
    /// does, and after each <c>Content-Length</c> or <c>Transfer-Encoding</c> line of a reply whose
    /// status ignores them (<see cref="HttpProxyTunnel.IgnoresBodyFields" />) curl 8.21.0's
    /// <c>Ignoring &lt;field&gt; in CONNECT &lt;code&gt; response</c>, <c>CONNECT-UDP</c> when
    /// <paramref name="forConnectUdp" /> (measured, BL-1399).
    /// </summary>
    /// <param name="events">Where the lines go.</param>
    /// <param name="head">The reply head, its final blank line included.</param>
    /// <param name="refusedSchemes">The schemes whose challenges draw a problem line, as <see cref="RefusedSchemes" /> gives them.</param>
    /// <param name="statusCode">The reply's status code.</param>
    /// <param name="forConnectUdp"><see langword="true" /> for a reply to CONNECT-UDP.</param>
    /// <param name="afterNegotiateChallenge">Runs once, after the first <c>Proxy-Authenticate</c> line offering Negotiate.</param>
    internal static void ReportReplyHead(ITransferEvents events, ReadOnlySpan<byte> head, IReadOnlyList<string> refusedSchemes, int statusCode, bool forConnectUdp, Action? afterNegotiateChallenge = null)
    {
        var ignoredFieldLine = HttpProxyTunnel.IgnoresBodyFields(statusCode, forConnectUdp)
            ? $" in {(forConnectUdp ? "CONNECT-UDP" : "CONNECT")} {statusCode:D3} response"
            : null;
        while (!head.IsEmpty)
        {
            var (unfolded, end) = UnfoldFirstLine(head);
            var line = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(unfolded);
            ReportReplyLine(events, line, refusedSchemes, ignoredFieldLine);
            afterNegotiateChallenge = RunAfterNegotiateChallenge(line, afterNegotiateChallenge);
            head = head[end..];
        }
    }

    /// <summary>
    /// The reply head with every obsolete-folded continuation line joined to the header line
    /// before it, as curl 8.23.0 stores it for the header output and <c>%{size_header}</c>
    /// (measured, STD-456): <c>X: a\r\n b\r\n</c> becomes <c>X: a b\r\n</c>.
    /// </summary>
    /// <param name="head">The reply head exactly as read.</param>
    /// <returns>The head with its folded lines joined.</returns>
    internal static byte[] UnfoldedHead(ReadOnlySpan<byte> head)
    {
        var unfoldedHead = new List<byte>(head.Length);
        while (!head.IsEmpty)
        {
            var (unfolded, end) = UnfoldFirstLine(head);
            unfoldedHead.AddRange(unfolded);
            head = head[end..];
        }

        return [.. unfoldedHead];
    }

    // The first header line of head with its obsolete-folded continuation lines joined, and how
    // many bytes of head it and they took.
    private static (List<byte> Unfolded, int End) UnfoldFirstLine(ReadOnlySpan<byte> head)
    {
        var end = EndOfLineAt(head, 0);
        var unfolded = new List<byte>(head[..end].ToArray());
        while (StartsContinuation(head, end))
        {
            var continuationEnd = EndOfLineAt(head, end);
            AppendContinuation(unfolded, head[end..continuationEnd]);
            end = continuationEnd;
        }

        return (unfolded, end);
    }

    // Where the line starting at start ends: just after its line feed, or the end of text.
    private static int EndOfLineAt(ReadOnlySpan<byte> text, int start)
    {
        var lineFeed = text[start..].IndexOf((byte)'\n');
        return lineFeed < 0 ? text.Length : start + lineFeed + 1;
    }

    // Whether the text at start is an obsolete-folded continuation: a line led by a blank.
    private static bool StartsContinuation(ReadOnlySpan<byte> text, int start) =>
        start < text.Length && text[start] is (byte)' ' or (byte)'\t';

    // Joins an obsolete-folded continuation line to the header line before it as curl 8.22.0
    // prints it with -v (BL-6626, STD-394): the line end of the line before is dropped and the
    // continuation's leading blanks become a single space; the blanks that ended the line before\r\n    // are dropped too (upstream test1941: "from \\r\\n the\\t\\r\\n\\t\\tconnect" is "from the connect").
    private static void AppendContinuation(List<byte> unfolded, ReadOnlySpan<byte> continuation)
    {
        var lineEnd = unfolded.Count >= 2 && unfolded[^2] == '\r' ? 2 : 1;
        unfolded.RemoveRange(unfolded.Count - lineEnd, lineEnd);
        var keptLength = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(unfolded).TrimEnd(" \t"u8).Length;
        unfolded.RemoveRange(keptLength, unfolded.Count - keptLength);

        unfolded.Add((byte)' ');
        unfolded.AddRange(continuation.TrimStart(" \t"u8));
    }

    /// <summary>
    /// Reports the failure curl writes as a <c>-v</c> line right after the reply lines it read:
    /// the reply's own message, which curl's <c>failf</c> also writes as a <c>-v</c> line - the
    /// <c>Content-Length</c> line of an exit 8 <see cref="HttpProxyTunnel.UnsupportedContentLength" />
    /// reply, the <c>Recv failure: ...</c> of a read that failed before the reply's first byte
    /// (BL-1449), <c>Proxy CONNECT aborted</c> for a head the proxy closed or reset short, and
    /// <c>CONNECT response too large</c> or <c>Too large response headers: ...</c> (measured with
    /// curl 8.21.0, BL-1455 Notes); <see cref="ProxyConnectClosure.ClosedMessage" /> for a head the proxy closed short
    /// that is taken as a refusal (BL-7096); nothing for a reply that did not fail or that
    /// <see cref="HttpProxyTunnelReply.FailsWithoutVerboseLine" />.
    /// </summary>
    /// <param name="events">Where the line goes.</param>
    /// <param name="reply">The reply read.</param>
    internal static void ReportReplyFailure(ITransferEvents events, HttpProxyTunnelReply reply)
    {
        if (!reply.RefusedLine.IsEmpty)
        {
            events.ReportResponseHeader(reply.RefusedLine.Span);
        }

        if (reply.FailsWithoutVerboseLine)
        {
            return;
        }

        if ((reply.HeadWasCutByClose ? reply.MessageWhenClosed : reply.FailureMessage) is { } endingMessage)
        {
            events.ReportInfo(endingMessage);
        }
    }

    // One reply header line, then the lines curl writes after it: the Ignoring line for a field
    // the status ignores, RespondedChunked for a non-2xx chunked Transfer-Encoding, the problem
    // lines for a refused scheme's challenge.
    private static void ReportReplyLine(ITransferEvents events, ReadOnlySpan<byte> line, IReadOnlyList<string> refusedSchemes, string? ignoredFieldLine)
    {
        events.ReportResponseHeader(line);
        if (ignoredFieldLine is not null)
        {
            ReportIgnoredField(events, line, ignoredFieldLine);
        }

        ReportProblemLines(events, Encoding.Latin1.GetString(line), refusedSchemes);
    }

    // Runs report after a Proxy-Authenticate line offering Negotiate, once, and gives what is left to run.
    private static Action? RunAfterNegotiateChallenge(ReadOnlySpan<byte> line, Action? report)
    {
        const string FieldName = "Proxy-Authenticate:";
        var text = Encoding.Latin1.GetString(line);
        if (report is null
            || !text.StartsWith(FieldName, StringComparison.OrdinalIgnoreCase)
            || HttpNegotiateConnectionState.NegotiateTokenIn(text[FieldName.Length..]) is null)
        {
            return report;
        }

        report();
        return null;
    }

    // The Ignoring line after a Content-Length or Transfer-Encoding line, the name compared
    // without regard to case as curl's checkprefix does; nothing after any other line.
    private static void ReportIgnoredField(ITransferEvents events, ReadOnlySpan<byte> line, string ignoredFieldLine)
    {
        var text = Encoding.Latin1.GetString(line);
        foreach (var field in (string[])["Content-Length", "Transfer-Encoding"])
        {
            if (text.StartsWith(field + ":", StringComparison.OrdinalIgnoreCase))
            {
                events.ReportInfo($"Ignoring {field}{ignoredFieldLine}");
            }
        }
    }

    /// <summary>
    /// Whether an unanswered reply draws curl's <c>authproblem</c>, the <c>&lt;scheme&gt; authentication problem,
    /// ignoring.</c> line (STD-227): a <c>407</c> whose <c>Proxy-Authenticate</c> offers one of the
    /// <see cref="RefusedSchemes" />, whose line
    /// <see cref="ReportReplyHead(ITransferEvents, ReadOnlySpan{byte}, int, string?, bool, Action?)" /> writes; or one that
    /// sent NTLM and is offered a bare <c>NTLM</c>, whose line the authenticator writes (ADR-1718).
    /// </summary>
    /// <param name="statusCode">The reply's status code.</param>
    /// <param name="proxyAuthenticate">The reply's <c>Proxy-Authenticate</c> values.</param>
    /// <param name="authorization">The <c>Proxy-Authorization</c> value the CONNECT sent, or <see langword="null" />.</param>
    /// <param name="holdsDigestNonce">Whether an earlier CONNECT for this tunnel was answered with Digest.</param>
    /// <returns><see langword="true" /> when the problem line is drawn.</returns>
    internal static bool DrawsAuthenticationProblem(int statusCode, IReadOnlyList<string> proxyAuthenticate, string? authorization, bool holdsDigestNonce = false) =>
        statusCode == 407
            && (OffersRefusedScheme(proxyAuthenticate, authorization, holdsDigestNonce) || RefusesSentNtlm(proxyAuthenticate, authorization));

    private static bool OffersRefusedScheme(IReadOnlyList<string> proxyAuthenticate, string? authorization, bool holdsDigestNonce) =>
        RefusedSchemes(authorization, DigestStaleChallenge.IsOfferedIn(proxyAuthenticate), holdsDigestNonce)
            .Any(scheme => proxyAuthenticate.Any(value => value.Split(',').Any(challenge => Offers(challenge.Trim(), scheme))));

    // A bare NTLM challenge, one with no Type 2 message, to a CONNECT that sent an NTLM value.
    private static bool RefusesSentNtlm(IReadOnlyList<string> proxyAuthenticate, string? authorization) =>
        authorization is not null
            && SchemeOf(authorization) == "NTLM"
            && proxyAuthenticate.Any(value => value.Split(',').Any(challenge => challenge.Trim().Equals("NTLM", StringComparison.OrdinalIgnoreCase)));

    internal static void ReportProblemLines(ITransferEvents events, string line, IReadOnlyList<string> refusedSchemes)
    {
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 || !string.Equals(line[..colon], "Proxy-Authenticate", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        foreach (var challenge in line[(colon + 1)..].Split(','))
        {
            if (refusedSchemes.FirstOrDefault(scheme => Offers(challenge.Trim(), scheme)) is { } refused)
            {
                events.ReportInfo($"{refused} authentication problem, ignoring.");
            }
        }
    }

    /// <summary>
    /// The scheme curl names before a CONNECT: Digest or Negotiate for a first CONNECT with it the one
    /// scheme allowed and a user, which sends no value yet (or whose context made no token); else the scheme the value starts with
    /// when it is Basic, Digest, NTLM or Negotiate; else none.
    /// </summary>
    private static string? PickedScheme(HttpAuthRequest request, string? authorization, bool answersChallenge) =>
        authorization switch
        {
            null => NamedBeforeAnyValue(request, answersChallenge),
            // The empty answer of a Negotiate context that made no token is still Negotiate's (STD-563).
            "" => "Negotiate",
            _ => NamedScheme(SchemeOf(authorization)),
        };

    // curl names Digest or Negotiate before a first CONNECT with no value, when it is the one scheme allowed and -U is given.
    private static string? NamedBeforeAnyValue(HttpAuthRequest request, bool answersChallenge) =>
        PicksDigestBeforeAnyValue(request, answersChallenge)
            ? "Digest"
            : !answersChallenge && request.AllowedSchemes == HttpAuthSchemes.Negotiate && request.Credential is not null ? "Negotiate" : null;

    private static bool PicksDigestBeforeAnyValue(HttpAuthRequest request, bool answersChallenge) =>
        !answersChallenge && request.AllowedSchemes == HttpAuthSchemes.Digest && request.Credential is not null;

    private static string? NamedScheme(string scheme) => scheme is "Basic" or "Digest" or "NTLM" or "Negotiate" ? scheme : null;

    /// <summary>
    /// The schemes a <c>407</c> refuses by offering them again: Basic when the CONNECT sent it, and Digest when it sent
    /// that or an earlier CONNECT for the tunnel did, so that the proxy's nonce is held, unless the <c>407</c> marks the
    /// nonce stale (curl 8.24.0, BL-7549).
    /// </summary>
    /// <param name="authorization">The <c>Proxy-Authorization</c> value the CONNECT sent, or <see langword="null" />.</param>
    /// <param name="digestNonceIsStale">Whether the <c>407</c> marks the Digest nonce stale.</param>
    /// <param name="holdsDigestNonce">Whether an earlier CONNECT for this tunnel was answered with Digest.</param>
    /// <returns>The schemes, none when there is nothing to refuse.</returns>
    internal static IReadOnlyList<string> RefusedSchemes(string? authorization, bool digestNonceIsStale, bool holdsDigestNonce = false)
    {
        string[] basic = Sent(authorization, "Basic") ? ["Basic"] : [];
        string[] digest = !digestNonceIsStale && (holdsDigestNonce || Sent(authorization, "Digest")) ? ["Digest"] : [];
        return [.. basic, .. digest];
    }

    private static bool Sent(string? authorization, string scheme) => authorization is not null && SchemeOf(authorization) == scheme;

    private static string SchemeOf(string authorization) => authorization.Split(' ', 2)[0];

    /// <summary>
    /// Decides whether a challenge starts with <paramref name="scheme" />, in any case, followed by
    /// its end or white space, as curl's <c>is_valid_auth_separator</c> does.
    /// </summary>
    internal static bool Offers(string challenge, string scheme) =>
        challenge.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)
            && (challenge.Length == scheme.Length || char.IsWhiteSpace(challenge[scheme.Length]));
}
