using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// The <c>Proxy-Authorization</c> that answers <paramref name="reply" />, and whether it goes
    /// on the same connection, its body discarded: none unless the reply is a <c>407</c> the
    /// authenticator answers - afresh when the CONNECT sent nothing, and through
    /// <see cref="IHttpAuthenticator.ContinueAuthorizationAsync" /> when it sent a credential, which
    /// only NTLM and Negotiate go on from, so curl 8.21.0's giving up on Basic or Digest sent and
    /// challenged again stays. An empty answer (<c>--proxy-anyauth</c> picking a Negotiate
    /// context that makes no token) sends the CONNECT once more with no <c>Proxy-Authorization</c>,
    /// and gives up on the <c>407</c> to that one (measured with curl 8.24.0, STD-563). A failure the authenticator reports,
    /// such as an NTLM Type 2 SSPI cannot answer, is the tunnel's failure with its exit code.
    /// </summary>
    private async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> AnswerProxyChallengeAsync(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? sentAuthorization,
        bool sentAnswersChallenge,
        ProxyNegotiateStep? negotiate,
        CancellationToken cancellationToken)
    {
        if (!IsReadable407(reply))
        {
            EndProxyAuthorization(sentAuthorization);
            return (null, false, null);
        }

        if (negotiate is { Failed: true })
        {
            // curl's authproblem: it reads none of the refusal's body and writes no Ignore line (measured, BL-6998).
            return (null, false, negotiate.Failure);
        }

        if (sentAuthorization is { Length: 0 })
        {
            return await GiveUpAfterEmptyAnswerAsync(connection, reply, tunnel, sentAuthorization, cancellationToken).ConfigureAwait(false);
        }

        return await AnswerUnfailed407Async(connection, reply, tunnel, sentAuthorization, sentAnswersChallenge, negotiate, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsReadable407(HttpProxyTunnelReply reply) => reply.StatusCode == 407 && reply.FailureMessage is null;

    // curl steps the context once more for the 407 to an empty answer, so -v shows its failure again, and sends nothing.
    private async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> GiveUpAfterEmptyAnswerAsync(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string sentAuthorization,
        CancellationToken cancellationToken)
    {
        await CreateProxyAuthorizationAsync(tunnel.Destination, tunnel.Proxy, reply.ProxyAuthenticate, tunnel.AuthenticatorEvents, cancellationToken).ConfigureAwait(false);
        return await GiveUpOnUnanswered407Async(connection, reply, tunnel, cancellationToken).ConfigureAwait(false);
    }

    // Answers a 407 that Negotiate did not fail on: with the step Negotiate already took, else with what the authenticator says now.
    private async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> AnswerUnfailed407Async(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? sentAuthorization,
        bool sentAnswersChallenge,
        ProxyNegotiateStep? negotiate,
        CancellationToken cancellationToken)
    {
        var (answer, authenticationFailure) = negotiate is null
            ? await AskAuthenticatorToAnswer407Async(reply, tunnel, sentAuthorization, sentAnswersChallenge, cancellationToken).ConfigureAwait(false)
            : (negotiate.Answer, null);
        if (authenticationFailure is not null)
        {
            return (null, false, authenticationFailure);
        }

        return answer is null
            ? await GiveUpOnUnanswered407Async(connection, reply, tunnel, cancellationToken).ConfigureAwait(false)
            : await SendAnswerAfterRejectedBodyAsync(connection, reply, tunnel, answer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the exchange for a <c>407</c> nothing answers. One that draws curl's <c>authproblem</c>
    /// (<see cref="ConnectTunnelVerboseLines.DrawsAuthenticationProblem" />) is given up on at once, its body unread and no
    /// <c>Ignore</c> line written; the body of any other is read first, chunked or <c>Content-Length</c>, so a malformed
    /// one is exit 56, not exit 7 (measured with curl 8.24.0, STD-475, BL-7003, ADR-1718; upstream test1715).
    /// </summary>
    private static async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> GiveUpOnUnanswered407Async(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        CancellationToken cancellationToken)
    {
        if (reply.DrewAuthenticationProblem)
        {
            return (null, false, null);
        }

        // curl 8.24.0 reads the body of a 407 that is no authentication problem, under the transfer's timeouts, so a body
        // that keeps arriving ends with exit 28 (upstream test5032); a body the proxy cuts short is exit 56
        // "Proxy CONNECT aborted" (measured, STD-476), or the refusal ProxyConnectClosure tells apart (BL-7096).
        var ending = await DiscardReplyBodyAsync(connection, reply, tunnel.Target.Events, cancellationToken).ConfigureAwait(false);
        return (null, false, BodyFailure(ending));
    }

    /// <summary>
    /// Deals with the body of the <c>407</c> that <paramref name="answer" /> answers: discarded on the
    /// same connection when the reply leaves it reusable, else ignored with the connection closing.
    /// </summary>
    private static async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> SendAnswerAfterRejectedBodyAsync(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string answer,
        CancellationToken cancellationToken)
    {
        if (reply.LeavesConnectionReusable)
        {
            return await DiscardRejectedBodyAsync(connection, reply, answer, tunnel.Target.Events, cancellationToken).ConfigureAwait(false);
        }

        // The closing proxy's body is ignored too: curl 8.23.0 says so before "Connect me again
        // please" (measured, STD-377).
        if (!reply.IsChunked)
        {
            ConnectTunnelVerboseLines.ReportIgnoredBody(tunnel.Target.Events, reply.ContentLength);
        }

        return (answer, false, null);
    }

    /// <summary>
    /// Asks the authenticator for the <c>Proxy-Authorization</c> that answers the <c>407</c>
    /// <paramref name="reply" />: afresh when the CONNECT sent none or the reply marks its Digest
    /// nonce stale, else as the next leg of the handshake behind
    /// <paramref name="sentAuthorization" />. A failure the authenticator reports is returned as
    /// the tunnel's failure with its exit code.
    /// </summary>
    private async ValueTask<(string? Answer, ConnectResult? Failure)> AskAuthenticatorToAnswer407Async(
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? sentAuthorization,
        bool sentAnswersChallenge,
        CancellationToken cancellationToken)
    {
        try
        {
            var repeats = TakeRepeatOfKeptAnswer(reply, tunnel, sentAuthorization);
            var answer = sentAuthorization is null || AnswersStaleDigest(sentAuthorization, reply)
                ? await CreateProxyAuthorizationAsync(tunnel.Destination, tunnel.Proxy, reply.ProxyAuthenticate, tunnel.AuthenticatorEvents, cancellationToken).ConfigureAwait(false)
                : repeats
                    ? ProxyAuthenticator.RepeatAuthorization(ProxyAuthRequestOf(tunnel.Destination, tunnel.Proxy) with { Events = tunnel.AuthenticatorEvents }, sentAuthorization)
                    : await AnswerRejectedCredentialAsync(reply, tunnel, sentAuthorization, sentAnswersChallenge, cancellationToken).ConfigureAwait(false);
            tunnel.HoldsDigestNonce.Value |= IsDigest(sentAuthorization) || IsDigest(answer);
            return (answer, null);
        }
        catch (HttpAuthenticationFailedException failure)
        {
            return (null, FailedToAnswer407(tunnel, failure));
        }
    }

    private static bool IsDigest(string? authorization) => ProxyAuthSchemeRetry.SchemeSent(authorization) == HttpAuthSchemes.Digest;

    // Whether this 407, the first CONNECT's, refuses a kept Digest answer that goes once more: an earlier transfer ended
    // refused and the 407 offers Digest. curl keeps the nonce it sent whatever this 407 names (measured, BL-7609). Only the
    // first 407 can, so asking uses the chance up.
    private static bool TakeRepeatOfKeptAnswer(HttpProxyTunnelReply reply, TunnelRequest tunnel, string? sentAuthorization)
    {
        var repeats = tunnel.RepeatsKeptAnswer.Value;
        tunnel.RepeatsKeptAnswer.Value = false;
        return repeats && IsDigest(sentAuthorization) && ProxyAuthSchemeRetry.AllowedOffered(reply.ProxyAuthenticate, HttpAuthSchemes.Digest) == HttpAuthSchemes.Digest;
    }

    // The authenticator's failure as the tunnel's. A Digest challenge SSPI refuses (exit 94) is, to curl 8.24.0's Schannel
    // build, the CONNECT that could not be sent (STD-563).
    private static ConnectResult FailedToAnswer407(TunnelRequest tunnel, HttpAuthenticationFailedException failure)
    {
        if (!tunnel.AuthenticatorEvents.SawSchannelFailure)
        {
            return ConnectResult.Failed(failure.ExitCode, failure.Message);
        }

        tunnel.Target.Events.ReportInfo(FailedSendingConnectMessage);
        return ConnectResult.Failed(failure.ExitCode, FailedSendingConnectMessage);
    }

    private const string FailedSendingConnectMessage = "Failed sending CONNECT to proxy";

    /// <summary>
    /// Answers a <c>407</c> to a CONNECT that sent a credential: afresh with the Basic or Digest it offers,
    /// when it draws no authentication problem, as <c>--proxy-anyauth</c> goes on from a refused Digest answer to
    /// Basic (upstream test2824, BL-6263) and from Basic to Digest, as often as the proxy changes (curl 8.24.0, BL-7549); else
    /// as the next leg of the handshake behind <paramref name="sentAuthorization" />, which only
    /// NTLM and Negotiate go on from.
    /// </summary>
    private ValueTask<string?> AnswerRejectedCredentialAsync(
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string sentAuthorization,
        bool sentAnswersChallenge,
        CancellationToken cancellationToken)
    {
        var request = ProxyAuthRequestOf(tunnel.Destination, tunnel.Proxy) with { Events = tunnel.AuthenticatorEvents };
        var offered = reply.DrewAuthenticationProblem || ProxyAuthSchemeRetry.SchemeSent(sentAuthorization) == HttpAuthSchemes.None
            ? HttpAuthSchemes.None
            : ProxyAuthSchemeRetry.AllowedOffered(reply.ProxyAuthenticate, request.AllowedSchemes);
        return offered == HttpAuthSchemes.None
            ? ProxyAuthenticator.ContinueAuthorizationAsync(request, sentAuthorization, !sentAnswersChallenge, reply.ProxyAuthenticate, cancellationToken)
            : ProxyAuthenticator.CreateAuthorizationAsync(request with { AllowedSchemes = offered }, reply.ProxyAuthenticate, cancellationToken);
    }

    /// <summary>
    /// Decides whether <paramref name="reply" /> marks the nonce of the Digest answer
    /// <paramref name="sentAuthorization" /> stale, so it is answered afresh with the new nonce,
    /// as curl 8.21.0 does (BL-864 Notes).
    /// </summary>
    private static bool AnswersStaleDigest(string sentAuthorization, HttpProxyTunnelReply reply) =>
        sentAuthorization.StartsWith("Digest ", StringComparison.Ordinal) && DigestStaleChallenge.IsOfferedIn(reply.ProxyAuthenticate);

    /// <summary>
    /// Discards the body of a reply that leaves the connection reusable, so <paramref name="answer" /> goes on it: a
    /// body the proxy cuts short is the tunnel's exit 56 <c>Proxy CONNECT aborted</c> (measured with curl 8.24.0,
    /// STD-554), as is a malformed chunked one with its own message (BL-862 Notes), unless
    /// <see cref="ProxyConnectClosure" /> takes the close as a refusal: the answer then goes on a new connection.
    /// </summary>
    private static async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> DiscardRejectedBodyAsync(
        IConnection connection,
        HttpProxyTunnelReply reply,
        string answer,
        ITransferEvents events,
        CancellationToken cancellationToken)
    {
        var ending = await DiscardReplyBodyAsync(connection, reply, events, cancellationToken).ConfigureAwait(false);
        return BodyFailure(ending) is { } failure
            ? (null, false, failure)
            : (answer, ending is null, null);
    }

    /// <summary>
    /// Discards a reply's body, chunked or <c>Content-Length</c>, with its <c>-v</c> lines as
    /// <see cref="ConnectTunnelVerboseLines" /> words them (BL-1144, BL-1146, STD-395), the message it ended early with
    /// included (measured with curl 8.24.0, STD-564).
    /// </summary>
    /// <returns><see langword="null" /> once the body has ended, else the message.</returns>
    private static async ValueTask<string?> DiscardReplyBodyAsync(IConnection connection, HttpProxyTunnelReply reply, ITransferEvents events, CancellationToken cancellationToken)
    {
        if (reply.IsChunked)
        {
            events.ReportInfo(ConnectTunnelVerboseLines.IgnoreChunkedBody);
            var chunkedEnding = await HttpProxyTunnel.DiscardChunkedBodyAsync(connection, reply.MessageWhenClosed, cancellationToken).ConfigureAwait(false);
            ConnectTunnelVerboseLines.ReportChunkedBodyEnd(events, chunkedEnding);
            return chunkedEnding;
        }

        ConnectTunnelVerboseLines.ReportIgnoredBody(events, reply.ContentLength);
        var ending = await HttpProxyTunnel.DiscardBodyAsync(connection, reply.ContentLength, reply.MessageWhenClosed, cancellationToken).ConfigureAwait(false);
        if (ending is not null)
        {
            events.ReportInfo(ending);
        }

        return ending;
    }

    // The exit 56 failure of a body that ended early, or null when it ended, or the close is taken as a refusal.
    private static ConnectResult? BodyFailure(string? ending) =>
        ending is null or ProxyConnectClosure.ClosedMessage ? null : ConnectResult.Failed(CurlExitCode.RecvError, ending);
}
