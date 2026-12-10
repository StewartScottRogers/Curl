namespace Curl.Tls;

/// <summary>
/// Chooses the certificate a client presents for a server's CertificateRequest, once the request's
/// list of acceptable certificate authorities is known.
/// </summary>
/// <param name="certificateAuthorities">
/// The DER-encoded distinguished names of the authorities the request names; empty when it names none.
/// </param>
/// <returns>The certificate to present, or <see langword="null" /> to answer with an empty Certificate.</returns>
public delegate TlsClientCertificate? TlsClientCertificateChooser(IReadOnlyList<byte[]> certificateAuthorities);
