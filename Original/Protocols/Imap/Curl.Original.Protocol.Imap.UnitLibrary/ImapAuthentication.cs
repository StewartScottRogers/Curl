using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Logs an open IMAP session in with <c>AUTHENTICATE</c> through the injected
/// <see cref="ISaslAuthenticator" /> or with <c>LOGIN</c>, as curl 8.21.0 does, each rule
/// measured with <c>Record-CurlExchange.ps1 -Imap</c> (BL-554), with the framing rules ADR-0133 set for SMTP.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Nothing to authenticate with - no <c>-u</c>, no <c>--oauth2-bearer</c>, and not
/// <c>AUTH=EXTERNAL</c> with <c>EXTERNAL</c> offered: no login.</item>
/// <item>The offered mechanisms are the <c>AUTH=&lt;mech&gt;</c> words, in any case, of the
/// last <c>CAPABILITY</c>; the authenticator chooses among those
/// <see cref="ImapLoginOptions" /> allows. A choice sends <c>AUTHENTICATE &lt;mech&gt;</c>,
/// with the initial response in base64 after it (<c>=</c> when empty) when the server
/// advertised <c>SASL-IR</c> or <c>--sasl-ir</c> was given, else in answer to the first
/// <c>+</c>. Each <c>+</c> is answered in base64; the tagged <c>OK</c> once a message has been
/// sent is success. Anything else, or a challenge the exchange cannot answer and gives no
/// cancel reason for, is exit 67
/// <c>Login denied</c> with nothing more sent.</item>
/// <item>A <c>+</c> whose text is not base64 (empty text or text starting <c>=</c> is an
/// empty challenge) is handed over empty to a mechanism that ignores it. A mechanism that
/// reads it - every GSSAPI challenge, the first one a CRAM-MD5 or DIGEST-MD5 exchange
/// answers - is cancelled with <c>*</c>: the reply is read whatever it is, the mechanism is
/// dropped from the offered ones and the authenticator chooses again. None left is
/// <c>LOGIN</c> when it may be sent, and otherwise exit 67 <c>Authentication cancelled</c>
/// (BL-1220). An exchange that cannot answer a challenge and gives a
/// <see cref="ISaslExchange.CancelReason" /> is cancelled the same way, after that reason
/// is written as a <c>-v</c> info line (BL-1348).</item>
/// <item>With <c>--oauth2-bearer</c> and no <c>AUTH=</c> option only OAUTHBEARER and XOAUTH2
/// are used and <c>LOGIN</c> is never sent; any <c>AUTH=</c> option allows what it names,
/// token or not (BL-5880).</item>
/// <item>No choice: with a user, <c>LOGINDISABLED</c> not advertised and the options
/// allowing it, <c>LOGIN user password</c>, each as <see cref="ImapQuoting" /> writes it;
/// answered other than <c>OK</c> it is exit 67 <c>Access denied. </c> and the byte curl
/// prints from its response code. Otherwise exit 67 <c>Login denied</c>, nothing sent, after
/// the <c>-v</c> <c>SASL:</c> lines curl writes for it (BL-1060, BL-1219).</item>
/// </list>
/// </remarks>
internal sealed class ImapAuthentication(ImapControlChannel channel, ISaslAuthenticator? authenticator, ITransferContext context)
{
    private const string External = "EXTERNAL";

    private const string Gssapi = "GSSAPI";

    /// <summary>The <see cref="SaslRequest.RequiredMechanism" /> that allows any mechanism.</summary>
    private const string AnyMechanism = "*";

    private const string DefaultServiceName = "imap";

    private static readonly Func<string, bool> NoUntagged = static _ => false;

    private const string BearerOption = "CURLOPT_XOAUTH2_BEARER";

