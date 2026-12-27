using System.Net.Security;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Binds as the Windows build binds without <c>-u</c>: curl 8.21.0's <c>ldap_win_bind</c>
/// calls WinLDAP's <c>ldap_bind_s</c> with <c>LDAP_AUTH_NEGOTIATE</c> and no credentials, so
/// WinLDAP binds as the logged-on user (ADR-0166, measured by BL-830).
/// </summary>
/// <remarks>
/// <para>
/// Each attempt reads the rootDSE's <c>supportedCapabilities</c>, then its
/// <c>supportedSASLMechanisms</c>. When a server has offered <c>GSS-SPNEGO</c> (in this
/// attempt or an earlier one) it sends SASL <c>GSS-SPNEGO</c> binds with SPNEGO tokens,
/// answering each <c>saslBindInProgress</c> challenge until the server answers otherwise.
/// Failing that, a server that offers <c>DIGEST-MD5</c> gets no bind at all, because WinLDAP has no credentials to answer
/// its challenge with: the attempt fails as <c>Invalid Credentials</c> after a second <c>supportedCapabilities</c> and
/// <c>supportedSASLMechanisms</c> read (BL-6391); a server that offers <c>GSSAPI</c> gets SASL <c>GSSAPI</c> binds,
/// beside other mechanisms or not. Otherwise it reads <c>supportedCapabilities</c> once more and sends the Sicily NTLM bind:
/// <c>sicilyNegotiate</c> named <c>NTLM</c>, whose answer carries the NTLM challenge in its
/// matchedDN, then <c>sicilyResponse</c>.
/// </para>
/// <para>
/// A failed attempt is made once more, as curl's LDAPv2 retry. When both fail, it sends an
/// UnbindRequest and fails with exit 38 and WinLDAP's text for the second attempt's result
/// code. A server that closes, or answers a bind with something that is not a BindResponse,
/// fails at once without an UnbindRequest: <c>Timeout</c>, except while the second attempt
/// reads the rootDSE, which is <c>Server Down</c>, and a close during a bind, which
/// is <c>Unavailable</c> (measured by BL-4044). Over <c>ldap</c> a close in the first attempt
/// instead makes it start that attempt again on a new connection, once (BL-7409). A package that cannot produce a token,
/// or a <c>success</c> before the authentication is complete, fails the attempt with
/// <c>Local Error</c>.
/// </para>
/// </remarks>
internal static class WinLdapLogonBind
{
    internal const string SupportedCapabilities = "supportedCapabilities";

    internal const string SupportedSaslMechanisms = "supportedSASLMechanisms";

    private const string GssSpnego = "GSS-SPNEGO";

    private const string Gssapi = "GSSAPI";

    private const string DigestMd5 = "DIGEST-MD5";

    /// <summary>What a rootDSE's <c>supportedSASLMechanisms</c> let a logon bind use.</summary>
    /// <param name="Spnego">The server offers <c>GSS-SPNEGO</c> (now or in an earlier attempt).</param>
    /// <param name="Gssapi">The server offers <c>GSSAPI</c>.</param>
    /// <param name="Digest">The server offers <c>DIGEST-MD5</c>, which WinLDAP prefers to <c>GSSAPI</c> (measured by BL-6391).</param>
    internal readonly record struct LogonOffer(bool Spnego, bool Gssapi, bool Digest);

    /// <summary>The name WinLDAP's <c>sicilyNegotiate</c> bind carries.</summary>
    private const string SicilyNegotiateName = "NTLM";

    /// <summary>The <c>sicilyNegotiate</c> authentication choice's tag number.</summary>
    private const int SicilyNegotiate = 10;

    /// <summary>The <c>sicilyResponse</c> authentication choice's tag number.</summary>
    private const int SicilyResponse = 11;

    /// <summary>How many attempts are made: the first, and curl's LDAPv2 retry.</summary>
    private const int Attempts = 2;

    private static readonly LdapBindReply LocalError = new(LdapBindReplyStatus.Answered, WinLdapResultText.LocalError);

    private static readonly LdapBindReply ProtocolError = new(LdapBindReplyStatus.Answered, WinLdapResultText.ProtocolError);

