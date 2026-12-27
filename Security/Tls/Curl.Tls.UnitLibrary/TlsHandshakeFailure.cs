namespace Curl.Tls;

/// <summary>
/// Why a handshake failed: the alert the client sent (or, over a byte stream, received),
/// and when that alert rejects the server's certificate chain, the verifier's reason, or
/// when it rejects the stapled OCSP response, the <see cref="OcspStapleOutcome" />.
/// Callers map it to curl's exit: 60 for a certificate rejection, 91 for a certificate
/// status rejection, 35 for any other handshake failure.
/// </summary>
/// <param name="Alert">The alert the client sends to the server, or the one it received (<see cref="Origin" />).</param>
/// <param name="CertificateRejection">
/// The <see cref="ServerCertificateVerdict.Rejection" /> when the verifier rejected the
/// chain, otherwise <see langword="null" />.
/// </param>
public sealed record TlsHandshakeFailure(TlsAlertDescription Alert, object? CertificateRejection)
{
    /// <summary>Gets a value indicating whether the failure is the verifier rejecting the server's certificate chain.</summary>
    public bool IsCertificateRejection => CertificateRejection is not null;

    /// <summary>
    /// Gets the outcome that failed the stapled OCSP response check the client runs when
    /// it asks for one (<c>--cert-status</c>), or <see langword="null" /> when that check
    /// did not fail the handshake. The alert is then <c>bad_certificate_status_response</c>.
    /// </summary>
    public OcspStapleOutcome? CertificateStatusRejection { get; init; }

    /// <summary>
    /// Gets the <c>retry_configs</c> the server sent in its EncryptedExtensions before the
    /// handshake failed, such as those of a server that rejected Encrypted Client Hello
    /// (alert <c>ech_required</c>), or <see langword="null" /> when it sent none.
    /// </summary>
    public EchConfigList? EchRetryConfigs { get; init; }

    /// <summary>
    /// Gets where the failure came from. The I/O-free handshakes only ever send an alert;
    /// <see cref="Tls13ClientConnection" /> and <see cref="Tls12ClientConnection" /> also
    /// report an alert the server sent and a transport that closed.
    /// </summary>
    public TlsHandshakeFailureOrigin Origin { get; init; } = TlsHandshakeFailureOrigin.AlertSent;

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because the server
    /// answered with a version below the lowest one the client offered (a server that speaks
    /// only TLS 1.0 answering a client whose range starts at TLS 1.1). Schannel reports that
    /// as <c>SEC_E_ALGORITHM_MISMATCH</c>, where a <c>protocol_version</c> alert the server sent
    /// is another status.
    /// </summary>
    public bool ServerChoseVersionBelowMinimum { get; init; }

    /// <summary>
    /// Gets a value indicating whether the alert the server sent (<see cref="TlsHandshakeFailureOrigin.AlertReceived" />)
    /// was a warning, such as <c>close_notify</c>, rather than fatal. Schannel names a warning's status apart from a fatal one.
    /// </summary>
    public bool ServerAlertWasWarning { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because what the server sent was no TLS record
    /// (an HTTP reply, zeros, an SSLv2 hello). Schannel reports that as <c>SEC_E_INVALID_TOKEN</c>.
    /// </summary>
    public bool ReceivedMalformedRecord { get; init; }

    /// <summary>
    /// Gets a value indicating whether the malformed record (<see cref="ReceivedMalformedRecord" />) had a TLS content type but a
    /// major version above 3. Schannel reports that as <c>SEC_E_INVALID_PARAMETER</c>.
    /// </summary>
    public bool ReceivedRecordVersionAboveTls { get; init; }

    /// <summary>
    /// Gets the content type (20 to 23) of the malformed record (<see cref="ReceivedMalformedRecord" />) when its header named a TLS
    /// content type, or <see langword="null" /> when it did not (an HTTP reply, zeros, an SSLv2 hello). Schannel names an alert
    /// record, and any record of a TLS content type under a TLS 1.0 minimum, apart from other malformed records (STD-407).
    /// </summary>
    public TlsContentType? MalformedRecordContentType { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because the server sent a well-formed record the handshake cannot
    /// accept (application data before it finished, or a record longer than allowed). Schannel never receives such a handshake.
    /// </summary>
    public bool ReceivedUnacceptableRecord { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because a record's header named a major version other than 3
    /// (<see cref="ReceivedMalformedRecord" />), as an HTTP reply to a ClientHello does. The OpenSSL build words that as
    /// <c>wrong version number</c>.
    /// </summary>
    public bool ReceivedRecordOfAnotherMajorVersion { get; init; }

    /// <summary>
    /// Gets a value indicating whether the server closed the transport (<see cref="TlsHandshakeFailureOrigin.TransportClosed" />)
    /// inside a record or a handshake message, with only part of it received. The OpenSSL build answers that with a
    /// <c>decode_error</c> alert before it fails with its unexpected-EOF text.
    /// </summary>
    public bool ClosedInsideRecordOrMessage { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because the server asked for a client certificate whose
    /// chain the caller refuses to send (<see cref="TlsClientCertificate.IsChainRefused" />).
    /// </summary>
    public bool ClientCertificateChainRefused { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake, its Certificate already sent, because the certificate's
    /// <c>id-RSASSA-PSS</c> key asks for a longer salt than TLS signs with (<see cref="RsaPssKeyRestriction.MinimumSaltLength" />).
    /// </summary>
    public bool ClientKeyRequiresLongerSalt { get; init; }

    /// <summary>
    /// Gets the stapled response that ended the handshake because it cannot be decoded
    /// (<see cref="Tls13ClientSettings.RefusesUndecodableOcspResponse" />), empty when the extension held none, or
    /// <see langword="null" /> when that is not what ended it.
    /// </summary>
    public byte[]? UndecodableOcspResponse { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended a TLS 1.3 handshake over an extension it knows in EncryptedExtensions or a
    /// Certificate, neither of which that extension is specified for (RFC 8446 section 4.2).
    /// </summary>
    public bool ExtensionMisplaced { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because the server chose a DHE prime shorter than
    /// <see cref="Tls12ClientSettings.MinimumDhPrimeBits" />.
    /// </summary>
    public bool DhePrimeTooSmall { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client refused a handshake message by its header: with <c>unexpected_message</c> a type
    /// that may not come now, with <c>illegal_parameter</c> a body longer than OpenSSL accepts of its type.
    /// </summary>
    public bool MessageRefusedByHeader { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client ended the handshake because a certificate the server sent has bytes after the end of its DER.
    /// </summary>
    public bool CertificateLengthMismatched { get; init; }

    /// <summary>Gets what was wrong with the record or message that ended the handshake, where OpenSSL names it; otherwise <see langword="null" />.</summary>
    public TlsReadFault? ReadFault { get; init; }

    /// <summary>Gets the server's signature that did not verify and so ended the handshake; <see langword="null" /> when that is not what ended it.</summary>
    public TlsRefusedSignature? RefusedSignature { get; init; }
}
