using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that follows the state of Negotiate authentication to the origin on a connection (BL-6730, ADR-1628).
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// The line curl 8.23.0's <c>Curl_output_negotiate</c> writes before a request that starts a new
    /// Negotiate context on a connection whose last exchange succeeded without persistent
    /// authentication (measured on Linux against Apache with <c>mod_auth_gssapi</c>, BL-6730).
    /// </summary>
    internal const string NegotiateCleanupLine = "Curl_output_negotiate, no persistent authentication: cleanup existing context";

    /// <summary>
    /// The line curl 8.23.0's <c>Curl_input_negotiate</c> writes when a bare <c>Negotiate</c>
    /// challenge answers a request on a connection whose exchange had succeeded.
    /// </summary>
    internal const string NegotiateAuthRestartedLine = "Negotiate auth restarted";

    /// <summary>What a Negotiate challenge or <c>Authorization</c> value starts with.</summary>
    private const string NegotiateScheme = "Negotiate";

    /// <summary>
    /// Gives the plan a request goes out with on a connection that keeps Negotiate state, and moves
    /// that state as curl 8.23.0's <c>Curl_output_negotiate</c> does for a request Negotiate is picked
    /// for (<see cref="HttpNegotiateInfoLines.PicksNegotiate" />): once an exchange succeeded with
    /// persistent authentication (a token answered a challenge's token, or <c>Persistent-Auth: true</c>)
    /// the request goes without <c>Authorization</c>; once one succeeded without it, the request
    /// cleans the context up, which <c>-v</c> shows with <see cref="NegotiateCleanupLine" />, and
    /// carries a new token. Any other request, and a connection that keeps no state, goes as planned.
    /// </summary>
    /// <param name="plan">The request as planned.</param>
    /// <param name="state">The connection's Negotiate state, or <see langword="null" /> for none.</param>
    /// <returns>The plan to send, and whether the request cleans up the connection's context.</returns>
    private static (HttpRequestPlan Plan, bool CleansUpContext) PlanForNegotiateState(HttpRequestPlan plan, HttpNegotiateConnectionState? state) =>
        state is not null && PicksNegotiate(plan) ? PlanForNegotiateRequest(plan, state) : (plan, false);

    /// <summary>
    /// Gives <see cref="PlanForNegotiateState" />'s answer for a request Negotiate is picked for, on a
    /// connection that keeps <paramref name="state" />.
    /// </summary>
    private static (HttpRequestPlan Plan, bool CleansUpContext) PlanForNegotiateRequest(HttpRequestPlan plan, HttpNegotiateConnectionState state)
    {
        NoteRequestsBefore(state);
        state.HasNegotiateData = false;
        if (IsAuthenticated(state) && !state.NoAuthPersist)
        {
            return (plan.WithAuthorizationSentAgain(null), false);
        }

        bool cleansUp = CleansUpContext(state);
        NoteTokenSent(state, plan.Authorization);
        return (plan, cleansUp);
    }

    /// <summary>
    /// Decides whether the connection is kept after the exchange: <paramref name="keepsAlive" /> says so, and
    /// Negotiate did not fail on it after a token was sent (<see cref="HttpNegotiateConnectionState.ClosesConnection" />),
    /// as curl 8.24.0's <c>http_auth_nego_fail</c> closes the connection then (STD-496).
    /// </summary>
    /// <param name="state">The connection's Negotiate state, or <see langword="null" /> for none.</param>
    /// <param name="keepsAlive">What <see cref="KeepsAlive" /> says of the exchange.</param>
    private static bool KeepsUnlessNegotiateClosed(HttpNegotiateConnectionState? state, bool keepsAlive) =>
        keepsAlive && state?.ClosesConnection != true;

    /// <summary>Decides whether curl picks Negotiate for the request <paramref name="plan" /> sends (<see cref="HttpNegotiateInfoLines.PicksNegotiate" />).</summary>
    private static bool PicksNegotiate(HttpRequestPlan plan) =>
        HttpNegotiateInfoLines.PicksNegotiate(plan.AuthRequest, plan.Authorization, plan.AuthorizationAnswersChallenge);

    /// <summary>Decides whether a request on the connection already carried a token, so the connection is authenticated: <see cref="HttpNegotiateStage.Done" /> or <see cref="HttpNegotiateStage.Succeeded" />.</summary>
    private static bool IsAuthenticated(HttpNegotiateConnectionState state) =>
        state.Stage is HttpNegotiateStage.Done or HttpNegotiateStage.Succeeded;

    /// <summary>Decides whether the next request cleans the context up: the exchange succeeded without persistent authentication.</summary>
    private static bool CleansUpContext(HttpNegotiateConnectionState state) =>
        state.NoAuthPersist && state.Stage == HttpNegotiateStage.Succeeded;

    /// <summary>
    /// Notes what the exchange so far says before the next request: a challenge's token answered
    /// means more than one request (<see cref="HttpNegotiateConnectionState.HasMultipleRequests" />),
    /// and after a success the authentication persists only when it took more than one, unless a
    /// <c>Persistent-Auth</c> header said otherwise.
    /// </summary>
    private static void NoteRequestsBefore(HttpNegotiateConnectionState state)
    {
        if (state.Stage == HttpNegotiateStage.Received)
        {
            state.HasMultipleRequests |= state.HasNegotiateData;
        }
        else if (state.Stage == HttpNegotiateStage.Succeeded && !state.HasPersistentAuthHeader)
        {
            state.NoAuthPersist = !state.HasMultipleRequests;
        }
    }

    /// <summary>
    /// Notes the request about to go: after the context of a success without persistent
    /// authentication is cleaned up, a request with a Negotiate token is
    /// <see cref="HttpNegotiateStage.Done" />, and one whose context made no token starts the
    /// connection over, as curl resets it when the context fails.
    /// </summary>
    private static void NoteTokenSent(HttpNegotiateConnectionState state, string? authorization)
    {
        if (CleansUpContext(state))
        {
            state.Reset();
        }

        if (CarriesNegotiateToken(authorization))
        {
            state.Stage = HttpNegotiateStage.Done;
        }
        else
        {
            state.Reset();
        }
    }

    /// <summary>Decides whether an <c>Authorization</c> value is a Negotiate token.</summary>
    private static bool CarriesNegotiateToken(string? authorization) =>
        authorization is not null && authorization.StartsWith(NegotiateScheme + " ", StringComparison.Ordinal);

    /// <summary>
    /// Reads a response header into the connection's Negotiate state when the request went with
    /// Negotiate picked, as curl 8.23.0's <c>lib/http.c</c> does: <c>Persistent-Auth</c> is read
    /// (<see cref="ReadPersistentAuth" />), and a 401's Negotiate challenge
    /// (<see cref="ReadNegotiateChallenge" />).
    /// </summary>
    private static void ReadNegotiateHeader(HttpRequestPlan plan, HttpNegotiateConnectionState? state, HttpStatusLine statusLine, HttpResponseHeader header)
    {
        if (state is null || !PicksNegotiate(plan))
        {
            return;
        }

        if (string.Equals(header.Name, "Persistent-Auth", StringComparison.OrdinalIgnoreCase))
        {
            ReadPersistentAuth(plan.Context.Events, state, header.Value);
        }
        else if (HttpNegotiateInfoLines.IsNegotiateChallenge(plan.AuthRequest, statusLine, header))
        {
            ReadNegotiateChallenge(plan.Context.Events, state, HttpNegotiateConnectionState.NegotiateTokenIn(header.Value)!);
        }
    }

    /// <summary>
    /// Reads a <c>Persistent-Auth</c> value: the authentication does not persist when it starts with
    /// <c>false</c> in any case, and curl's <c>Negotiate: noauthpersist -&gt; N, header part: ...</c>
    /// line goes before the header, as curl 8.23.0's <c>lib/http.c</c> writes it.
    /// </summary>
    private static void ReadPersistentAuth(ITransferEvents events, HttpNegotiateConnectionState state, string value)
    {
        state.NoAuthPersist = value.StartsWith("false", StringComparison.OrdinalIgnoreCase);
        state.HasPersistentAuthHeader = true;
        events.ReportInfo($"Negotiate: noauthpersist -> {(state.NoAuthPersist ? 1 : 0)}, header part: {value}");
    }
    /// <summary>
    /// Reads a 401's Negotiate challenge as curl 8.23.0's <c>Curl_input_negotiate</c> does: a bare
    /// <c>Negotiate</c> after a success restarts the exchange (<see cref="NegotiateAuthRestartedLine" />),
    /// and one after a token was sent refuses it, which fails the exchange and closes the connection as
    /// curl 8.24.0's <c>http_auth_nego_fail</c> does (<see cref="HttpNegotiateConnectionState.FailAfterTokenSent" />); otherwise the
    /// challenge is <see cref="HttpNegotiateStage.Received" />, noting whether it carried a token.
    /// </summary>
    private static void ReadNegotiateChallenge(ITransferEvents events, HttpNegotiateConnectionState state, string token)
    {
        bool carriesToken = token.Length > 0;
        if (!carriesToken && state.Stage == HttpNegotiateStage.Succeeded)
        {
            events.ReportInfo(NegotiateAuthRestartedLine);
            state.Reset();
        }
        else if (!carriesToken && state.Stage != HttpNegotiateStage.None)
        {
            state.FailAfterTokenSent(events);
            return;
        }

        state.HasNegotiateData = carriesToken;
        state.Stage = HttpNegotiateStage.Received;
    }

    /// <summary>
    /// Notes the final head of an exchange: a response other than 401 to a request that carried a
    /// token makes the connection's Negotiate exchange <see cref="HttpNegotiateStage.Succeeded" />,
    /// as curl 8.23.0's <c>http_check_auth_closure</c> does.
    /// </summary>
    private static void NoteNegotiateResponse(HttpNegotiateConnectionState? state, HttpResponseHead head)
    {
        if (state is { Stage: HttpNegotiateStage.Done } && head.StatusLine.StatusCode != 401)
        {
            state.Stage = HttpNegotiateStage.Succeeded;
        }
    }
}
