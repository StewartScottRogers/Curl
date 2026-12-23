using System.Collections.Concurrent;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Authentication;

/// <summary>
/// Answers with <c>Authorization: Negotiate &lt;base64&gt;</c> as curl 8.21.0 does
/// (RFC 4559, ADR-0142, ADR-0176, ADR-0227): the first token of a Negotiate context for the
/// service <c>HTTP</c> on the URL's host, or the <c>--service-name</c> (for a proxy
/// <c>--proxy-service-name</c>) service when given, with the <c>--delegation</c> level
/// (ADR-0188), from <paramref name="securityContexts" />; and, when a 401 carries the
/// acceptor's token back, the same context's next token. When no token can be made - no
/// ticket, no logged-on user's credential, no mechanism - it answers nothing, and the
/// transfer ends on the 401 with exit 0, as both platform curls do, and the context's failure
/// is reported to <see cref="HttpAuthRequest.Events" /> in the platform curl's words
/// (ADR-0231).
/// </summary>
/// <param name="securityContexts">Makes the Negotiate context; ADR-0142's router in production.</param>
/// <param name="options">The service names and delegation level; <see cref="NegotiateOptions.Default" /> when <see langword="null" />.</param>
/// <param name="wordsFailuresAsSspi">
/// <see langword="true" /> to word a context's failure as curl's SSPI build does,
/// <see langword="false" /> as its GSS-API build does; <see langword="null" /> for this
/// platform's curl: SSPI on Windows, GSS-API elsewhere.
/// </param>
/// <param name="diagnosticLog">Where each round and a failed context are logged (BL-1151); <see langword="null" /> logs nothing.</param>
/// <remarks>
/// An explicit <c>-u user:password</c> is passed on (a <c>DOMAIN\user</c> or
/// <c>DOMAIN/user</c> name split into its domain and user, as curl's SSPI build splits it),
/// where only SSPI uses it; <c>-u :</c> and no <c>-u</c> mean the default credentials. A
/// context that needs another leg is kept, keyed by the header value its token made, until
/// the request that sent it draws a continuation, because a Kerberos context cannot be made
/// again: its authenticator is fresh every time (ADR-0227).
/// </remarks>
public sealed class NegotiateHttpAuthenticator(ISecurityContextFactory securityContexts, NegotiateOptions? options = null, bool? wordsFailuresAsSspi = null, IDiagnosticLog? diagnosticLog = null)
{
    private readonly AuthDiagnosticLog log = new(diagnosticLog);

    /// <summary>The service name of an HTTP acceptor's principal, before <c>--service-name</c> changes it.</summary>
    public const string HttpServiceName = "HTTP";

    /// <summary>What every header value this authenticator makes starts with.</summary>
    public const string SchemePrefix = "Negotiate ";

    /// <summary>
    /// The info line curl 8.21.0 writes, on its SSPI and GSS-API builds alike, for a
    /// <c>Negotiate</c> challenge whose token starts with <c>=</c> (BL-1303).
    /// </summary>
    public const string EmptyChallengeMessageLine = "SPNEGO handshake failure (empty challenge message)";

    private readonly NegotiateOptions options = options ?? NegotiateOptions.Default;

    private readonly bool wordsFailuresAsSspi = wordsFailuresAsSspi ?? OperatingSystem.IsWindows();

    private readonly ConcurrentDictionary<string, ISecurityContext> contextsAwaitingALeg = new(StringComparer.Ordinal);

