namespace Curl.Tls;

/// <summary>
/// What was wrong with a record the server sent (ADR-1982), or inside a handshake message of an accepted type and length (ADR-1967),
/// where OpenSSL names it more closely than the alert the client answers with does.
/// </summary>
public enum TlsReadFault
{
    /// <summary>The extensions of a ServerHello do not fill the rest of it, or those of a TLS 1.3 CertificateRequest run past its end.</summary>
    BadLength,

    /// <summary>An extension runs past the end of the extensions it is among.</summary>
    BadExtension,

    /// <summary>A CertificateVerify is too short to name a signature scheme.</summary>
    BadPacket,

    /// <summary>A record is as long as its cipher suite asks but does not decrypt, or not to what its tag or MAC covers, where OpenSSL finds that inside the cipher.</summary>
    CipherOperationFailed,

    /// <summary>The fields of a message do not add up to its length.</summary>
    LengthMismatch,

    /// <summary>An ECDHE ServerKeyExchange is too short to name a curve, or a record is shorter than the MAC at its end.</summary>
    LengthTooShort,

    /// <summary>A Finished is not as long as the hash of the handshake.</summary>
    BadDigestLength,

    /// <summary>A Finished of the right length does not hold the hash the handshake calls for.</summary>
    DigestCheckFailed,

    /// <summary>A TLS 1.3 CertificateRequest has no <c>signature_algorithms</c>.</summary>
    MissingSignatureAlgorithms,

    /// <summary>A TLS 1.2 CertificateRequest lists no signature scheme, or half of one.</summary>
    SignatureAlgorithmsError,

    /// <summary>A ServerHello does not carry <c>renegotiation_info</c>: the server may be open to renegotiation attacks (RFC 5746).</summary>
    UnsafeLegacyRenegotiation,

    /// <summary>A CertificateStatus is of a type other than <c>ocsp</c>.</summary>
    UnsupportedStatusType,

    /// <summary>A ServerKeyExchange names no curve, or one the client did not offer.</summary>
    WrongCurve,

    /// <summary>A CertificateVerify names a signature scheme the client did not offer, or one for another kind of key.</summary>
    WrongSignatureType,

    /// <summary>An alert record does not hold exactly one alert.</summary>
    InvalidAlert,

    /// <summary>An alert is of a level that is neither warning nor fatal.</summary>
    UnknownAlertType,

    /// <summary>The server sent its fifth warning alert in a row.</summary>
    TooManyWarningAlerts,

    /// <summary>The server declined, with a warning alert, to renegotiate, in a handshake that renegotiates nothing.</summary>
    NoRenegotiation,

    /// <summary>The server sent one empty record more in a row than the client passes over.</summary>
    RecordTooSmall,
}
