using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap;

/// <summary>
/// One LDAP session on a connection: numbers each request from messageID 1 on, as both
/// builds do, sends it, and reads the replies a bind and a search wait for; after WinLDAP's
/// logon bind, through the SASL security layer (<see cref="StartSecurityLayer" />).
/// </summary>
/// <param name="connection">The connection to the LDAP server, which the session does not dispose.</param>
/// <param name="writer">Writes the requests with the dialect's length form.</param>
/// <param name="log">Receives each message sent and each search reply received (<see cref="LdapTransferLog" />).</param>
internal sealed class LdapExchange(IConnection connection, LdapBerWriter writer, LdapTransferLog log) : IAsyncDisposable
{
    private IConnection connection = connection;

    private LdapMessageReader reader = new(connection);

    private LdapSaslSecurityLayer? securityLayer;

    private IConnection? securedConnection;

    private IConnection? replacementConnection;

    /// <summary>How long the WinLDAP build waits for a BindResponse (measured, BL-7409).</summary>
    private static readonly TimeSpan WinLdapBindWait = TimeSpan.FromSeconds(30);

    private int nextMessageId = 1;

    private int? searchMessageId;

    /// <summary>
    /// Gets WinLDAP's result code for a search whose reply cannot be read (closed, or not
    /// unsealed): <c>Server Down</c> unless <see cref="StartSecurityLayer" /> said otherwise.
    /// </summary>
    public int WinLdapLostResultCode { get; private set; } = WinLdapResultText.ServerDown;

    /// <summary>
    /// Gets the TLS library's text once a read has found that the server ended the TLS connection without
    /// <c>close_notify</c>; otherwise <see langword="null" />.
    /// </summary>
    public string? MissingCloseNotifyText => reader.MissingCloseNotifyText;

    /// <summary>Whether a send failed with an I/O error, after which every read finds the server closed.</summary>
    private bool sendFailed;

    /// <summary>Gets whether a read has found that the server closed the connection.</summary>
    public bool ServerClosed { get; private set; }

    /// <summary>
    /// Gets what opens another connection to the server when it closes the session's before the bind is done, or gives
    /// <see langword="null" /> when none opens; <see langword="null" /> for a build and scheme that does not reconnect.
    /// </summary>
    public Func<CancellationToken, ValueTask<IConnection?>>? ConnectAgain { get; init; }

    /// <summary>Gets the clock a bind's wait is timed with.</summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>Gets whether the session has moved to a connection <see cref="ConnectAgain" /> opened.</summary>
    public bool ContinuedOnNewConnection => replacementConnection is not null;


    /// <summary>Gets or sets the certificates of the handshake StartTLS made, or refused once made, for <c>%{certs}</c>.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> PeerCertificates { get; set; } = [];

    /// <summary>
    /// Sends and reads every later message through the SASL security layer, sealed with the
    /// keys of <paramref name="authentication" />, which the session now owns.
    /// </summary>
    /// <param name="authentication">The logon bind's complete authentication.</param>
    /// <param name="winLdapLostResultCode">
    /// WinLDAP's result code for a search whose reply then cannot be read: <c>Server Down</c> after
    /// the current-user bind, <c>Unavailable</c> after the explicit-credential one, as measured (ADR-1267).
    /// </param>
    public void StartSecurityLayer(ILdapLogonAuthentication authentication, int winLdapLostResultCode = WinLdapResultText.ServerDown)
    {
        WinLdapLostResultCode = winLdapLostResultCode;
        securityLayer = new LdapSaslSecurityLayer(connection, authentication);
        connection = securityLayer;
        reader = new LdapMessageReader(securityLayer);
    }

    /// <summary>
    /// Sends and reads every later message on <paramref name="secured" />, the TLS connection
    /// StartTLS moved the session onto, which the session now owns.
    /// </summary>
    /// <param name="secured">The connection the TLS handshake returned.</param>
    public void UseSecuredConnection(IConnection secured)
    {
        securedConnection = secured;
        connection = secured;
        reader = new LdapMessageReader(secured);
    }

    /// <summary>
    /// Moves the session, once, onto a connection <see cref="ConnectAgain" /> opens, which the session then owns; messageIDs
    /// carry on. <see langword="false" /> when it does not reconnect, has done so already, or no connection opens.
    /// </summary>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>Whether the session is now on a new connection.</returns>
    public async ValueTask<bool> TryContinueOnNewConnectionAsync(CancellationToken cancellationToken)
    {
        if (ConnectAgain is null || ContinuedOnNewConnection || await ConnectAgain(cancellationToken).ConfigureAwait(false) is not { } replacement)
        {
            return false;
        }

        replacementConnection = replacement;
        connection = replacement;
        reader = new LdapMessageReader(replacement);
        ServerClosed = false;
        sendFailed = false;
        return true;
    }

