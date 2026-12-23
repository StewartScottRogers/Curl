namespace Curl.Tls;

/// <summary>
/// What a completed TLS 1.2, 1.1 or 1.0 handshake fixes for the one that renegotiates it on the same
/// connection (RFC 5746 sections 3.4 and 3.5): its version, the verify data of both Finished messages,
/// which <c>renegotiation_info</c> carries, and whether it had the extended master secret, which OpenSSL
/// lets no renegotiation drop.
/// </summary>
/// <param name="Version">The version negotiated.</param>
/// <param name="ClientVerifyData">The verify data of the client's Finished.</param>
/// <param name="ServerVerifyData">The verify data of the server's Finished.</param>
/// <param name="ExtendedMasterSecret">Whether the master secret was the extended master secret (RFC 7627).</param>
internal sealed record Tls12RenegotiatedHandshake(
    TlsProtocolVersion Version,
    byte[] ClientVerifyData,
    byte[] ServerVerifyData,
    bool ExtendedMasterSecret);