    /// <summary>Binds as the logged-on user as WinLDAP does.</summary>
    /// <param name="exchange">The session to bind on.</param>
    /// <param name="tokenSource">Starts the logged-on user's authentication.</param>
    /// <param name="host">The URL's host, for the service principal name <c>ldap/</c><paramref name="host" />.</param>
    /// <param name="overTls">Whether the session is <c>ldaps</c>: the authentication then asks for no signing or sealing and
    /// the session gets no security layer, as WinLDAP does (NTLM flags <c>07 b2 08 a2</c>, measured by BL-4044).</param>

    /// <param name="cancellationToken">Cancels the bind.</param>
    /// <returns><see langword="null" /> once bound; otherwise the failed transfer's result.</returns>
    public static async ValueTask<TransferResult?> BindAsync(
        LdapExchange exchange,
        ILdapLogonTokenSource tokenSource,
        string host,
        bool overTls,
        CancellationToken cancellationToken)
    {
        ProtectionLevel protection = overTls ? ProtectionLevel.None : ProtectionLevel.EncryptAndSign;
        bool offersSpnego = false;
        int resultCode = 0;
        for (int attempt = 1; attempt <= Attempts; attempt++)
        {
            if (await ReadOfferAsync(exchange, offersSpnego, cancellationToken).ConfigureAwait(false) is not { } offer)
            {
                if (await StartsAttemptAgainAsync(exchange, attempt, cancellationToken).ConfigureAwait(false))
                {
                    attempt--;
                    continue;
                }

                return LdapBind.WinLdapBindFailed(LostOfferResultCode(exchange, attempt, overTls));
            }

            offersSpnego = offer.Spnego;
            LdapBindReply reply = await BindOnceAsync(exchange, tokenSource, offer, "ldap/" + host, protection, cancellationToken).ConfigureAwait(false);
            if (reply.Status != LdapBindReplyStatus.Answered)
            {
                if (await StartsAttemptAgainAsync(exchange, attempt, cancellationToken).ConfigureAwait(false))
                {
                    attempt--;
                    continue;
                }

                return LdapBind.WinLdapBindFailed(LostBindResultCode(reply.Status));
            }

            if (reply.IsSuccess)
            {
                return null;
            }

            resultCode = reply.ResultCode;
        }

        return await LdapBind.UnbindAndFailAsync(exchange, LdapBind.WinLdapBindFailed(resultCode), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// WinLDAP's result code for a bind the server did not answer: <c>Unavailable</c> when the
    /// server closed, <c>Timeout</c> otherwise (measured, BL-7359).
    /// </summary>
    private static int LostBindResultCode(LdapBindReplyStatus status) =>
        status == LdapBindReplyStatus.Closed ? WinLdapResultText.Unavailable : WinLdapResultText.Timeout;

    /// <summary>Whether a lost attempt starts again: the first one, whose connection the server closed, on a new connection.</summary>
    private static async ValueTask<bool> StartsAttemptAgainAsync(LdapExchange exchange, int attempt, CancellationToken cancellationToken) =>
        attempt == 1 && exchange.ServerClosed && await exchange.TryContinueOnNewConnectionAsync(cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// WinLDAP's result code for a rootDSE read that brought no answer and is not made again (measured, BL-7359, BL-7409). It is
    /// <c>Server Down</c> in the second attempt. In the first, bytes that are not an LDAPMessage are <c>Timeout</c>, and a close is
    /// <c>Server Down</c> over <c>ldaps</c> or on the new connection, <c>Unavailable</c> when no new one opens.
    /// </summary>
    private static int LostOfferResultCode(LdapExchange exchange, int attempt, bool overTls)
    {
        if (attempt > 1)
        {
            return WinLdapResultText.ServerDown;
        }

        if (!exchange.ServerClosed)
        {
            return WinLdapResultText.Timeout;
        }

        return overTls || exchange.ContinuedOnNewConnection ? WinLdapResultText.ServerDown : WinLdapResultText.Unavailable;
    }
    /// <summary>
    /// Reads the rootDSE as one attempt does and says which SASL mechanisms the bind may use;
    /// <see langword="null" /> when the server closed or sent bytes that are not an LDAPMessage.
    /// </summary>
    internal static async ValueTask<LogonOffer?> ReadOfferAsync(LdapExchange exchange, bool offeredBefore, CancellationToken cancellationToken)
    {
        if (await ReadRootDseAsync(exchange, SupportedCapabilities, cancellationToken).ConfigureAwait(false) is null
            || await ReadRootDseAsync(exchange, SupportedSaslMechanisms, cancellationToken).ConfigureAwait(false) is not { } mechanisms)
        {
            return null;
        }

        var offer = new LogonOffer(
            offeredBefore || mechanisms.Contains(GssSpnego, StringComparer.OrdinalIgnoreCase),
            mechanisms.Contains(Gssapi, StringComparer.OrdinalIgnoreCase),
            mechanisms.Contains(DigestMd5, StringComparer.OrdinalIgnoreCase));
        return await ReadRestOfOfferAsync(exchange, offer, cancellationToken).ConfigureAwait(false) ? offer : null;
    }

    /// <summary>
    /// Makes the reads WinLDAP makes after the first <c>supportedSASLMechanisms</c>, which the mechanism it will pick decides
    /// (measured by BL-6391): none for <c>GSS-SPNEGO</c> or <c>GSSAPI</c>; for <c>DIGEST-MD5</c> another
    /// <c>supportedCapabilities</c> and <c>supportedSASLMechanisms</c>; one more <c>supportedCapabilities</c> before the Sicily bind.
    /// <see langword="false" /> when the server closed.
    /// </summary>
    private static async ValueTask<bool> ReadRestOfOfferAsync(LdapExchange exchange, LogonOffer offer, CancellationToken cancellationToken)
    {
        if (offer.Spnego || (offer.Gssapi && !offer.Digest))
        {
            return true;
        }

        return await ReadRootDseAsync(exchange, SupportedCapabilities, cancellationToken).ConfigureAwait(false) is not null
            && (!offer.Digest || await ReadRootDseAsync(exchange, SupportedSaslMechanisms, cancellationToken).ConfigureAwait(false) is not null);
    }

    /// <summary>
    /// Searches the rootDSE for <paramref name="attribute" /> and collects every value its
    /// entries carry, whatever the SearchResultDone's resultCode; replies that are neither are
    /// skipped. <see langword="null" /> when the server closed or sent bytes that are not an
    /// LDAPMessage first.
    /// </summary>
    internal static ValueTask<List<string>?> ReadRootDseAsync(LdapExchange exchange, string attribute, CancellationToken cancellationToken)
    {
        int messageId = exchange.TakeMessageId();
        return ReadRootDseAnswerAsync(exchange, messageId, attribute, LdapRequests.RootDseSearch(exchange.Writer, messageId, attribute), cancellationToken);
    }

    /// <summary>
    /// Sends <paramref name="search" />, a rootDSE search under <paramref name="messageId" />, and reads its
    /// answer as <see cref="ReadRootDseAsync" /> does.
    /// </summary>
    internal static async ValueTask<List<string>?> ReadRootDseAnswerAsync(LdapExchange exchange, int messageId, string attribute, byte[] search, CancellationToken cancellationToken)
    {
        await exchange.SendAsync(search, cancellationToken).ConfigureAwait(false);
        var values = new List<string>();
        while (true)
        {
            LdapSearchReply reply = await exchange.ReadSearchReplyAsync(messageId, cancellationToken).ConfigureAwait(false);
            if (reply.Kind == LdapSearchReplyKind.Done)
            {
                return values;
            }

            if (reply.Kind == LdapSearchReplyKind.Lost)
            {
                return null;
            }

            values.AddRange(ValuesOf(reply.Entry, attribute));
        }
    }

    /// <summary>
    /// Every value of <paramref name="name" /> (in any case) <paramref name="entry" /> carries;
    /// none for a reply that is not an entry or an entry whose attributes cannot be read.
    /// </summary>
    private static IEnumerable<string> ValuesOf(LdapSearchEntry? entry, string name) =>
        (entry?.Attributes ?? [])
            .Where(attribute => string.Equals(Encoding.UTF8.GetString(attribute.Name), name, StringComparison.OrdinalIgnoreCase))
            .SelectMany(attribute => attribute.Values)
            .Select(value => Encoding.UTF8.GetString(value));

    /// <summary>
    /// Makes one attempt's bind with a fresh authentication, SASL or Sicily. A bind that
    /// succeeds with <paramref name="protection" /> asked for starts the session's security layer
    /// with the authentication's keys; any other disposes it.
    /// </summary>
    private static async ValueTask<LdapBindReply> BindOnceAsync(
        LdapExchange exchange,
        ILdapLogonTokenSource tokenSource,
        LogonOffer offer,
        string targetName,
        ProtectionLevel protection,
        CancellationToken cancellationToken)
    {
        ILdapLogonAuthentication authentication = tokenSource.Start(offer.Spnego || offer.Gssapi ? LdapLogonPackage.Negotiate : LdapLogonPackage.Ntlm, targetName, protection);
        LdapBindReply reply = LocalError;
        try
        {
            reply = await BindWithOfferedMechanismAsync(exchange, authentication, offer, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            if (reply.IsSuccess && protection != ProtectionLevel.None)
            {
                exchange.StartSecurityLayer(authentication);
            }
            else
            {
                authentication.Dispose();
            }
        }

        return reply;
    }

    /// <summary>
    /// Binds with the mechanism WinLDAP picks: <c>GSS-SPNEGO</c> when offered; else no bind at all
    /// (<c>Invalid Credentials</c>) when <c>DIGEST-MD5</c> is offered, which needs credentials this bind lacks (BL-6391);
    /// else <c>GSSAPI</c> when offered, beside other mechanisms or not (BL-6391). It never
    /// sends the Sicily NTLM bind to a server that offers <c>GSSAPI</c>, which would hand it the user's NTLMv2 response (BL-6206).
    /// </summary>
    private static ValueTask<LdapBindReply> BindWithOfferedMechanismAsync(LdapExchange exchange, ILdapLogonAuthentication authentication, LogonOffer offer, CancellationToken cancellationToken)
    {
        if (offer.Spnego)
        {
            return SaslBindAsync(exchange, authentication, cancellationToken);
        }

        if (offer.Digest)
        {
            return ValueTask.FromResult(new LdapBindReply(LdapBindReplyStatus.Answered, WinLdapResultText.InvalidCredentials));
        }

        return offer.Gssapi
            ? SaslBindAsync(exchange, authentication, cancellationToken, Gssapi)
            : SicilyBindAsync(exchange, authentication, cancellationToken);
    }

    /// <summary>Sends <paramref name="mechanism" /> binds, one for each token, until the server answers anything but <c>saslBindInProgress</c>.</summary>
    internal static async ValueTask<LdapBindReply> SaslBindAsync(LdapExchange exchange, ILdapLogonAuthentication authentication, CancellationToken cancellationToken, string mechanism = GssSpnego)
    {
        byte[]? token = authentication.NextToken([]);
        while (token is not null)
        {
            LdapBindReply reply = await exchange.SaslBindAsync(mechanism, token, cancellationToken).ConfigureAwait(false);
            if (reply.Status != LdapBindReplyStatus.Answered || reply.ResultCode != LdapBindReply.SaslBindInProgress)
            {
                return reply.IsSuccess && !Completes(authentication, reply.ServerSaslCredentials) ? LocalError : reply;
            }

            token = authentication.NextToken(reply.ServerSaslCredentials);
        }

        return LocalError;
    }

    /// <summary>
    /// Says whether <paramref name="authentication" /> is complete once it has taken the
    /// server's last token, which a <c>success</c> may carry (a Kerberos AP-REP, SPNEGO's
    /// accept-completed); a package with nothing more to send is not asked for anything.
    /// </summary>
    private static bool Completes(ILdapLogonAuthentication authentication, byte[] lastToken)
    {
        if (!authentication.IsAuthenticated && lastToken.Length > 0)
        {
            authentication.NextToken(lastToken);
        }

        return authentication.IsAuthenticated;
    }

    /// <summary>Sends <c>sicilyNegotiate</c>, then <c>sicilyResponse</c> answering the challenge the first's answer carries.</summary>
    private static async ValueTask<LdapBindReply> SicilyBindAsync(LdapExchange exchange, ILdapLogonAuthentication authentication, CancellationToken cancellationToken)
    {
        if (authentication.NextToken([]) is not { } negotiate)
        {
            return LocalError;
        }

        LdapBindReply reply = await exchange.SicilyBindAsync(SicilyNegotiateName, SicilyNegotiate, negotiate, cancellationToken).ConfigureAwait(false);
        if (!reply.IsSuccess)
        {
            return reply;
        }

        if (reply.MatchedDn.Length == 0)
        {
            return ProtocolError;
        }

        return authentication.NextToken(reply.MatchedDn) is { } response
            ? await exchange.SicilyBindAsync(string.Empty, SicilyResponse, response, cancellationToken).ConfigureAwait(false)
            : LocalError;
    }
}
