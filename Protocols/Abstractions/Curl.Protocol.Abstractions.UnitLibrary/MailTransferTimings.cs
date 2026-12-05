namespace Curl.Protocol.Abstractions;

/// <summary>
/// Builds the <see cref="TransferTimings" /> of an IMAP, POP3 or SMTP transfer the way curl
/// 8.23.0 stamps them (STD-271): <c>%{time_appconnect}</c> is the end of the <c>STARTTLS</c> or
/// <c>STLS</c> handshake when the session upgraded, and <c>%{time_pretransfer}</c> is taken when
/// the protocol's connect phase (greeting, capabilities, upgrade and login) ended, not right
/// after the TCP connect.
/// </summary>
public static class MailTransferTimings
{
    /// <summary>
    /// Gives the timings of a transfer that succeeded, with the pre- and post-transfer stamps
    /// at <paramref name="connectPhaseEnded" /> when the session ran its connect phase, else at
    /// <paramref name="connectEnded" /> (a kept connection resumed with no connect phase), and
    /// the connector's <see cref="ConnectTimings.TlsHandshakeCompleted" /> replaced by
    /// <paramref name="upgradeHandshakeEnded" /> when the session upgraded the connection.
    /// </summary>
    /// <param name="started">When the handler began, the origin of every time.</param>
    /// <param name="connect">The connector's timings, or <see langword="null" /> when it recorded none.</param>
    /// <param name="connectEnded">When the connector returned the connection.</param>
    /// <param name="connectPhaseEnded">When the session's login ended, or <see langword="null" /> when it ran none.</param>
    /// <param name="upgradeHandshakeEnded">When the session's <c>STARTTLS</c> handshake ended, or <see langword="null" /> when it made none.</param>
    /// <param name="completed">When the transfer completed, the first byte and the total.</param>
    /// <returns>The timings, in the order <c>connect &lt;= pretransfer &lt;= starttransfer &lt;= total</c>.</returns>
    public static TransferTimings Of(
        long started, ConnectTimings? connect, long connectEnded, long? connectPhaseEnded, long? upgradeHandshakeEnded, long completed)
    {
        long pretransfer = connectPhaseEnded ?? connectEnded;
        ConnectTimings? upgraded = upgradeHandshakeEnded is { } handshake && connect is not null
            ? connect with { TlsHandshakeCompleted = handshake }
            : connect;
        return new TransferTimings(started, upgraded, pretransfer, pretransfer, completed, completed);
    }
}