    /// <summary>
    /// The mechanisms curl 8.24.0's <c>Curl_sasl_is_blocked</c> explains, in the order its
    /// <c>-v</c> names them (BL-1219).
    /// </summary>
    private static readonly string[] UnchosenMechanisms =
        ["GSSAPI", "SCRAM-SHA-256", "SCRAM-SHA-1", "DIGEST-MD5", "CRAM-MD5", "OAUTHBEARER", "XOAUTH2"];

    /// <summary>
    /// The mechanisms <c>--oauth2-bearer</c> makes curl prefer when no <c>AUTH=</c> option
    /// names any (BL-1060's measured <c>no overlap</c> lines).
    /// </summary>
    private static readonly string[] BearerMechanisms = ["OAUTHBEARER", "XOAUTH2"];

    /// <summary>How many challenges the current exchange has been handed.</summary>
    private int challengesHanded;

    /// <summary>How one mechanism's exchange ended.</summary>
    private enum ExchangeOutcome
    {
        /// <summary>The server said <c>OK</c> after a message was sent.</summary>
        Accepted,

        /// <summary>The server refused, or the exchange could not answer a challenge.</summary>
        Refused,

        /// <summary>
        /// The exchange was cancelled with <c>*</c> over a challenge that was not base64, or one
        /// it could not answer with a cancel reason.
        /// </summary>
        Cancelled,
    }

    /// <summary>
    /// Logs in when the transfer has something to authenticate with.
    /// </summary>
    /// <param name="options">What the login options allow.</param>
    /// <param name="offered">The mechanisms the last <c>CAPABILITY</c> advertised.</param>
    /// <param name="capabilities">Every capability the server advertised, compared in any case.</param>
    /// <returns><see langword="null" /> to carry on, or exit 67's failure.</returns>
    /// <exception cref="ImapResponseMissingException">The server closed before a response was complete.</exception>
    public async ValueTask<TransferResult?> AuthenticateAsync(ImapLoginOptions options, IReadOnlyList<string> offered, IReadOnlySet<string> capabilities)
    {
        SaslRequest request = CreateRequest();
        if (!CanAuthenticate(request, options, offered))
        {
            return null;
        }

        List<string> remaining = MechanismsToTry(options, offered);
        bool cancelled = false;
        while (ChooseMechanism(request, options, remaining) is { } chosen)
        {
            ExchangeOutcome outcome = await ExchangeAsync(authenticator!.Begin(chosen.Mechanism, chosen.Request), capabilities.Contains("SASL-IR"))
                .ConfigureAwait(false);
            if (outcome != ExchangeOutcome.Cancelled)
            {
                return Finish(outcome, chosen.Mechanism);
            }

            ImapDiagnosticLogLines.MechanismCancelled(context.DiagnosticLog, chosen.Mechanism);
            cancelled = true;
            if (remaining.RemoveAll(offer => offer.Equals(chosen.Mechanism, StringComparison.OrdinalIgnoreCase)) == 0)
            {
                break;
            }
        }

        return await NoMechanismLeftAsync(request, options, offered, capabilities, cancelled).ConfigureAwait(false);
    }

    /// <summary>
    /// With no mechanism left to choose, sends <c>LOGIN</c> when it may be sent, as curl's
    /// <c>SASL_IDLE</c> state does; otherwise fails with exit 67, <c>Authentication cancelled</c>
    /// after a cancelled exchange and <c>Login denied</c> when none was tried (BL-1220).
    /// </summary>
    private async ValueTask<TransferResult?> NoMechanismLeftAsync(
        SaslRequest request, ImapLoginOptions options, IReadOnlyList<string> offered, IReadOnlySet<string> capabilities, bool cancelled)
    {
        if (!cancelled)
        {
            WarnOfNoUsableMechanism(offered);
        }

        if (MayLogIn(request, options, capabilities))
        {
            return await LoginAsync(request.Credential!).ConfigureAwait(false);
        }

        return cancelled
            ? TransferResult.Failure(CurlExitCode.LoginDenied, ImapSessionMessages.AuthenticationCancelled)
            : NoWayToLogIn(request, options, offered);
    }

