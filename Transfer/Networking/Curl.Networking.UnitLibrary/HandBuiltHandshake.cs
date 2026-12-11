using System.Security.Authentication;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// How a hand-built handshake ended: the connected stream and what was negotiated, or why
/// it failed.
/// </summary>
/// <param name="Stream">The connected stream, or <see langword="null" /> when the handshake failed.</param>
/// <param name="ProtocolVersion">The version negotiated.</param>
/// <param name="CipherSuite">The suite negotiated, by its code point.</param>
/// <param name="ApplicationProtocol">The protocol the server selected through ALPN, or <see langword="null" />.</param>
/// <param name="Failure">Why the handshake failed, or <see langword="null" /> when it completed.</param>
/// <param name="CertificateStatus">
/// What <c>--cert-status</c> found in the stapled OCSP response of a completed handshake, or
/// <see langword="null" /> when it was not given (BL-875).
/// </param>
/// <param name="EchRetryConfigs">
/// The <c>retry_configs</c> a server that completed a TLS 1.3 handshake sent in answer to
/// GREASE, or <see langword="null" /> when it sent none (BL-1171).
/// </param>
internal sealed record HandBuiltHandshake(
    Stream? Stream,
    SslProtocols ProtocolVersion,
    ushort CipherSuite,
    string? ApplicationProtocol,
    TlsHandshakeFailure? Failure,
    OcspStapleOutcome? CertificateStatus = null,
    EchConfigList? EchRetryConfigs = null)
{
    // TLS 1.3's version code point, which TlsProtocolVersion does not name.
    private const ushort Tls13WireVersion = 0x0304;

    /// <summary>Gets the stream the handshake read the server's records from, which a read that decrypted an alert asks how the connection ends (STD-408), or <see langword="null" />.</summary>
    internal ConnectionStream? Transport { get; init; }

    /// <summary>Gets the key exchange group negotiated, or <see langword="null" /> when none was (BL-4009).</summary>
    internal ushort? NegotiatedGroup { get; init; }

    /// <summary>Gets the scheme of the server signature that verified, or <see langword="null" /> when none named one.</summary>
    internal ushort? PeerSignatureScheme { get; init; }

    /// <summary>Gets the algorithm OID of the key behind the server signature that verified, or <see langword="null" />.</summary>
    internal string? PeerSignatureKeyAlgorithmOid { get; init; }

    /// <summary>Describes a completed TLS 1.3 handshake.</summary>
    /// <param name="stream">The connected stream.</param>
    /// <returns>The outcome.</returns>
    internal static HandBuiltHandshake Completed(Tls13ClientStream stream) =>
        new(stream, SslProtocols.Tls13, stream.Handshake.CipherSuite!.Code, stream.Handshake.ApplicationProtocol, null, stream.Handshake.CertificateStatus, stream.Handshake.EncryptedClientHelloRetryConfigs)
        {
            NegotiatedGroup = stream.Handshake.NegotiatedGroup,
            PeerSignatureScheme = stream.Handshake.PeerSignatureScheme,
            PeerSignatureKeyAlgorithmOid = stream.Handshake.PeerSignatureKeyAlgorithmOid,
        };

    /// <summary>Describes a completed TLS 1.2, 1.1 or 1.0 handshake.</summary>
    /// <param name="stream">The connected stream.</param>
    /// <returns>The outcome.</returns>
    internal static HandBuiltHandshake Completed(Tls12ClientStream stream) =>
        new(
            stream,
            ToSslProtocols(stream.Handshake.Version!.Value),
            stream.Handshake.CipherSuite!.Code,
            stream.Handshake.ApplicationProtocol,
            null,
            stream.Handshake.CertificateStatus)
        {
            NegotiatedGroup = stream.Handshake.NegotiatedGroup,
            PeerSignatureScheme = stream.Handshake.PeerSignatureScheme,
            PeerSignatureKeyAlgorithmOid = stream.Handshake.PeerSignatureKeyAlgorithmOid,
        };

    /// <summary>Describes a failed handshake.</summary>
    /// <param name="failure">Why it failed.</param>
    /// <returns>The outcome.</returns>
    internal static HandBuiltHandshake Failed(TlsHandshakeFailure failure) =>
        new(null, SslProtocols.None, 0, null, failure);

    /// <summary>
    /// Describes what a handshake had negotiated when its verifier was presented the server's
    /// chain, for a handshake that then failed (BL-1178).
    /// </summary>
    /// <param name="presented">The chain as presented, or <see langword="null" /> when none was.</param>
    /// <returns>The version, suite and ALPN protocol; <see cref="SslProtocols.None" /> and zero when no chain was presented.</returns>
    internal static HandBuiltHandshake NegotiatedBy(ServerCertificateChain? presented) => presented switch
    {
        null => new(null, SslProtocols.None, 0, null, null),
        { ProtocolVersion: Tls13WireVersion } => new(null, SslProtocols.Tls13, presented.CipherSuite, presented.ApplicationProtocol, null),
        _ => new(null, ToSslProtocols((TlsProtocolVersion)presented.ProtocolVersion), presented.CipherSuite, presented.ApplicationProtocol, null),
    };

    /// <summary>Names a TLS 1.2-and-below version as <see cref="SslProtocols" /> does, for the handshake event.</summary>
    /// <param name="version">The version negotiated.</param>
    /// <returns>The same version as an <see cref="SslProtocols" /> value.</returns>
    internal static SslProtocols ToSslProtocols(TlsProtocolVersion version) => version switch
    {
        TlsProtocolVersion.Tls10 => TlsVersionRange.Tls10,
        TlsProtocolVersion.Tls11 => TlsVersionRange.Tls11,
        _ => SslProtocols.Tls12,
    };
}
