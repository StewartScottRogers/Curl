using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// A <c>--cert</c> certificate carried with the other certificates its file held, which curl's
/// OpenSSL build sends after it in the TLS Certificate message, so that a server that knows only
/// the root can build the chain (STD-518, ADR-1676).
/// </summary>
/// <param name="certificate">The client's own certificate, with its key if it has one, copied; the caller still disposes it.</param>
/// <param name="furtherCertificates">The DER certificates sent after it, in the order they are sent.</param>
internal class ClientCertificateWithChain(X509Certificate2 certificate, IReadOnlyList<byte[]> furtherCertificates)
    : X509Certificate2(certificate)
{
    /// <summary>The DER certificates sent after the client's own, in the order they are sent; empty when the file held none.</summary>
    public IReadOnlyList<byte[]> FurtherCertificates { get; } = furtherCertificates;

    /// <summary>
    /// Whether a further certificate's key is below OpenSSL's security level, which fails the handshake once the server asks
    /// for the certificate (a PKCS#12 file's, measured with curl 8.24.0, ADR-1734).
    /// </summary>
    public bool HasFurtherKeyBelowSecurityLevel { get; init; }
}