    /// <summary>
    /// Writes the <c>-v</c> lines curl 8.21.0's <c>Curl_sasl_is_blocked</c> writes when no way
    /// of logging in is possible, and fails with exit 67 <c>Login denied</c> (BL-1060, BL-1219):
    /// <c>no auth mechanism was offered or recognized</c> when no mechanism curl knows was
    /// offered; <c>no overlap</c> when none offered is one curl prefers; otherwise that none
    /// could be selected, then why <c>EXTERNAL</c> and each other offered, preferred mechanism
    /// was not chosen.
    /// </summary>
    private TransferResult NoWayToLogIn(SaslRequest request, ImapLoginOptions options, IReadOnlyList<string> offered)
    {
        string[] known = [.. offered.Where(ImapLoginOptions.IsKnownMechanism)];
        string[] enabled = [.. known.Where(mechanism => IsPreferred(mechanism, request, options))];
        if (enabled.Length > 0)
        {
            context.Events.ReportInfo(ImapInfoLines.NoSaslMechanismSelectable);
            ReportUnchosen(request, enabled);
        }
        else
        {
            context.Events.ReportInfo(known.Length > 0 ? ImapInfoLines.NoSaslMechanismOverlap : ImapInfoLines.NoSaslMechanismOffered);
        }

        return TransferResult.Failure(CurlExitCode.LoginDenied, ImapSessionMessages.LoginDenied);
    }

