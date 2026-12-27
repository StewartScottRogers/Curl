using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// Binds as each reference build of curl binds, and fails as it fails (ADR-0166, measured
/// by BL-586 against curl 8.21.0 with WinLDAP and curl 8.18.0 with OpenLDAP 2.6.10).
/// </summary>
internal static class LdapBind
{
    /// <summary>The protocol version both builds bind with first.</summary>
    internal const int LdapVersion3 = 3;

    /// <summary>The protocol version WinLDAP retries a failed bind with, and OpenLDAP's build after <c>protocolError</c>.</summary>
    internal const int LdapVersion2 = 2;

    /// <summary>The LDAP result code <c>protocolError</c>.</summary>
    internal const int ProtocolError = 2;

    /// <summary>The LDAP result code <c>insufficientAccessRights</c>.</summary>
    private const int InsufficientAccessRights = 50;

    /// <summary>The LDAP result code <c>invalidCredentials</c>.</summary>
    private const int InvalidCredentials = 49;

    private const string WinLdapBindFailedPrefix = "LDAP local: bind via ldap_win_bind ";

    private const string OpenLdapLoginDenied = "Login denied";

    private const string OpenLdapCannotBind = "LDAP: cannot bind";

    private const string OpenLdapCannotContactServer = "LDAP local: connecting ldap_result Can't contact LDAP server";

    /// <summary>Binds as <paramref name="dialect" />'s build does.</summary>
    /// <param name="dialect">The build to answer as.</param>
    /// <param name="exchange">The session to bind on.</param>
    /// <param name="name">The DN to bind as; empty for the anonymous bind.</param>
    /// <param name="password">The password; empty for the anonymous bind.</param>
    /// <param name="overTls">Whether the session is <c>ldaps://</c>, where WinLDAP never retries as LDAPv2.</param>
    /// <param name="cancellationToken">Cancels the bind.</param>
    /// <param name="openLdapVersion">The version OpenLDAP's build binds with first: LDAPv2 after <c>--ssl</c>'s StartTLS met <c>protocolError</c>. WinLDAP ignores it.</param>
    /// <returns><see langword="null" /> once bound; otherwise the failed transfer's result.</returns>
    public static ValueTask<TransferResult?> BindAsync(
        LdapDialect dialect,
        LdapExchange exchange,
        string name,
        string password,
        bool overTls,
        CancellationToken cancellationToken,
        int openLdapVersion = LdapVersion3) =>
        dialect == LdapDialect.WinLdap
            ? BindAsWinLdapAsync(exchange, name, password, overTls, cancellationToken)
            : BindAsOpenLdapAsync(exchange, openLdapVersion, name, password, cancellationToken);

