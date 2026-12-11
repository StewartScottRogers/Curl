using System.Security.Cryptography.X509Certificates;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The hand-built client's <c>--ssl-auto-client-cert</c> in the Schannel build: it holds every
/// qualifying certificate of the personal store (<see cref="AutomaticClientCertificate.ChooseAll" />)
/// and chooses one only once the server's CertificateRequest is read: the first that chains to an
/// authority the request names, or the first of all when it names none, as Schannel's automatic
/// credential and the SslStream route do (BL-6423, BL-6614).
/// </summary>
/// <param name="certificates">The qualifying certificates, in store order; disposed with this choice.</param>
internal sealed class AutomaticClientCertificateChoice(X509Certificate2[] certificates) : IDisposable
{
    /// <summary>Chooses the certificate to present for a CertificateRequest naming <paramref name="certificateAuthorities" />.</summary>
    /// <param name="certificateAuthorities">The DER distinguished names the request names; empty when it names none.</param>
    /// <returns>The certificate to present, or <see langword="null" /> when the store holds none the request accepts.</returns>
    public TlsClientCertificate? ChooseFor(IReadOnlyList<byte[]> certificateAuthorities) =>
        HandBuiltTlsProvider.ToTlsClientCertificate(AutomaticClientCertificate.FirstAcceptedByEncodedNames(certificates, certificateAuthorities));

    /// <summary>Disposes every certificate the choice holds.</summary>
    public void Dispose() => SslStreamTlsProvider.DisposeAll(certificates);
}
