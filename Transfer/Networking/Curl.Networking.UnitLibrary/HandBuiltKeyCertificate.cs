using System.Security.Cryptography.X509Certificates;

using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A <c>--cert</c> certificate whose private key the BCL cannot hold - Ed25519, Ed448,
/// ML-DSA or <c>id-RSASSA-PSS</c> - carried beside it as the hand-built TLS client's signing key (ADR-0301). The
/// certificate itself has no private key, so only the hand-built client can present it.
/// </summary>
/// <param name="certificate">The certificate, copied; the caller still disposes it.</param>
/// <param name="furtherCertificates">The DER certificates sent after it, in the order they are sent.</param>
/// <param name="signingKey">The signing key for the certificate's public key.</param>
internal sealed class HandBuiltKeyCertificate(X509Certificate2 certificate, IReadOnlyList<byte[]> furtherCertificates, TlsSigningKey signingKey)
    : ClientCertificateWithChain(certificate, furtherCertificates)
{
    /// <summary>The signing key for the certificate's public key.</summary>
    public TlsSigningKey SigningKey { get; } = signingKey;
}
