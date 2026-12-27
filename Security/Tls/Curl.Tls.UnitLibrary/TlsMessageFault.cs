namespace Curl.Tls;

/// <summary>
/// What was wrong inside a handshake message of an accepted type and length, where OpenSSL names it more closely than the
/// alert the client answers with does (ADR-1967).
/// </summary>
public enum TlsMessageFault
{
    /// <summary>The extensions of a ServerHello do not fill the rest of it, or those of a TLS 1.3 CertificateRequest run past its end.</summary>
    BadLength,

    /// <summary>The fields of a message do not add up to its length.</summary>
    LengthMismatch,

    /// <summary>A Finished is not as long as the hash of the handshake.</summary>
    BadDigestLength,

    /// <summary>A Finished of the right length does not hold the hash the handshake calls for.</summary>
    DigestCheckFailed,

    /// <summary>A TLS 1.3 CertificateRequest has no <c>signature_algorithms</c>.</summary>
    MissingSignatureAlgorithms,

    /// <summary>A TLS 1.2 CertificateRequest lists no signature scheme, or half of one.</summary>
    SignatureAlgorithmsError,

    /// <summary>A CertificateStatus is of a type other than <c>ocsp</c>.</summary>
    UnsupportedStatusType,

    /// <summary>A ServerKeyExchange names no curve, or one the client did not offer.</summary>
    WrongCurve,

    /// <summary>A CertificateVerify names a signature scheme the client did not offer.</summary>
    WrongSignatureType,
}