    /// <summary>Makes the first <c>Negotiate</c> header value for <paramref name="request" />.</summary>
    /// <param name="request">The request being authorised.</param>
    /// <param name="cancellationToken">Cancels a KDC exchange.</param>
    /// <returns>The header value, or <see langword="null" /> when no token can be made.</returns>
    public async ValueTask<string?> CreateAuthorizationAsync(HttpAuthRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ISecurityContext context = securityContexts.Create(ContextRequestFor(request));
        return await StepAsync(context, ReadOnlyMemory<byte>.Empty, request.Events, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Steps a new context for <paramref name="request" /> and disposes of it without making a
    /// header value, as curl's <c>Curl_input_negotiate</c> does for a 401 it will not answer
    /// because no <c>-u</c> was given: nothing is sent, but a failure is still reported to
    /// <see cref="HttpAuthRequest.Events" /> (measured, BL-843 Notes). A challenge whose token
    /// starts with <c>=</c> steps no context: curl reports
    /// <see cref="EmptyChallengeMessageLine" /> instead (BL-1303).
    /// </summary>
    /// <param name="request">The request being authorised.</param>
    /// <param name="challenges">The response's challenges.</param>
    /// <param name="cancellationToken">Cancels a KDC exchange.</param>
    /// <returns>A task that completes when the context has stepped.</returns>
    public async ValueTask StepWithoutAnsweringAsync(HttpAuthRequest request, IReadOnlyList<string> challenges, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(challenges);
        if (ReportsAnEmptyChallengeMessage(HttpChallengeSchemes.NegotiateTokenOf(challenges), request.Events))
        {
            return;
        }

        using ISecurityContext context = securityContexts.Create(ContextRequestFor(request));
        ReportFailure(await context.NextTokenAsync(ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false), request.Events);
    }

    /// <summary>
    /// Makes the next <c>Negotiate</c> header value from the acceptor's token in
    /// <paramref name="challenges" />, as curl's <c>Curl_input_negotiate</c> does: only for the
    /// context that made <paramref name="sentAuthorization" /> and still needs a leg, and only
    /// when the challenge carries a token that decodes; anything else ends the transfer on the
    /// 401.
    /// </summary>
    /// <param name="request">The request being authorised; a failure is reported to its <see cref="HttpAuthRequest.Events" />.</param>
    /// <param name="sentAuthorization">The header value the request that drew the challenges sent.</param>
    /// <param name="challenges">The response's challenges.</param>
    /// <param name="cancellationToken">Cancels the context's step.</param>
    /// <returns>The header value, or <see langword="null" /> to take the response as the result.</returns>
    public async ValueTask<string?> ContinueAuthorizationAsync(HttpAuthRequest request, string sentAuthorization, IReadOnlyList<string> challenges, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(sentAuthorization);
        ArgumentNullException.ThrowIfNull(challenges);
        if (!contextsAwaitingALeg.TryRemove(sentAuthorization, out ISecurityContext? context))
        {
            return null;
        }

        if (ReadAcceptorsToken(request, HttpChallengeSchemes.NegotiateTokenOf(challenges)) is not { } incomingToken)
        {
            context.Dispose();
            return null;
        }

        return await StepAsync(context, incomingToken, request.Events, cancellationToken, request.NegotiateConnection).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the acceptor's token from the challenge's <paramref name="token" /> text. A challenge with none, a bare
    /// <c>Negotiate</c> after a token was sent, gives <see langword="null" /> and is failed, and the connection closed, by
    /// the HTTP handler as it reads the header. A token that is the empty message or does not decode fails the exchange
    /// here, as curl 8.24.0's <c>Curl_input_negotiate</c> fails when decoding the challenge fails
    /// (<see cref="HttpNegotiateConnectionState.FailAfterTokenSent" />), and gives <see langword="null" />.
    /// </summary>
    private static byte[]? ReadAcceptorsToken(HttpAuthRequest request, string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        byte[]? incomingToken = ReportsAnEmptyChallengeMessage(token, request.Events) ? null : DecodeBase64(token);
        if (incomingToken is { Length: > 0 })
        {
            return incomingToken;
        }

        request.NegotiateConnection?.FailAfterTokenSent(request.Events);
        return null;
    }

    /// <summary>
    /// Disposes of the context kept for the next leg of the handshake that sent
    /// <paramref name="sentAuthorization" />, without stepping it, because the response to it
    /// was not a challenge: curl 8.21.0 reads <c>WWW-Authenticate</c> only on a 401, so the
    /// acceptor's final token in a 2xx (Kerberos mutual authentication) is never checked and
    /// the 2xx is the result whatever the token (lib/http.c, ADR-0248). Does nothing when no
    /// context is kept for the value.
    /// </summary>
    /// <param name="sentAuthorization">The header value the request sent.</param>
    public void EndAuthorization(string sentAuthorization)
    {
        ArgumentNullException.ThrowIfNull(sentAuthorization);
        if (contextsAwaitingALeg.TryRemove(sentAuthorization, out ISecurityContext? context))
        {
            context.Dispose();
        }
    }

    /// <summary>Gets the security context request <paramref name="request" /> comes to.</summary>
    /// <param name="request">The request being authorised.</param>
    /// <returns>
    /// A Negotiate request for the server's (or proxy's) service on the URL's host, with the
    /// delegation level, the connection's server certificate for channel bindings, mutual
    /// authentication asked as curl's <c>spnego_gssapi.c</c> asks it, and the explicit
    /// credential if any.
    /// </returns>
    internal SecurityContextRequest ContextRequestFor(HttpAuthRequest request)
    {
        string serviceName = (request.IsProxy ? options.ProxyServiceName : options.ServiceName) ?? HttpServiceName;
        SecurityContextRequest defaults = new(SecurityMechanism.Negotiate, serviceName, request.Url.IdnHost)
        {
            Delegation = options.Delegation,
            ServerCertificate = request.ServerCertificate,
            MutualAuthentication = true,
        };
        if (request.Credential is not { UserName.Length: > 0 } credential)
        {
            return defaults;
        }

        (string? domain, string user) = SplitDomain(credential);
        return defaults with { UserName = user, Password = credential.Password, Domain = domain };
    }

    private static (string? Domain, string User) SplitDomain(NetworkCredential credential)
    {
        string name = credential.UserName;
        int separator = name.IndexOfAny(['\\', '/']);
        return separator < 0
            ? (credential.Domain.Length == 0 ? null : credential.Domain, name)
            : (name[..separator], name[(separator + 1)..]);
    }

    /// <summary>
    /// Reports <see cref="EmptyChallengeMessageLine" /> to <paramref name="events" /> when
    /// <paramref name="token" /> starts with <c>=</c>, as curl 8.21.0's
    /// <c>Curl_auth_decode_spnego_message</c> does on both builds before any context step: such
    /// a token is never base64-decoded, so the challenge message is empty (BL-1303).
    /// </summary>
    /// <returns><see langword="true" /> when the line was reported and no context may be stepped.</returns>
    private static bool ReportsAnEmptyChallengeMessage(string? token, ITransferEvents events)
    {
        if (token is null || !token.StartsWith('='))
        {
            return false;
        }

        events.ReportInfo(EmptyChallengeMessageLine);
        return true;
    }

    private static byte[]? DecodeBase64(string text)
    {
        try
        {
            return Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>
    /// Steps <paramref name="context" /> with <paramref name="incomingToken" /> and makes the
    /// header value from its token, keeping the context for the next leg when it needs one
    /// and disposing of it otherwise; a failure is reported to <paramref name="events" />.
    /// </summary>
    private async ValueTask<string?> StepAsync(ISecurityContext context, ReadOnlyMemory<byte> incomingToken, ITransferEvents events, CancellationToken cancellationToken, HttpNegotiateConnectionState? connectionAfterToken = null)
    {
        SecurityContextStep step;
        try
        {
            step = await context.NextTokenAsync(incomingToken, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            context.Dispose();
            throw;
        }

        ReportFailure(step, events, connectionAfterToken);
        LogRound(step);
        string? header = HeaderValueOf(step);
        FailWhenNoTokenAnswers(step, events, connectionAfterToken);
        if (header is not null && step.Status == SecurityContextStatus.ContinueNeeded)
        {
            KeepForTheNextLeg(header, context);
        }
        else
        {
            context.Dispose();
        }

        return header;
    }

    /// <summary>Gets the <c>Negotiate</c> header value for the token a step made, or <see langword="null" /> when it went on or completed with none, or failed.</summary>
    private static string? HeaderValueOf(SecurityContextStep step) =>
        step.Status is SecurityContextStatus.ContinueNeeded or SecurityContextStatus.Completed && step.Token.Length != 0
            ? SchemePrefix + Convert.ToBase64String(step.Token)
            : null;

    /// <summary>
    /// Logs, at <c>verbose</c>, that a step left the context needing another round (one whose
    /// token is sent) or completed it; logs nothing for a failed step.
    /// </summary>
    private void LogRound(SecurityContextStep step)
    {
        if (step.Status == SecurityContextStatus.ContinueNeeded && step.Token.Length != 0)
        {
            log.Round("Negotiate needs another round");
        }
        else if (step.Status == SecurityContextStatus.Completed)
        {
            log.Round("Negotiate completed");
        }
    }

    /// <summary>
    /// Reports the platform curl's failure line to <paramref name="events" /> when
    /// <paramref name="step" /> failed, and then fails <paramref name="connectionAfterToken" /> when the step came after a
    /// token was sent (<see cref="HttpNegotiateConnectionState.FailAfterTokenSent" />); does nothing for a step that
    /// went on or completed.
    /// </summary>
    private void ReportFailure(SecurityContextStep step, ITransferEvents events, HttpNegotiateConnectionState? connectionAfterToken = null)
    {
        if (step.Status is SecurityContextStatus.ContinueNeeded or SecurityContextStatus.Completed)
        {
            return;
        }

        log.NegotiateContextFailed(step.Status);
        events.ReportInfo(NegotiateFailureLines.For(step.Status, wordsFailuresAsSspi, step.MechanismMessage));
        connectionAfterToken?.FailAfterTokenSent(events);
    }

    /// <summary>
    /// Fails <paramref name="connectionAfterToken" /> when a step after a token was sent went on or completed with no
    /// token, as curl 8.24.0 does on its GSS-API build (<c>lib/vauth/spnego_gssapi.c</c> returns <c>CURLE_AUTH_ERROR</c>):
    /// a 401 that carries the acceptor's final token closes the connection (BL-7076, upstream test4702). Its SSPI build,
    /// which was not measured, takes another path there; Curl closes on every platform (ADR-1757).
    /// </summary>
    private static void FailWhenNoTokenAnswers(SecurityContextStep step, ITransferEvents events, HttpNegotiateConnectionState? connectionAfterToken)
    {
        if (step.Status is SecurityContextStatus.ContinueNeeded or SecurityContextStatus.Completed && step.Token.Length == 0)
        {
            connectionAfterToken?.FailAfterTokenSent(events);
        }
    }

    private void KeepForTheNextLeg(string header, ISecurityContext context)
    {
        if (contextsAwaitingALeg.TryRemove(header, out ISecurityContext? replaced))
        {
            replaced.Dispose();
        }

        contextsAwaitingALeg[header] = context;
    }
}
