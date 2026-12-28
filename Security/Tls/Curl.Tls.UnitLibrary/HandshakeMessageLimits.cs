using System.Collections.Frozen;

namespace Curl.Tls;

/// <summary>
/// The longest body the client accepts of each handshake message a server sends, as OpenSSL accepts it: a message over
/// its limit is refused from its header, so a server cannot make the client hold what it will refuse. Measured with curl
/// 8.24.0, and with <c>openssl s_client</c> for the TLS 1.2 NewSessionTicket and the CompressedCertificate, which that
/// curl does not ask for (BL-7327, ADR-1898).
/// </summary>
internal static class HandshakeMessageLimits
{
    /// <summary>The longest Certificate body, compressed or not: OpenSSL's default <c>max_cert_list</c>.</summary>
    public const int LongestCertificateBody = 102400;

    private const int LongestTls12NewSessionTicketBody = 65541;

    private static readonly FrozenDictionary<HandshakeType, int> LongestBodies = new Dictionary<HandshakeType, int>
    {
        [HandshakeType.HelloRequest] = 0,
        [HandshakeType.ServerHello] = 65607,
        [HandshakeType.NewSessionTicket] = 131338,
        [HandshakeType.EncryptedExtensions] = 20000,
        [HandshakeType.Certificate] = LongestCertificateBody,
        [HandshakeType.ServerKeyExchange] = 102400,
        [HandshakeType.CertificateRequest] = 102400,
        [HandshakeType.ServerHelloDone] = 0,
        [HandshakeType.CertificateVerify] = 65539,
        [HandshakeType.Finished] = 64,
        [HandshakeType.CertificateStatus] = 16384,
        [HandshakeType.KeyUpdate] = 1,
        [HandshakeType.CompressedCertificate] = LongestCertificateBody,
    }.ToFrozenDictionary();

    /// <summary>Judges the length a TLS 1.3 message's header names, or that of a ServerHello before the version is known.</summary>
    /// <param name="type">A type the server may send now.</param>
    /// <param name="length">The body length the header names.</param>
    /// <returns><see langword="null" /> to read the message, or the alert OpenSSL sends for one that is too long.</returns>
    public static TlsAlertDescription? RefusalOf(HandshakeType type, int length) => RefusalOver(LongestBodies[type], length);

    /// <summary>As <see cref="RefusalOf(HandshakeType, int)" />, for a client whose longest Certificate is its own.</summary>
    /// <param name="type">A type the server may send now.</param>
    /// <param name="length">The body length the header names.</param>
    /// <param name="longestCertificateBody">The longest Certificate body this client reads.</param>
    /// <returns><see langword="null" /> to read the message, or the alert for one that is too long.</returns>
    public static TlsAlertDescription? RefusalOf(HandshakeType type, int length, int longestCertificateBody) =>
        type == HandshakeType.Certificate ? RefusalOver(longestCertificateBody, length) : RefusalOf(type, length);

    /// <summary>Judges the length a TLS 1.2 or below message's header names.</summary>
    /// <param name="type">A type the server may send now.</param>
    /// <param name="length">The body length the header names.</param>
    /// <returns><see langword="null" /> to read the message, or the alert OpenSSL sends for one that is too long.</returns>
    public static TlsAlertDescription? RefusalInTls12Of(HandshakeType type, int length) =>
        type == HandshakeType.NewSessionTicket ? RefusalOver(LongestTls12NewSessionTicketBody, length) : RefusalOf(type, length);

    private static TlsAlertDescription? RefusalOver(int longest, int length) =>
        length > longest ? TlsAlertDescription.IllegalParameter : null;
}
