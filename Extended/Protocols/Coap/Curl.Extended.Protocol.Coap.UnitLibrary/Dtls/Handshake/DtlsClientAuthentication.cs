using Curl.Extended.Protocol.Coap.Client;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Extended.Protocol.Coap.Dtls.Handshake;

/// <summary>
/// The client's answer to a server's CertificateRequest (RFC 5246 sections 7.4.4, 7.4.6 and 7.4.8): the <c>--cert</c>
/// certificate with a CertificateVerify, or an empty Certificate when the transfer has none (ADR-2054).
/// </summary>
internal sealed class DtlsClientAuthentication
{
    private readonly IOwnHandshakeClientCertificate? certificate;

    private readonly ushort signatureScheme;

    private DtlsClientAuthentication(IOwnHandshakeClientCertificate? certificate, ushort signatureScheme)
    {
        this.certificate = certificate;
        this.signatureScheme = signatureScheme;
    }

    /// <summary>Gets the body of the client's Certificate message.</summary>
    public byte[] CertificateBody => BodyOf(new Tls12CertificateMessage(certificate?.CertificateChain ?? []).Encode());

    /// <summary>Chooses the certificate for a request, and the first signature scheme of the server's list its key can sign with.</summary>
    /// <param name="request">The server's CertificateRequest.</param>
    /// <param name="terms">The transfer's TLS options.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="CoapException">The certificate fits none of the server's schemes, exit 58: going on without it would drop <c>--cert</c> without a word.</exception>
    public static DtlsClientAuthentication AnswerTo(Tls12CertificateRequest request, OwnHandshakeTerms terms)
    {
        if (terms.ClientCertificateFor(request.CertificateAuthorities) is not { } certificate)
        {
            return new DtlsClientAuthentication(null, 0);
        }

        foreach (ushort scheme in request.SignatureAlgorithms!)
        {
            if (certificate.CanSign(scheme))
            {
                return new DtlsClientAuthentication(certificate, scheme);
            }
        }

        throw new CoapException(CurlExitCode.SslCertProblem, "DTLS handshake failed: the client certificate cannot sign with any signature algorithm the server accepts");
    }

    /// <summary>Gives the body of the CertificateVerify message, or <see langword="null" /> when no certificate was sent.</summary>
    /// <param name="handshakeMessages">The transcript through ClientKeyExchange.</param>
    /// <returns>The body, or <see langword="null" />.</returns>
    public byte[]? CertificateVerifyBodyOver(byte[] handshakeMessages) =>
        certificate is null ? null : BodyOf(new Tls12CertificateVerify(signatureScheme, certificate.Sign(signatureScheme, handshakeMessages)).Encode());

    private static byte[] BodyOf(byte[] encodedHandshakeMessage) => encodedHandshakeMessage[HandshakeMessage.HeaderLength..];
}