    /// <summary>
    /// Whether curl prefers <paramref name="mechanism" />: as the <c>AUTH=</c> options say when
    /// given, else only the bearer mechanisms with <c>--oauth2-bearer</c>, else any but
    /// <c>EXTERNAL</c>.
    /// </summary>
    private static bool IsPreferred(string mechanism, SaslRequest request, ImapLoginOptions options) =>
        options.NamesMechanisms || request.BearerToken is null
            ? options.Prefers(mechanism)
            : BearerMechanisms.Contains(mechanism, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Writes curl's line for each enabled mechanism it did not choose, as its Schannel build
    /// writes them (<c>sasl_unchosen</c>): <c>EXTERNAL</c> with a password; SCRAM, DIGEST-MD5
    /// and CRAM-MD5 <c>not builtin</c>, its build macros reading so; GSSAPI and the bearer
    /// mechanisms what they miss.
    /// </summary>
    private void ReportUnchosen(SaslRequest request, string[] enabled)
    {
        foreach (string line in UnchosenLines(request, enabled))
        {
            context.Events.ReportInfo(line);
        }
    }

    private static IEnumerable<string> UnchosenLines(SaslRequest request, string[] enabled)
    {
        bool hasUser = request.Credential is { UserName.Length: > 0 };
        bool hasBearerToken = request.BearerToken is not null;
        IEnumerable<string> external = IsExternalRefusedForPassword(request, enabled) ? [ImapInfoLines.SaslExternalNotChosenWithPassword] : [];
        return external.Concat(UnchosenMechanisms
            .Where(mechanism => enabled.Contains(mechanism, StringComparer.OrdinalIgnoreCase))
            .SelectMany(mechanism => UnchosenLines(mechanism, hasUser, hasBearerToken)));
    }

    /// <summary>Whether <c>EXTERNAL</c> was enabled and a password given, so curl did not choose it.</summary>
    private static bool IsExternalRefusedForPassword(SaslRequest request, string[] enabled) =>
        enabled.Contains(External, StringComparer.OrdinalIgnoreCase) && request.Credential is { Password.Length: > 0 };

    private static IEnumerable<string> UnchosenLines(string mechanism, bool hasUser, bool hasBearerToken) => mechanism switch
    {
        "GSSAPI" => MissingLines(mechanism, null, hasUser),
        "OAUTHBEARER" or "XOAUTH2" => MissingLines(mechanism, hasBearerToken ? null : BearerOption, hasUser),
        _ => [ImapInfoLines.SaslMechanismNotBuiltIn(mechanism)],
    };

    private static IEnumerable<string> MissingLines(string mechanism, string? missingParameter, bool hasUser)
    {
        if (missingParameter is not null)
        {
            yield return ImapInfoLines.SaslMechanismMissing(mechanism, missingParameter);
        }

        if (!hasUser)
        {
            yield return ImapInfoLines.SaslMechanismMissing(mechanism, "username");
        }
    }

    private static bool CanAuthenticate(SaslRequest request, ImapLoginOptions options, IReadOnlyList<string> offered) =>
        request.Credential is not null
        || request.BearerToken is not null
        || (options.NamedMechanisms.Contains(External) && offered.Contains(External, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Whether <c>LOGIN</c> may be sent: there is a user, the options allow it, the server
    /// did not advertise <c>LOGINDISABLED</c> and curl does not prefer the bearer mechanisms
    /// alone.
    /// </summary>
    private bool MayLogIn(SaslRequest request, ImapLoginOptions options, IReadOnlySet<string> capabilities) =>
        request.Credential is not null && options.AllowsLogin && !capabilities.Contains("LOGINDISABLED") && !PrefersBearerAlone(request, options);

    /// <summary>
    /// Whether <c>--oauth2-bearer</c> was given, even if a redirect withheld the token, and no
    /// <c>AUTH=</c> option names a mechanism, so curl's preferred mechanisms are the bearer
    /// ones alone and it never falls back to <c>LOGIN</c> (upstream test779, BL-2090,
    /// BL-5880).
    /// </summary>
    private bool PrefersBearerAlone(SaslRequest request, ImapLoginOptions options) =>
        !options.NamesMechanisms && (request.BearerToken is not null || context.Mail is { BearerTokenWithheld: true });

    /// <summary>
    /// The offered mechanisms the authenticator may choose among: none when a redirect withheld
    /// the token and no <c>AUTH=</c> option names a mechanism, otherwise every one offered.
    /// </summary>
    private List<string> MechanismsToTry(ImapLoginOptions options, IReadOnlyList<string> offered) =>
        WithholdsEveryMechanism(options) ? [] : [.. offered];

    /// <summary>
    /// Whether a redirect withheld the <c>--oauth2-bearer</c> token and no <c>AUTH=</c> option
    /// names a mechanism: curl still prefers the bearer mechanisms alone, which it cannot use
    /// without the token, so it chooses none (measured with curl 8.22.0, BL-5961).
    /// </summary>
    private bool WithholdsEveryMechanism(ImapLoginOptions options) =>
        !options.NamesMechanisms && context.Mail is { BearerTokenWithheld: true };

    private static string Encode(byte[] message) => message.Length == 0 ? "=" : Convert.ToBase64String(message);

    // An answer to a challenge: as Encode, except that an exchange whose empty answer is curl's
    // "no message" (DIGEST-MD5's answer to rspauth) sends an empty line (upstream test823).
    private static string EncodeAnswer(ISaslExchange exchange, byte[] answer) =>
        answer.Length == 0 && exchange.SendsLastAnswerAsEmptyLine ? string.Empty : Encode(answer);

    /// <summary>
    /// Encodes an initial response sent on its own line after a <c>+</c>: empty when the
    /// response is, as curl 8.22.0 sends <c>AUTH=EXTERNAL</c>'s empty user name (upstream
    /// test838), otherwise base64. An empty answer to a challenge stays <c>=</c>.
    /// </summary>
    private static string EncodeDeferredInitialResponse(byte[] message) => message.Length == 0 ? string.Empty : Convert.ToBase64String(message);

    /// <summary>
    /// Decodes a <c>+</c> continuation's text, blanks and line end trimmed. One that is not
    /// base64 is empty when its text starts with <c>=</c> or <paramref name="mechanism" />
    /// ignores it (ADR-0133), and cancels the exchange otherwise (BL-1220).
    /// </summary>
    /// <param name="continuation">The <c>+</c> line.</param>
    /// <param name="mechanism">The exchange's mechanism.</param>
    /// <param name="index">How many challenges the exchange has been handed before this one.</param>
    /// <returns>The challenge, or <see langword="null" /> to cancel with <c>*</c>.</returns>
    private static byte[]? DecodeChallenge(string continuation, string mechanism, int index)
    {
        string text = continuation[1..].Trim(' ', '\t', '\r');
        var buffer = new byte[text.Length];
        if (Convert.TryFromBase64String(text, buffer, out int written))
        {
            return buffer[..written];
        }

        return text.StartsWith('=') || !ReadsChallenge(mechanism, index) ? [] : null;
    }

    /// <summary>
    /// Whether curl decodes challenge <paramref name="index" /> of <paramref name="mechanism" />
    /// (<c>get_server_message</c> in <c>lib/curl_sasl.c</c>): every GSSAPI challenge, and the
    /// first one a CRAM-MD5 or DIGEST-MD5 exchange answers.
    /// </summary>
    private static bool ReadsChallenge(string mechanism, int index) =>
        mechanism.ToUpperInvariant() switch
        {
            "GSSAPI" => true,
            "CRAM-MD5" or "DIGEST-MD5" => index == 0,
            _ => false,
        };

    private SaslRequest CreateRequest()
    {
        MailRequestOptions mail = context.Mail ?? new MailRequestOptions();
        return new SaslRequest(
            context.Credentials ?? (mail.BearerToken is null ? null : new System.Net.NetworkCredential()),
            mail.SaslAuthorizationIdentity,
            mail.BearerToken,
            RequiredMechanism: null,
            mail.ServiceName ?? DefaultServiceName,
            context.Url.Host,
            context.Url.Port);
    }

    /// <summary>
    /// Asks the authenticator for a mechanism among those offered that the options allow:
    /// <c>EXTERNAL</c> first when the options name it, as curl prefers it, then any other.
    /// With <c>AUTH=</c> options the request requires <c>*</c>, so a bearer token does not
    /// keep the password mechanisms from being chosen (BL-5880).
    /// When GSSAPI is the one mechanism the options prefer, the request requires <c>GSSAPI</c>, which is the only case curl
    /// 8.24.0 chooses GSSAPI for a user with a password (upstream tests 5033 to 5037).
    /// </summary>
    private (string Mechanism, SaslRequest Request)? ChooseMechanism(SaslRequest request, ImapLoginOptions options, IReadOnlyList<string> offered)
    {
        if (authenticator is null)
        {
            return null;
        }

        List<string> allowed = options.AllowedAmong(offered);
        SaslRequest external = request with { RequiredMechanism = External };
        if (options.NamedMechanisms.Contains(External) && authenticator.ChooseMechanism(external, allowed) is { } externalMechanism)
        {
            return (externalMechanism, external);
        }

        SaslRequest preferred = options.NamesMechanisms ? request with { RequiredMechanism = RequiredMechanismFor(options) } : request;
        return authenticator.ChooseMechanism(preferred, allowed) is { } mechanism ? (mechanism, preferred) : null;
    }

    private static string RequiredMechanismFor(ImapLoginOptions options) => options.PrefersGssapiAlone ? Gssapi : AnyMechanism;

    /// <summary>
    /// Sends <c>AUTHENTICATE</c> and answers each <c>+</c> until the tagged completion.
    /// </summary>
    /// <remarks>
    /// When the server advertised <c>SASL-IR</c> or <c>--sasl-ir</c> was given, the initial
    /// response is made first and goes on the <c>AUTHENTICATE</c> line, curl setting IMAP no
    /// length limit; otherwise curl makes it at the first <c>+</c>. So a mechanism that cannot
    /// make one fails before <c>AUTHENTICATE</c> only in the first case (BL-856).
    /// </remarks>
    /// <returns>Whether the server accepted or refused the exchange, or it was cancelled with <c>*</c>.</returns>
    private async ValueTask<ExchangeOutcome> ExchangeAsync(ISaslExchange exchange, bool serverTakesInitialResponse)
    {
        bool initialResponseFirst = serverTakesInitialResponse || context.Mail is { SaslInitialResponse: true };
        bool messageSent = await SendAuthenticateAsync(exchange, initialResponseFirst).ConfigureAwait(false);
        bool initialResponseDue = !initialResponseFirst;
        challengesHanded = 0;
        while (true)
        {
            ImapResponse response = await ReadExchangeResponseAsync().ConfigureAwait(false);
            if (response.Status != ImapResponseStatus.Continuation)
            {
                return response.Status == ImapResponseStatus.Ok && messageSent && HasFinished(exchange.Mechanism) ? ExchangeOutcome.Accepted : ExchangeOutcome.Refused;
            }

            if (await AnswerAsync(exchange, response, initialResponseDue).ConfigureAwait(false) is { } end)
            {
                return end;
            }

            initialResponseDue = false;
            messageSent = true;
        }
    }

    /// <summary>
    /// Tells whether a mechanism that needs the server's challenge has had it: LOGIN finishes only once its password prompt is
    /// answered, and DIGEST-MD5 once its challenge and rspauth are, so a tagged <c>OK</c>
    /// before that is a refusal (RFC 4422 section 3.6, BL-5013, BL-5398).
    /// </summary>
    private bool HasFinished(string mechanism) => challengesHanded >= (mechanism == "DIGEST-MD5" ? 2 : mechanism == "LOGIN" ? 1 : 0);

    /// <summary>Reads the next tagged response or <c>+</c> continuation, skipping untagged lines.</summary>
    /// <exception cref="ImapResponseMissingException">The server closed before a response was complete.</exception>
    private async ValueTask<ImapResponse> ReadExchangeResponseAsync() =>
        await channel.ReadResponseAsync(NoUntagged, acceptsContinuation: true).ConfigureAwait(false)
            ?? throw new ImapResponseMissingException(channel.LastReadFailure);

    /// <summary>
    /// Cancels the exchange with <c>*</c> and reads the server's reply, whatever it is, as
    /// curl's <c>SASL_CANCEL</c> state does (BL-1220).
    /// </summary>
    private async ValueTask<ExchangeOutcome> CancelAsync()
    {
        await channel.SendLineAsync("*").ConfigureAwait(false);
        await ReadExchangeResponseAsync().ConfigureAwait(false);
        return ExchangeOutcome.Cancelled;
    }

    /// <summary>
    /// Sends <c>AUTHENTICATE</c>; with <paramref name="initialResponseFirst" />, makes the initial
    /// response first and puts it on the line when the mechanism has one.
    /// </summary>
    /// <returns>Whether the initial response was sent.</returns>
    private async ValueTask<bool> SendAuthenticateAsync(ISaslExchange exchange, bool initialResponseFirst)
    {
        byte[]? initialResponse = initialResponseFirst ? await exchange.GetInitialResponseAsync(context.CancellationToken).ConfigureAwait(false) : null;
        string command = "AUTHENTICATE " + exchange.Mechanism;
        await (initialResponse is null
            ? channel.SendCommandAsync(command)
            : channel.SendCommandAsync(command + " " + Encode(initialResponse), command + " " + ImapDiagnosticLogLines.SaslResponseNotLogged))
            .ConfigureAwait(false);
        return initialResponse is not null;
    }

    /// <summary>
    /// Answers a <c>+</c> with the initial response when it is due and the mechanism has one,
    /// and otherwise with the exchange's answer to the decoded challenge, or cancels the
    /// exchange over a challenge it reads that is not base64 or that it cannot answer with a
    /// cancel reason.
    /// </summary>
    /// <returns><see langword="null" /> once the answer is sent, or how the exchange ended.</returns>
    private async ValueTask<ExchangeOutcome?> AnswerAsync(ISaslExchange exchange, ImapResponse continuation, bool initialResponseDue)
    {
        if (initialResponseDue && await exchange.GetInitialResponseAsync(context.CancellationToken).ConfigureAwait(false) is { } initialResponse)
        {
            await channel.SendLineAsync(EncodeDeferredInitialResponse(initialResponse), ImapDiagnosticLogLines.SaslResponseNotLogged).ConfigureAwait(false);
            return null;
        }

        if (DecodeChallenge(continuation.Untagged[0], exchange.Mechanism, challengesHanded++) is not { } challenge)
        {
            return await CancelAsync().ConfigureAwait(false);
        }

        byte[]? answer = await exchange.RespondAsync(challenge, context.CancellationToken).ConfigureAwait(false);
        if (answer is null)
        {
            return await RefuseOrCancelAsync(exchange).ConfigureAwait(false);
        }

        await channel.SendLineAsync(EncodeAnswer(exchange, answer), ImapDiagnosticLogLines.SaslResponseNotLogged).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Ends an exchange that could not answer: one that gives a
    /// <see cref="ISaslExchange.CancelReason" /> has it written as a <c>-v</c> info line and is
    /// cancelled with <c>*</c>, as curl 8.21.0 does for a step returning
    /// <c>CURLE_BAD_CONTENT_ENCODING</c> (<c>lib/curl_sasl.c</c> lines 789-793); any other is
    /// refused (BL-1348).
    /// </summary>
    private async ValueTask<ExchangeOutcome> RefuseOrCancelAsync(ISaslExchange exchange)
    {
        if (exchange.CancelReason is not { } reason)
        {
            return ExchangeOutcome.Refused;
        }

        if (reason.Length > 0)
        {
            context.Events.ReportInfo(reason);
        }

        return await CancelAsync().ConfigureAwait(false);
    }

    /// <summary>Logs an accepted exchange in, and fails a refused one with exit 67 <c>Login denied</c>.</summary>
    private TransferResult? Finish(ExchangeOutcome outcome, string mechanism) =>
        outcome == ExchangeOutcome.Accepted
            ? LoggedIn("SASL " + mechanism)
            : TransferResult.Failure(CurlExitCode.LoginDenied, ImapSessionMessages.LoginDenied);

    /// <summary>Sends <c>LOGIN</c>; other than <c>OK</c> is exit 67 <c>Access denied. </c>.</summary>
    private async ValueTask<TransferResult?> LoginAsync(System.Net.NetworkCredential credential)
    {
        string user = "LOGIN " + ImapQuoting.AtomOrQuoted(ImapCommandLineText.Platform.ToWire(credential.UserName)) + " ";
        await channel.SendCommandAsync(user + ImapQuoting.AtomOrQuoted(ImapCommandLineText.Platform.ToWire(credential.Password)), user + ImapDiagnosticLogLines.PasswordNotLogged)
            .ConfigureAwait(false);
        ImapResponse response = await channel.ReadResponseAsync(NoUntagged).ConfigureAwait(false)
            ?? throw new ImapResponseMissingException(channel.LastReadFailure);
        return response.Status == ImapResponseStatus.Ok
            ? LoggedIn("LOGIN")
            : TransferResult.Failure(CurlExitCode.LoginDenied, ImapSessionMessages.AccessDenied(response.Status));
    }

    /// <summary>
    /// Logs a warning when the server offered SASL mechanisms and the authenticator could use
    /// none of them.
    /// </summary>
    private void WarnOfNoUsableMechanism(IReadOnlyList<string> offered)
    {
        if (authenticator is not null && offered.Count > 0)
        {
            ImapDiagnosticLogLines.NoUsableMechanism(context.DiagnosticLog, offered);
        }
    }

    /// <summary>Logs the login that succeeded by <paramref name="method" />.</summary>
    /// <returns><see langword="null" />, to carry on.</returns>
    private TransferResult? LoggedIn(string method)
    {
        ImapDiagnosticLogLines.LoggedIn(context.DiagnosticLog, method);
        return null;
    }
}
