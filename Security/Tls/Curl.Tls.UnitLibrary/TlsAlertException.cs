namespace Curl.Tls;

/// <summary>
/// A TLS connection ended with a fatal alert after its handshake: the client sent
/// <see cref="Alert" /> because of what the server sent, or received it from the server.
/// <see cref="Tls13ClientStream" /> and <see cref="Tls12ClientStream" /> throw it from a
/// read or write, as <c>SslStream</c> throws an <see cref="IOException" />.
/// </summary>
public sealed class TlsAlertException : IOException
{
    /// <summary>Creates the exception for <paramref name="alert" />.</summary>
    /// <param name="alert">The alert.</param>
    /// <param name="isFromServer">Whether the server sent the alert, rather than the client.</param>
    public TlsAlertException(TlsAlertDescription alert, bool isFromServer)
        : base(isFromServer ? $"The server sent the TLS alert {alert}." : $"The client sent the TLS alert {alert}.")
    {
        Alert = alert;
        IsFromServer = isFromServer;
    }

    /// <summary>Gets the alert that ended the connection.</summary>
    public TlsAlertDescription Alert { get; }

    /// <summary>Gets a value indicating whether the server sent the alert; otherwise the client sent it.</summary>
    public bool IsFromServer { get; }

    /// <summary>Gets a value indicating whether the alert the server sent was a warning (level 1) rather than fatal.</summary>
    public bool IsWarning { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client sent the alert because the record's header is no TLS
    /// record's (an HTTP reply, zeros, an SSLv2 hello): a content type other than 20 to 23, or a major version other than 3.
    /// </summary>
    public bool IsMalformedRecord { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client sent the alert because a record's header had a TLS content type but a major version above 3.
    /// Schannel reports that as <c>SEC_E_INVALID_PARAMETER</c>, not as a record that is no TLS record.
    /// </summary>
    public bool IsRecordVersionAboveTls { get; init; }

    /// <summary>
    /// Gets the content type of the malformed record (<see cref="IsMalformedRecord" />) when its header named a TLS content type,
    /// otherwise <see langword="null" />. A server alert whose level is neither 1 nor 2 is a malformed alert record.
    /// </summary>
    public TlsContentType? MalformedRecordContentType { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client sent the alert because the record, though its header is well formed,
    /// is one the handshake cannot accept: application data before the handshake finished, or a record longer than a record may be.
    /// Schannel never receives such a handshake.
    /// </summary>
    public bool IsUnacceptableRecord { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client sent the alert because a record's header named a major version other than 3,
    /// as an HTTP reply to a ClientHello does. OpenSSL words that as <c>wrong version number</c> and traces no alert.
    /// </summary>
    public bool IsRecordOfAnotherMajorVersion { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client sent the alert because of a handshake message's header: with <c>unexpected_message</c>
    /// for a type that may not come now, with <c>illegal_parameter</c> for a body longer than OpenSSL accepts of its type.
    /// </summary>
    public bool IsMessageRefusedByHeader { get; init; }

    /// <summary>Gets what was wrong with the record or handshake message the client sent the alert for, where OpenSSL names it; otherwise <see langword="null" />.</summary>
    public TlsReadFault? ReadFault { get; init; }
}