    /// <summary>
    /// Binds as <c>ldap_win_bind</c> does: LDAPv3, then once more as LDAPv2 when the first
    /// is answered with anything but <c>success</c>. A second failure sends an UnbindRequest
    /// and fails with exit 38 and WinLDAP's text for its result code. A server that closes
    /// over <c>ldap://</c> is bound to again on a new connection, and the transfer carries on
    /// there; a close that leaves nothing to carry on with fails with <c>Unavailable</c>, a reply
    /// that is not a BindResponse with <c>Timeout</c>, and neither sends an UnbindRequest. A bind
    /// unanswered for 30 seconds is <c>Timeout</c> after an UnbindRequest, over <c>ldap://</c>
    /// once the LDAPv2 retry has waited as long, unless it was on the new connection. Over <c>ldaps://</c> there is no
    /// LDAPv2 retry: a refused first bind sends an UnbindRequest and fails with WinLDAP's text for
    /// that first result code (STD-143, BL-5462, ADR-1305).
    /// </summary>
    /// <remarks>
    /// The reconnect and the waits are as measured (BL-7359, BL-7409). WinLDAP also waits 30
    /// seconds after a reply that is not a BindResponse; this reports <c>Timeout</c> at once.
    /// </remarks>
    private static async ValueTask<TransferResult?> BindAsWinLdapAsync(
        LdapExchange exchange,
        string name,
        string password,
        bool overTls,
        CancellationToken cancellationToken)
    {
        LdapBindReply first = await exchange.BindWithinWinLdapWaitAsync(LdapVersion3, name, password, cancellationToken).ConfigureAwait(false);
        bool continued = first.Status == LdapBindReplyStatus.Closed
            && await exchange.TryContinueOnNewConnectionAsync(cancellationToken).ConfigureAwait(false);
        if (continued)
        {
            first = await exchange.BindWithinWinLdapWaitAsync(LdapVersion3, name, password, cancellationToken).ConfigureAwait(false);
        }

        return first.IsSuccess
            ? null
            : await FailOrRetryAsync(exchange, first, overTls || (continued && first.Status == LdapBindReplyStatus.TimedOut), name, password, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// What WinLDAP does with a first bind that did not succeed: an answer or a silence sends an UnbindRequest and fails when
    /// <paramref name="isLastAttempt" />, else binds again as LDAPv2; a close or a reply that is not a BindResponse fails at once.
    /// </summary>
    private static async ValueTask<TransferResult?> FailOrRetryAsync(
        LdapExchange exchange,
        LdapBindReply first,
        bool isLastAttempt,
        string name,
        string password,
        CancellationToken cancellationToken)
    {
        if (first.Status is LdapBindReplyStatus.Closed or LdapBindReplyStatus.Malformed)
        {
            return WinLdapBindFailed(first.Status == LdapBindReplyStatus.Closed ? WinLdapResultText.Unavailable : WinLdapResultText.Timeout);
        }

        return isLastAttempt
            ? await UnbindAndFailWinLdapBindAsync(exchange, first, cancellationToken).ConfigureAwait(false)
            : await RetryAsLdapV2Async(exchange, name, password, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// <c>ldap_win_bind</c>'s LDAPv2 retry over plain <c>ldap://</c>: a refusal sends an
    /// UnbindRequest and fails with WinLDAP's text for its result code, a server that closes
    /// fails with <c>Unavailable</c>, a reply that is not a BindResponse with <c>Timeout</c>, and
    /// 30 seconds of silence with <c>Timeout</c> after an UnbindRequest.
    /// </summary>
    private static async ValueTask<TransferResult?> RetryAsLdapV2Async(
        LdapExchange exchange,
        string name,
        string password,
        CancellationToken cancellationToken)
    {
        LdapBindReply retry = await exchange.BindWithinWinLdapWaitAsync(LdapVersion2, name, password, cancellationToken).ConfigureAwait(false);
        return retry.Status switch
        {
            LdapBindReplyStatus.Answered when retry.IsSuccess => null,
            LdapBindReplyStatus.Answered or LdapBindReplyStatus.TimedOut => await UnbindAndFailWinLdapBindAsync(exchange, retry, cancellationToken).ConfigureAwait(false),
            LdapBindReplyStatus.Closed => WinLdapBindFailed(WinLdapResultText.Unavailable),
            _ => WinLdapBindFailed(WinLdapResultText.Timeout),
        };
    }

    /// <summary>Sends an UnbindRequest and fails with <c>Timeout</c> for a bind that was not answered, else with the answer's result code.</summary>
    private static ValueTask<TransferResult?> UnbindAndFailWinLdapBindAsync(LdapExchange exchange, LdapBindReply reply, CancellationToken cancellationToken) =>
        UnbindAndFailAsync(exchange, WinLdapBindFailed(reply.Status == LdapBindReplyStatus.TimedOut ? WinLdapResultText.Timeout : reply.ResultCode), cancellationToken);

    /// <summary>
    /// Binds as curl's <c>openldap.c</c> does: with <paramref name="version" />, and once more as
    /// LDAPv2 when an LDAPv3 bind is answered <c>protocolError</c> (BL-5908, ADR-1366). Any other
    /// answer but <c>success</c>, a reply that is not a BindResponse included, sends an
    /// UnbindRequest and fails with <see cref="OpenLdapMappedFailure" />'s result, else exit 38. A
    /// server that closes first fails with exit 7, as <c>libldap</c>'s
    /// <c>Can't contact LDAP server</c> maps.
    /// </summary>
    private static async ValueTask<TransferResult?> BindAsOpenLdapAsync(
        LdapExchange exchange,
        int version,
        string name,
        string password,
        CancellationToken cancellationToken)
    {
        LdapBindReply reply = await exchange.BindAsync(version, name, password, cancellationToken).ConfigureAwait(false);
        if (RefusesLdapV3(version, reply))
        {
            reply = await exchange.BindAsync(LdapVersion2, name, password, cancellationToken).ConfigureAwait(false);
        }

        return reply.IsSuccess ? null : await OpenLdapBindFailedAsync(exchange, reply, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Whether an LDAPv3 bind was answered <c>protocolError</c>, a server that does not speak version 3.</summary>
    private static bool RefusesLdapV3(int version, LdapBindReply reply) =>
        version == LdapVersion3 && reply.Status == LdapBindReplyStatus.Answered && reply.ResultCode == ProtocolError;

    /// <summary>
    /// The failure <c>openldap.c</c>'s <c>oldap_map_error</c> gives a result code of its own:
    /// exit 1 for <c>protocolError</c>, 67 for <c>invalidCredentials</c> and 9 for
    /// <c>insufficientAccessRights</c>; <see langword="null" /> for every other code.
    /// </summary>
    /// <param name="resultCode">The LDAP result code.</param>
    /// <returns>The failed transfer's result, or <see langword="null" />.</returns>
    internal static TransferResult? OpenLdapMappedFailure(int resultCode) =>
        resultCode switch
        {
            ProtocolError => WithResponseCode(TransferResult.Failure(CurlExitCode.UnsupportedProtocol, "Unsupported protocol"), resultCode),
            InvalidCredentials => WithResponseCode(TransferResult.Failure(CurlExitCode.LoginDenied, OpenLdapLoginDenied), resultCode),
            InsufficientAccessRights => WithResponseCode(TransferResult.Failure(CurlExitCode.RemoteAccessDenied, "Access denied to remote resource"), resultCode),
            _ => null,
        };

    /// <summary>
    /// <paramref name="result" /> carrying <paramref name="resultCode" /> as its response code, as <c>openldap.c</c> stores every
    /// parsed LDAP result code in <c>data->info.httpcode</c> for <c>%{response_code}</c> (curl 8.23.0); a code of 0 (success, or a
    /// reply that carries none) leaves <paramref name="result" /> as it is. Only the OpenLDAP build does so: <c>ldap.c</c> never sets it.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <param name="resultCode">The LDAP result code the server answered with.</param>
    /// <returns>The result with its response code.</returns>
    internal static TransferResult WithResponseCode(TransferResult result, int resultCode) =>
        resultCode == 0 ? result : result with { Report = new TransferReport { ResponseCode = resultCode } };

    /// <summary>The OpenLDAP build's exit 7 for a server that closed instead of answering.</summary>
    /// <returns>The failed transfer's result.</returns>
    internal static TransferResult OpenLdapCannotContact() =>
        TransferResult.Failure(CurlExitCode.CouldntConnect, OpenLdapCannotContactServer);

    /// <summary>
    /// The OpenLDAP build's failure for a bind <paramref name="reply" /> that is not a success: exit 7 for a
    /// server that closed; otherwise, after an UnbindRequest, <see cref="OpenLdapMappedFailure" />'s result
    /// for an answered code it maps and exit 38 for anything else.
    /// </summary>
    internal static async ValueTask<TransferResult?> OpenLdapBindFailedAsync(LdapExchange exchange, LdapBindReply reply, CancellationToken cancellationToken) =>
        reply.Status == LdapBindReplyStatus.Closed
            ? OpenLdapCannotContact()
            : await UnbindAndFailAsync(exchange, OpenLdapAnsweredFailure(reply), cancellationToken).ConfigureAwait(false);

    /// <summary>The failure for a reply the server sent: its result code's mapping, else exit 38; a reply that is not a BindResponse carries code 0, which maps to nothing.</summary>
    private static TransferResult OpenLdapAnsweredFailure(LdapBindReply reply) =>
        OpenLdapMappedFailure(reply.ResultCode) ?? WithResponseCode(TransferResult.Failure(CurlExitCode.LdapCannotBind, OpenLdapCannotBind), reply.ResultCode);

    /// <summary>The OpenLDAP build's exit 67 <c>Login denied</c> for a server that offers no SASL mechanism the auth mask allows, after an UnbindRequest.</summary>
    internal static ValueTask<TransferResult?> OpenLdapLoginDeniedAsync(LdapExchange exchange, CancellationToken cancellationToken) =>
        UnbindAndFailAsync(exchange, TransferResult.Failure(CurlExitCode.LoginDenied, OpenLdapLoginDenied), cancellationToken);

    /// <summary>The failure <c>ldap_win_bind</c> reports for <paramref name="resultCode" />: exit 38 and WinLDAP's text for it.</summary>
    /// <param name="resultCode">The LDAP or WinLDAP result code.</param>
    /// <returns>The failed transfer's result.</returns>
    internal static TransferResult WinLdapBindFailed(int resultCode) =>
        TransferResult.Failure(CurlExitCode.LdapCannotBind, WinLdapBindFailedPrefix + WinLdapResultText.Of(resultCode));

    /// <summary>Sends an UnbindRequest, then returns <paramref name="failure" />.</summary>
    /// <param name="exchange">The session to leave.</param>
    /// <param name="failure">The failed transfer's result.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns><paramref name="failure" />.</returns>
    internal static async ValueTask<TransferResult?> UnbindAndFailAsync(
        LdapExchange exchange,
        TransferResult failure,
        CancellationToken cancellationToken)
    {
        await exchange.UnbindAsync(cancellationToken).ConfigureAwait(false);
        return failure;
    }
}
