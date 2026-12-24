using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// The facts a completed TLS handshake negotiated, reported through
/// <see cref="ITransferEvents.ReportTlsHandshake" /> (ADR-0046).
/// </summary>
/// <remarks>
/// Which of these <c>-v</c> prints depends on the platform's curl build: the Schannel
/// build prints only the ALPN lines, the OpenSSL build also the version, cipher and
/// certificate fields (ADR-0009).
/// </remarks>
public sealed record TlsHandshakeEvent
{
    /// <summary>
    /// Gets the negotiated TLS protocol version.
    /// </summary>
    public required SslProtocols ProtocolVersion { get; init; }

    /// <summary>
    /// Gets the negotiated cipher suite, or <see langword="null" /> when the platform does
    /// not report it.
    /// </summary>
    public required TlsCipherSuite? CipherSuite { get; init; }

    /// <summary>
    /// Gets the application protocol the server accepted through ALPN, or
    /// <see langword="null" /> when none was negotiated.
    /// </summary>
    public required string? NegotiatedApplicationProtocol { get; init; }

    /// <summary>
    /// Gets the application protocols offered through ALPN, in the order offered.
    /// </summary>
    public required IReadOnlyList<string> OfferedApplicationProtocols { get; init; }

    /// <summary>
    /// Gets the server's certificate, or <see langword="null" /> when none was presented.
    /// </summary>
    public required X509Certificate2? ServerCertificate { get; init; }

    /// <summary>
    /// Gets a value indicating whether the server's certificate was verified.
    /// </summary>
    public required bool CertificateVerified { get; init; }

    /// <summary>
    /// Gets OpenSSL's name for the key-exchange group the handshake used, such as
    /// <c>X25519MLKEM768</c> or <c>x25519</c>, or <see langword="null" /> when the platform
    /// does not report it (ADR-0085).
    /// </summary>
    public string? NegotiatedGroupName { get; init; }

    /// <summary>
    /// Gets OpenSSL's short name for the signature type the server signed the handshake
    /// with, such as <c>RSASSA-PSS</c>, or <see langword="null" /> when the platform does
    /// not report it (ADR-0085).
    /// </summary>
    public string? PeerSignatureTypeName { get; init; }

    /// <summary>
    /// Gets the certificate verification result as an OpenSSL <c>X509_V_</c> code, such as
    /// <c>0</c> for verified or <c>18</c> for a self-signed certificate, or
    /// <see langword="null" /> when the platform does not report one (ADR-0085).
    /// </summary>
    public long? CertificateVerifyResult { get; init; }

    /// <summary>
    /// Gets the server's certificate chain, the server's own certificate first: the verified
    /// chain when verification succeeded, else the chain as the server sent it. Empty when
    /// the platform does not report it (ADR-0085).
    /// </summary>
    public IReadOnlyList<X509Certificate2> PeerCertificateChain { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the handshake was with an HTTPS proxy rather than the
    /// origin, which makes curl's OpenSSL build say <c>Proxy certificate:</c> instead of
    /// <c>Server certificate:</c> (ADR-0085).
    /// </summary>
    public bool IsProxy { get; init; }

    /// <summary>
    /// Gets the host name, as the user gave it, that the server's certificate was checked
    /// against, or <see langword="null" /> when the host name was not checked (<c>-k</c>).
    /// An IP address is given without brackets (ADR-0085).
    /// </summary>
    public string? VerifiedHostName { get; init; }

    /// <summary>
    /// Gets a value indicating whether the handshake was a QUIC connect's (HTTP/3), which on
    /// Windows curl.se's LibreSSL build words rather than the Schannel build (ADR-0144).
    /// </summary>
    public bool IsQuic { get; init; }

    /// <summary>
    /// Gets the server key's hash as a <c>sha256//</c> <c>--pinnedpubkey</c> names it, such as
    /// <c>sha256//7VmZ...=</c>, which curl prints as <c>-v</c>'s <c> public key hash:</c> line,
    /// or <see langword="null" /> when no <c>sha256//</c> pin was checked (ADR-0336, BL-877).
    /// </summary>
    public string? PinnedPublicKeyHash { get; init; }

    /// <summary>
    /// Gets a value indicating whether the handshake failed, so that only the lines a curl build
    /// prints before its failure are printed: the Schannel build's ALPN offer and
    /// <c> public key hash:</c> line, all of the OpenSSL build's (ADR-0363, BL-1149).
    /// </summary>
    public bool Failed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the OpenSSL build's <c>ALPN: curl offers</c> line was already
    /// reported, ahead of the traced ClientHello, so the handshake's own lines leave it out (STD-401).
    /// </summary>
    public bool AlpnOfferReported { get; init; }

    /// <summary>
    /// Gets a value indicating whether the handshake waited for the first bytes to send them as early data, so the hello
    /// offered the session's protocol alone and curl says the server <c>confirmed to use</c> it (BL-7292).
    /// </summary>
    public bool WasDeferredForEarlyData { get; init; }

    /// <summary>
    /// Gets a value indicating whether the client offered a session and the server made a full handshake instead,
    /// which curl's OpenSSL build says before the certificate (BL-7292).
    /// </summary>
    public bool OfferedSessionNotResumed { get; init; }

    /// <summary>
    /// Gets the text curl's OpenSSL ECH build writes after <c>ECH: result: </c>, straight after
    /// <c>SSL connection using</c>, for a handshake under <c>--ech</c>, such as
    /// <c>status is sent GREASE, inner is NULL, outer is NULL</c>; or <see langword="null" />
    /// when <c>--ech</c> is off or the platform does not report it (ADR-0359, BL-1170).
    /// </summary>
    public string? EchResult { get; init; }

    /// <summary>
    /// Gets the lines curl's OpenSSL ECH build writes straight after the <c>ECH: result: </c>
    /// line when the server sent <c>retry_configs</c> in answer to GREASE, such as
    /// <c>ECH: retry_configs for NULL from NULL, 0 3</c>; empty when it sent none (BL-1171).
    /// </summary>
    public IReadOnlyList<string> EchRetryConfigLines { get; init; } = [];

    /// <summary>
    /// Gets the <c>--cacert</c> file the certificate was checked against, or
    /// <see langword="null" /> when none was given, for the Schannel build's
    /// <c>schannel: added N certificate(s) from CA file</c> line (BL-3754, CGR-225).
    /// </summary>
    public string? CaCertificateFile { get; init; }

    /// <summary>Gets how many certificates the <see cref="CaCertificateFile" /> added to the trust store.</summary>
    public int CaCertificateCount { get; init; }

    /// <summary>
    /// Gets a value indicating whether a failed handshake's certificate chain was accepted but no
    /// name in it matched the host, so the Schannel build prints one <c>did not match</c> line per
    /// certificate name before its failure text (STD-409, BL-6639).
    /// </summary>
    public bool HostNameMismatched { get; init; }

    /// <summary>
    /// Gets the DER of every certificate the server sent, its own first, which curl's Schannel build
    /// echoes as <c>-v</c> info lines when <c>-w</c> turns certificate info on (BL-6912, STD-495). Empty when
    /// the platform does not report them.
    /// </summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> SentCertificates { get; init; } = [];
}
