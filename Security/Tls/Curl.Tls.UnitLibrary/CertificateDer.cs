using System.Formats.Asn1;

namespace Curl.Tls;

/// <summary>Checks where the DER of a certificate a server sent ends.</summary>
internal static class CertificateDer
{
    /// <summary>
    /// Says whether bytes follow the certificate, which OpenSSL refuses with <c>cert length mismatch</c>. Bytes that are no
    /// ASN.1 value have no end to go by, and are left for reading the certificate to refuse.
    /// </summary>
    /// <param name="certificate">One entry of the server's Certificate message.</param>
    /// <returns><see langword="true" /> when an ASN.1 value starts the entry and ends before it does.</returns>
    public static bool HasBytesAfterIt(byte[] certificate) =>
        AsnDecoder.TryReadEncodedValue(certificate, AsnEncodingRules.BER, out _, out _, out _, out int length) && length < certificate.Length;
}