    /// <summary>
    /// Sends the StartTLS ExtendedRequest and reads the server's answer; the result code is
    /// that of its ExtendedResponse.
    /// </summary>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public ValueTask<LdapBindReply> StartTlsAsync(CancellationToken cancellationToken) =>
        ExchangeAsync("StartTLS ExtendedRequest", messageId => LdapRequests.StartTls(writer, messageId), LdapExtendedResponse.Decode, cancellationToken);

    /// <summary>
    /// Disposes the security layer's keys, the TLS connection StartTLS moved the session onto and the
    /// connection the session reconnected on, if it has them; the connection it was given stays open.
    /// </summary>
    /// <returns>A task that completes when they have been disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (securityLayer is not null)
        {
            await securityLayer.DisposeAsync().ConfigureAwait(false);
        }

        if (securedConnection is not null)
        {
            await securedConnection.DisposeAsync().ConfigureAwait(false);
        }

        if (replacementConnection is not null)
        {
            await replacementConnection.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Sends a simple BindRequest and reads the server's answer.</summary>
    /// <param name="version">The protocol version, 3, or 2 for WinLDAP's retry.</param>
    /// <param name="name">The DN to bind as; empty for the anonymous bind.</param>
    /// <param name="password">The password; empty for the anonymous bind.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public ValueTask<LdapBindReply> BindAsync(int version, string name, string password, CancellationToken cancellationToken) =>
        BindWithAsync("BindRequest", messageId => LdapRequests.Bind(writer, messageId, version, name, password), cancellationToken);

    /// <summary>
    /// <see cref="BindAsync" />, waiting for the answer as long as the WinLDAP build does;
    /// <see cref="LdapBindReplyStatus.TimedOut" /> when none has come by then.
    /// </summary>
    /// <param name="version">The protocol version, 3, or 2 for WinLDAP's retry.</param>
    /// <param name="name">The DN to bind as; empty for the anonymous bind.</param>
    /// <param name="password">The password; empty for the anonymous bind.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public async ValueTask<LdapBindReply> BindWithinWinLdapWaitAsync(int version, string name, string password, CancellationToken cancellationToken)
    {
        using var wait = new CancellationTokenSource(WinLdapBindWait, TimeProvider);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, wait.Token);
        try
        {
            return await BindAsync(version, name, password, either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new LdapBindReply(LdapBindReplyStatus.TimedOut, 0);
        }
    }

    /// <summary>Sends a BindRequest with SASL authentication and reads the server's answer.</summary>
    /// <param name="mechanism">The SASL mechanism's name.</param>
    /// <param name="credentials">The mechanism's token.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public ValueTask<LdapBindReply> SaslBindAsync(string mechanism, byte[] credentials, CancellationToken cancellationToken) =>
        BindWithAsync("SASL BindRequest", messageId => LdapRequests.SaslBind(writer, messageId, mechanism, credentials), cancellationToken);

    /// <summary>Sends the BindRequest <paramref name="encode" /> writes for the next messageID and reads the server's answer.</summary>
    /// <param name="encode">Writes the whole LDAPMessage for a messageID.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public ValueTask<LdapBindReply> BindWithRequestAsync(Func<int, byte[]> encode, CancellationToken cancellationToken) =>
        BindWithAsync("SASL BindRequest", encode, cancellationToken);
    /// <summary>Sends a BindRequest with a Sicily authentication choice and reads the server's answer.</summary>
    /// <param name="name">The BindRequest's name.</param>
    /// <param name="choice">The authentication choice's tag number, 10 or 11.</param>
    /// <param name="token">The NTLM message.</param>
    /// <param name="cancellationToken">Cancels the exchange.</param>
    /// <returns>The server's answer.</returns>
    public ValueTask<LdapBindReply> SicilyBindAsync(string name, int choice, byte[] token, CancellationToken cancellationToken) =>
        BindWithAsync("Sicily BindRequest", messageId => LdapRequests.SicilyBind(writer, messageId, name, choice, token), cancellationToken);

    /// <summary>Sends the BindRequest <paramref name="encode" /> writes for the next messageID and reads the server's answer.</summary>
    private ValueTask<LdapBindReply> BindWithAsync(string operation, Func<int, byte[]> encode, CancellationToken cancellationToken) =>
        ExchangeAsync(operation, encode, LdapBindResponse.Decode, cancellationToken);

    /// <summary>Sends the request <paramref name="encode" /> writes for the next messageID and decodes the server's answer with <paramref name="decode" />.</summary>
    private async ValueTask<LdapBindReply> ExchangeAsync(string operation, Func<int, byte[]> encode, Func<ReadOnlyMemory<byte>, int, LdapBindReply> decode, CancellationToken cancellationToken)
    {
        int messageId = nextMessageId++;
        await SendAsync(encode(messageId), cancellationToken).ConfigureAwait(false);
        log.Sent(operation, messageId);
        (LdapReadStatus status, byte[] message) = await ReadMessageAsync(cancellationToken).ConfigureAwait(false);
        return status switch
        {
            LdapReadStatus.Message => decode(message, messageId),
            LdapReadStatus.Closed => new LdapBindReply(LdapBindReplyStatus.Closed, 0),
            _ => new LdapBindReply(LdapBindReplyStatus.Malformed, 0),
        };
    }

    /// <summary>Gets the writer the requests are written with, in the dialect's length form.</summary>
    public LdapBerWriter Writer => writer;

    /// <summary>Gets where the session's steps are written to the diagnostic log.</summary>
    public LdapTransferLog Log => log;

    /// <summary>
    /// Takes the next messageID. A search takes one before its filter is known to be good, so
    /// a filter the build refuses still uses it up, as both builds do.
    /// </summary>
    /// <returns>The messageID.</returns>
    public int TakeMessageId() => nextMessageId++;

    /// <summary>
    /// Takes the search's messageID: the next one, or, after <see cref="CarryOnMessageIdsOf" />, the one the lost
    /// session's search had.
    /// </summary>
    /// <returns>The messageID.</returns>
    public int TakeSearchMessageId() => searchMessageId ??= nextMessageId++;

    /// <summary>
    /// Numbers this session's requests after <paramref name="lost" />'s, as WinLDAP does when it binds and searches again
    /// on a new connection: the BindRequest takes the next messageID and the SearchRequest keeps the one it had
    /// (curl 8.24.0 sends bind 1, search 2, bind 3, search 2, unbind 4; measured, BL-7423).
    /// </summary>
    /// <param name="lost">The session whose connection was lost under its search.</param>
    public void CarryOnMessageIdsOf(LdapExchange lost)
    {
        nextMessageId = lost.nextMessageId;
        searchMessageId = lost.searchMessageId;
    }

    /// <summary>Reads the next reply to the search with <paramref name="messageId" />.</summary>
    /// <param name="messageId">The SearchRequest's messageID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>What arrived; <see cref="LdapSearchReplyKind.Lost" /> when the server closed or sent bytes that cannot start an LDAPMessage.</returns>
    public async ValueTask<LdapSearchReply> ReadSearchReplyAsync(int messageId, CancellationToken cancellationToken)
    {
        (LdapReadStatus status, byte[] message) = await ReadMessageAsync(cancellationToken).ConfigureAwait(false);
        LdapSearchReply reply = status == LdapReadStatus.Message
            ? LdapSearchResponse.Decode(message, messageId)
            : LdapSearchReply.Of(LdapSearchReplyKind.Lost);
        log.SearchReplyReceived(reply, messageId);
        return reply;
    }

    /// <summary>Sends an AbandonRequest for the request with <paramref name="abandoned" />, which the server does not answer.</summary>
    /// <param name="abandoned">The messageID of the request to abandon.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes when the request has been flushed.</returns>
    public ValueTask AbandonAsync(int abandoned, CancellationToken cancellationToken) =>
        SendLoggedAsync("AbandonRequest", messageId => LdapRequests.Abandon(writer, messageId, abandoned), cancellationToken);

    /// <summary>Sends an UnbindRequest, which the server does not answer.</summary>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes when the request has been flushed.</returns>
    public ValueTask UnbindAsync(CancellationToken cancellationToken) =>
        SendLoggedAsync("UnbindRequest", messageId => LdapRequests.Unbind(writer, messageId), cancellationToken);

    /// <summary>Sends the request <paramref name="encode" /> writes for the next messageID and logs it as <paramref name="operation" />.</summary>
    private async ValueTask SendLoggedAsync(string operation, Func<int, byte[]> encode, CancellationToken cancellationToken)
    {
        int messageId = nextMessageId++;
        await SendAsync(encode(messageId), cancellationToken).ConfigureAwait(false);
        log.Sent(operation, messageId);
    }

    /// <summary>Sends <paramref name="message" /> and flushes it.</summary>
    /// <param name="message">One whole LDAPMessage.</param>
    /// <param name="cancellationToken">Cancels the send.</param>
    /// <returns>A task that completes when the message has been flushed.</returns>
    /// <remarks>
    /// A send that fails with an I/O error, such as a reset, is the server closing, as both
    /// builds treat it (measured by BL-845): it is not reported, and every later read finds the
    /// server closed.
    /// </remarks>
    public async ValueTask SendAsync(byte[] message, CancellationToken cancellationToken)
    {
        try
        {
            await connection.WriteAsync(message, cancellationToken).ConfigureAwait(false);
            await connection.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            sendFailed = true;
        }
    }

    /// <summary>Reads the next whole LDAPMessage; <see cref="LdapReadStatus.Closed" /> once a send has failed.</summary>
    private async ValueTask<(LdapReadStatus Status, byte[] Message)> ReadMessageAsync(CancellationToken cancellationToken)
    {
        (LdapReadStatus status, byte[] message) = sendFailed
            ? (LdapReadStatus.Closed, Array.Empty<byte>())
            : await reader.ReadMessageAsync(cancellationToken).ConfigureAwait(false);
        ServerClosed |= status == LdapReadStatus.Closed;

        return (status, message);
    }
}
