using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// What a <c>407</c> to a CONNECT that sent a Negotiate token came to: the next
    /// <c>Proxy-Authorization</c>, if any; the authenticator's failure, if any; whether Negotiate failed
    /// (curl's <c>authproblem</c>); and the <c>-v</c> lines reported meanwhile.
    /// </summary>
    private sealed record ProxyNegotiateStep(string? Answer, ConnectResult? Failure, bool Failed, HeldInfoLineEvents Lines);

    /// <summary>
    /// Steps Negotiate on a <c>407</c> offering it to a CONNECT that sent a Negotiate token, as curl
    /// 8.24.0's <c>Curl_input_negotiate</c> does while it reads the header: a bare challenge, or a token
    /// the context cannot take, fails the exchange after a token was sent
    /// (<see cref="HttpNegotiateConnectionState.FailAfterTokenSent" />), so no further CONNECT is sent.
    /// Gives <see langword="null" /> for any other reply, which is answered once its head is written.
    /// </summary>
    private async ValueTask<ProxyNegotiateStep?> StepProxyNegotiateAsync(
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string? sentAuthorization,
        bool sentAnswersChallenge,
        CancellationToken cancellationToken)
    {
        if (reply.StatusCode != 407 || NegotiateTokenOffered(reply) is not { } token)
        {
            return null;
        }

        if (IsNegotiateValue(sentAuthorization))
        {
            return await StepNegotiateAfterASentTokenAsync(reply, tunnel, sentAuthorization!, token, sentAnswersChallenge, cancellationToken).ConfigureAwait(false);
        }

        return SentNoNegotiateTokenItPicked(tunnel, sentAuthorization)
            ? await StepNegotiateWithoutASentTokenAsync(reply, tunnel, cancellationToken).ConfigureAwait(false)
            : null;
    }

    private async ValueTask<ProxyNegotiateStep> StepNegotiateAfterASentTokenAsync(
        HttpProxyTunnelReply reply,
        TunnelRequest tunnel,
        string sentAuthorization,
        string token,
        bool sentAnswersChallenge,
        CancellationToken cancellationToken)
    {
        var lines = new HeldInfoLineEvents();
        var state = new HttpNegotiateConnectionState { Stage = HttpNegotiateStage.Done };
        if (token.Length == 0)
        {
            state.FailAfterTokenSent(lines);
        }

        var request = ProxyAuthRequestOf(tunnel.Destination, tunnel.Proxy) with { Events = lines, NegotiateConnection = state };
        try
        {
            var answer = await ProxyAuthenticator.ContinueAuthorizationAsync(request, sentAuthorization, !sentAnswersChallenge, reply.ProxyAuthenticate, cancellationToken).ConfigureAwait(false);
            return new(state.ClosesConnection ? null : answer, null, state.ClosesConnection, lines);
        }
        catch (HttpAuthenticationFailedException failure)
        {
            return new(null, ConnectResult.Failed(failure.ExitCode, failure.Message), true, lines);
        }
    }

    // --proxy-negotiate whose context made no token for the first CONNECT: Negotiate is picked and nothing was sent.
    private bool SentNoNegotiateTokenItPicked(TunnelRequest tunnel, string? sentAuthorization) =>
        sentAuthorization is null && tunnel.Proxy.Credential is not null && _proxyTunnelOptions.ProxyAuthSchemes == HttpAuthSchemes.Negotiate;

    // curl steps the context again for the challenge, so its failure's line follows the Proxy-Authenticate line, and
    // ends on it: none of the refusal's body is read and no Ignore line is written (measured, BL-7103).
    private async ValueTask<ProxyNegotiateStep> StepNegotiateWithoutASentTokenAsync(HttpProxyTunnelReply reply, TunnelRequest tunnel, CancellationToken cancellationToken)
    {
        var lines = new HeldInfoLineEvents();
        try
        {
            var answer = await CreateProxyAuthorizationAsync(tunnel.Destination, tunnel.Proxy, reply.ProxyAuthenticate, lines, cancellationToken).ConfigureAwait(false);
            return new(answer, null, answer is null, lines);
        }
        catch (HttpAuthenticationFailedException failure)
        {
            return new(null, ConnectResult.Failed(failure.ExitCode, failure.Message), true, lines);
        }
    }

    // The token of the first Negotiate challenge the reply offers: empty for a bare one, null for none.
    private static string? NegotiateTokenOffered(HttpProxyTunnelReply reply) =>
        reply.ProxyAuthenticate.Select(HttpNegotiateConnectionState.NegotiateTokenIn).FirstOrDefault(token => token is not null);
}
