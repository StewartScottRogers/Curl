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
        HttpAuthSchemes triedSchemes,
        ProxyNegotiateStep? negotiate,
        CancellationToken cancellationToken)
    {
        if (reply.StatusCode != 407)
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
            // curl steps the context once more for this 407, so -v shows its failure again, and sends nothing.
            await CreateProxyAuthorizationAsync(tunnel.Destination, tunnel.Proxy, reply.ProxyAuthenticate, tunnel.AuthenticatorEvents, cancellationToken).ConfigureAwait(false);
            return await GiveUpOnUnanswered407Async(connection, reply, tunnel, sentAuthorization, cancellationToken).ConfigureAwait(false);
        }

        return await AnswerUnfailed407Async(connection, reply, tunnel, sentAuthorization, sentAnswersChallenge, triedSchemes, negotiate, cancellationToken).ConfigureAwait(false);
    }

    // Answers a 407 that Negotiate did not fail on: with the step Negotiate already took, else with what the authenticator says now.
    private async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> AnswerUnfailed407Async(
        IConnection connection,
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? sentAuthorization,
        bool sentAnswersChallenge,
        HttpAuthSchemes triedSchemes,
        ProxyNegotiateStep? negotiate,
        CancellationToken cancellationToken)
    {
        var (answer, authenticationFailure) = negotiate is null
            ? await AskAuthenticatorToAnswer407Async(reply, tunnel, sentAuthorization, sentAnswersChallenge, triedSchemes, cancellationToken).ConfigureAwait(false)
            : (negotiate.Answer, null);
        if (authenticationFailure is not null)
        {
            return (null, false, authenticationFailure);
        }

        return answer is null
            ? await GiveUpOnUnanswered407Async(connection, reply, tunnel, sentAuthorization, cancellationToken).ConfigureAwait(false)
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
        string? sentAuthorization,
        CancellationToken cancellationToken)
    {
        if (ConnectTunnelVerboseLines.DrawsAuthenticationProblem(reply.StatusCode, reply.ProxyAuthenticate, sentAuthorization))
        {
            return (null, false, null);
        }

        if (!reply.IsChunked)
        {
            // curl 8.23.0 says it ignores the unanswered 407's Content-Length body too (measured, STD-395).
            ConnectTunnelVerboseLines.ReportIgnoredBody(tunnel.Target.Events, reply.ContentLength);

            // curl 8.24.0 reads the body of a 407 that is no authentication problem, under the transfer's timeouts, so a body
            // that keeps arriving ends with exit 28 (upstream test5032); a body the proxy cuts short is exit 56
            // "Proxy CONNECT aborted" (measured, STD-476).
            var bodyRead = await HttpProxyTunnel.DiscardBodyAsync(connection, reply.ContentLength, cancellationToken).ConfigureAwait(false);
            return (null, false, bodyRead ? null : ConnectResult.Failed(CurlExitCode.RecvError, HttpProxyTunnel.ConnectAbortedMessage));
        }

        return (null, false, await DiscardChunkedBodyAsync(connection, tunnel.Target.Events, cancellationToken).ConfigureAwait(false));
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
        HttpAuthSchemes triedSchemes,
        CancellationToken cancellationToken)
    {
        try
        {
            var answer = sentAuthorization is null || AnswersStaleDigest(sentAuthorization, reply)
                ? await CreateProxyAuthorizationAsync(tunnel.Destination, tunnel.Proxy, reply.ProxyAuthenticate, tunnel.AuthenticatorEvents, cancellationToken).ConfigureAwait(false)
                : await AnswerRejectedCredentialAsync(reply, tunnel, sentAuthorization, sentAnswersChallenge, triedSchemes, cancellationToken).ConfigureAwait(false);
            return (answer, null);
        }
        catch (HttpAuthenticationFailedException failure)
        {
            return (null, FailedToAnswer407(tunnel, failure));
        }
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
    /// Answers a <c>407</c> to a CONNECT that sent a credential: with the Basic or Digest scheme
    /// it offers that no CONNECT has been answered with yet, as <c>--proxy-anyauth</c> goes on
    /// to Basic after a Digest answer is refused (curl 8.23.0, upstream test2824, BL-6263); else
    /// as the next leg of the handshake behind <paramref name="sentAuthorization" />, which only
    /// NTLM and Negotiate go on from.
    /// </summary>
    private ValueTask<string?> AnswerRejectedCredentialAsync(
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string sentAuthorization,
        bool sentAnswersChallenge,
        HttpAuthSchemes triedSchemes,
        CancellationToken cancellationToken)
    {
        var request = ProxyAuthRequestOf(tunnel.Destination, tunnel.Proxy) with { Events = tunnel.AuthenticatorEvents };
        var untried = ProxyAuthSchemeRetry.SchemeSent(sentAuthorization) == HttpAuthSchemes.None
            ? HttpAuthSchemes.None
            : ProxyAuthSchemeRetry.UntriedOffered(reply.ProxyAuthenticate, request.AllowedSchemes, triedSchemes);
        return untried == HttpAuthSchemes.None
            ? ProxyAuthenticator.ContinueAuthorizationAsync(request, sentAuthorization, !sentAnswersChallenge, reply.ProxyAuthenticate, cancellationToken)
            : ProxyAuthenticator.CreateAuthorizationAsync(request with { AllowedSchemes = untried }, reply.ProxyAuthenticate, cancellationToken);
    }

    /// <summary>
    /// Decides whether <paramref name="reply" /> marks the nonce of the Digest answer
    /// <paramref name="sentAuthorization" /> stale, so it is answered afresh with the new nonce,
    /// as curl 8.21.0 does (BL-864 Notes).
    /// </summary>
    private static bool AnswersStaleDigest(string sentAuthorization, HttpProxyTunnelReply reply) =>
        sentAuthorization.StartsWith("Digest ", StringComparison.Ordinal) && DigestStaleChallenge.IsOfferedIn(reply.ProxyAuthenticate);

    /// <summary>
    /// Discards the body of a reply that leaves the connection reusable, so
    /// <paramref name="answer" /> goes on it: a <c>Content-Length</c> body the proxy cuts short is the
    /// tunnel's exit 56 <c>Proxy CONNECT aborted</c> (measured with curl 8.24.0, STD-554), as is a chunked
    /// body that is malformed or cut short (BL-862 Notes). The body's
    /// <c>-v</c> lines go to <paramref name="events" /> as <see cref="ConnectTunnelVerboseLines" />
    /// words them (BL-1144, BL-1146).
    /// </summary>
    private static async ValueTask<(string? Answer, bool OnThisConnection, ConnectResult? Failure)> DiscardRejectedBodyAsync(
        IConnection connection,
        HttpProxyTunnelReply reply,
        string answer,
        ITransferEvents events,
        CancellationToken cancellationToken)
    {
        if (!reply.IsChunked)
        {
            ConnectTunnelVerboseLines.ReportIgnoredBody(events, reply.ContentLength);
            return await HttpProxyTunnel.DiscardBodyAsync(connection, reply.ContentLength, cancellationToken).ConfigureAwait(false)
                ? (answer, true, null)
                : (null, false, ConnectResult.Failed(CurlExitCode.RecvError, HttpProxyTunnel.ConnectAbortedMessage));
        }

        var failure = await DiscardChunkedBodyAsync(connection, events, cancellationToken).ConfigureAwait(false);
        return failure is null
            ? (answer, true, null)
            : (null, false, failure);
    }

    /// <summary>
    /// Discards a reply's chunked body with its <c>-v</c> lines, returning <see langword="null" />
    /// once it has ended, else the exit 56 failure curl 8.21.0 gives up with (BL-862 Notes).
    /// </summary>
    private static async ValueTask<ConnectResult?> DiscardChunkedBodyAsync(IConnection connection, ITransferEvents events, CancellationToken cancellationToken)
    {
        events.ReportInfo(ConnectTunnelVerboseLines.IgnoreChunkedBody);
        var failure = await HttpProxyTunnel.DiscardChunkedBodyAsync(connection, cancellationToken).ConfigureAwait(false);
        ConnectTunnelVerboseLines.ReportChunkedBodyEnd(events, failure);
        return failure is null ? null : ConnectResult.Failed(CurlExitCode.RecvError, failure);
    }
}
