using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Schannel's refusal, in the handshake, of a server whose certificates include one signed over
/// a broken digest - <c>md5WithRSAEncryption</c>, <c>md4WithRSAEncryption</c> or
/// <c>md2WithRSAEncryption</c> - whether it is the server's own certificate or an intermediate,
/// and whatever <c>-k</c>, <c>--cacert</c> or the revocation options say. A self-signed
/// certificate - one that names itself as its issuer and whose own key verifies its signature, a
/// root whose signature over itself proves nothing - is not refused for it; one that only carries
/// its issuer's name is (measured with Windows' curl 8.23.0: exit 35 <c>SEC_E_INVALID_TOKEN</c>;
/// STD-326, BL-6479; STD-363, BL-6549, ADR-1562).
/// </summary>
internal static class SchannelBrokenDigestSignature
{
    // md2WithRSAEncryption, md4WithRSAEncryption and md5WithRSAEncryption (RFC 8017 appendix A.2.4).
    private const string Md5WithRsaEncryption = "1.2.840.113549.1.1.4";

    private static readonly string?[] BrokenDigestSignatureAlgorithms =
    [
        "1.2.840.113549.1.1.2",
        "1.2.840.113549.1.1.3",
        Md5WithRsaEncryption,
    ];

    /// <summary>The exit 35 rejection curl's Schannel build reports for such a server.</summary>
    internal static (CurlExitCode ExitCode, string Message) Rejection =>
        (CurlExitCode.SslConnectError, TlsFailureMessages.SchannelInvalidToken);

    /// <summary>Says whether Schannel refuses the certificates a server sent for a broken-digest signature.</summary>
    /// <param name="sent">The certificates the server sent, its own first.</param>
    /// <returns><see langword="true" /> when one that is not self-signed is signed over MD5, MD4 or MD2.</returns>
    internal static bool RefusesAny(IEnumerable<X509Certificate2> sent) => sent.Any(IsRefused);

    private static bool IsRefused(X509Certificate2 certificate) =>
        BrokenDigestSignatureAlgorithms.Contains(certificate.SignatureAlgorithm.Value)
        && !IsSelfSigned(certificate);

    // Self-signed: it names itself as its issuer and its own RSA key verifies its MD5 signature over its contents.
    // MD2 and MD4 have no hash in the base class library, so a certificate signed over them is never taken as self-signed.
    private static bool IsSelfSigned(X509Certificate2 certificate) =>
        certificate.SubjectName.RawData.AsSpan().SequenceEqual(certificate.IssuerName.RawData)
        && certificate.SignatureAlgorithm.Value == Md5WithRsaEncryption
        && OwnKeyVerifiesMd5Signature(certificate);

    private static bool OwnKeyVerifiesMd5Signature(X509Certificate2 certificate)
    {
        using var key = certificate.GetRSAPublicKey();
        if (key is null)
        {
            return false;
        }

        var (signedContents, signature) = SignedContentsAndSignature(certificate.RawData);
        return key.VerifyData(signedContents, signature, HashAlgorithmName.MD5, RSASignaturePadding.Pkcs1);
    }

    // Certificate ::= SEQUENCE { tbsCertificate, signatureAlgorithm, signatureValue BIT STRING } (RFC 5280 section 4.1);
    // the certificate already parsed, so its outer structure is sound.
    private static (byte[] SignedContents, byte[] Signature) SignedContentsAndSignature(byte[] certificateDer)
    {
        var certificate = new AsnReader(certificateDer, AsnEncodingRules.DER).ReadSequence();
        var signedContents = certificate.ReadEncodedValue().ToArray();
        certificate.ReadEncodedValue();
        var signature = certificate.ReadBitString(out _);
        return (signedContents, signature);
    }
}
