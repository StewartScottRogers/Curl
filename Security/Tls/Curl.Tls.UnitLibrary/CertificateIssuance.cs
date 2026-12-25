using System.Formats.Asn1;

namespace Curl.Tls;

/// <summary>
/// Tells whether one X.509 certificate issued another: the names chain and the signature verifies (RFC 5280 section
/// 6.1.3, steps (a)(1) and (a)(4)). Whether the issuer may issue certificates, and whether either is in date, is the
/// caller's to check.
/// </summary>
public static class CertificateIssuance
{
    /// <summary>
    /// Tells whether <paramref name="issuer" />'s key signed <paramref name="certificate" /> and its subject is, byte for
    /// byte, the issuer <paramref name="certificate" /> names.
    /// </summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <param name="issuer">The DER certificate that may have issued it.</param>
    /// <returns>
    /// <see langword="true" /> only when both hold; <see langword="false" /> also when either does not parse or the
    /// signature is of an algorithm this library does not know.
    /// </returns>
    public static bool IsIssuedBy(byte[] certificate, byte[] issuer)
    {
        ArgumentNullException.ThrowIfNull(certificate);
        ArgumentNullException.ThrowIfNull(issuer);
        try
        {
            OcspCertificateFields issued = OcspCertificateFields.Read(certificate);
            OcspCertificateFields signer = OcspCertificateFields.Read(issuer);
            return issued.Issuer.AsSpan().SequenceEqual(signer.Subject)
                && signer.PublicKey.VerifySignature(
                    OcspSignatureAlgorithm.FindRule(issued.SignatureAlgorithm, signer.PublicKey),
                    issued.TbsCertificate,
                    issued.Signature) is null;
        }
        catch (AsnContentException)
        {
            return false;
        }
    }
}
