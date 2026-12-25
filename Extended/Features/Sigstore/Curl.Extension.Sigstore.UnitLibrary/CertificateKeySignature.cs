using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore;

/// <summary>Verifies signatures by a certificate's ECDSA or RSA (PKCS #1 v1.5) key; any other key verifies nothing.</summary>
internal static class CertificateKeySignature
{
    // RFC 5758 and RFC 4055.
    private static readonly Dictionary<string, HashAlgorithmName> HashBySignatureAlgorithm = new(StringComparer.Ordinal)
    {
        ["1.2.840.10045.4.3.2"] = HashAlgorithmName.SHA256,
        ["1.2.840.10045.4.3.3"] = HashAlgorithmName.SHA384,
        ["1.2.840.10045.4.3.4"] = HashAlgorithmName.SHA512,
        ["1.2.840.113549.1.1.11"] = HashAlgorithmName.SHA256,
        ["1.2.840.113549.1.1.12"] = HashAlgorithmName.SHA384,
        ["1.2.840.113549.1.1.13"] = HashAlgorithmName.SHA512,
    };

    /// <summary>Verifies a signature.</summary>
    /// <param name="signer">The certificate whose key made it.</param>
    /// <param name="data">The signed bytes.</param>
    /// <param name="signature">The signature, DER for ECDSA.</param>
    /// <param name="hash">The hash it is over.</param>
    /// <returns><see langword="true" /> when it verifies.</returns>
    public static bool Verifies(X509Certificate2 signer, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature, HashAlgorithmName hash)
    {
        using var ecdsa = signer.GetECDsaPublicKey();
        if (ecdsa is not null)
        {
            return ecdsa.VerifyData(data, signature, hash, DSASignatureFormat.Rfc3279DerSequence);
        }

        using var rsa = signer.GetRSAPublicKey();
        return rsa is not null && rsa.VerifyData(data, signature, hash, RSASignaturePadding.Pkcs1);
    }

    /// <summary>Verifies the signature on a certificate (RFC 5280 section 4.1.1), with SHA-256, SHA-384 or SHA-512.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <param name="issuer">The certificate whose key must have signed it.</param>
    /// <returns><see langword="true" /> when it did.</returns>
    public static bool VerifiesOn(X509Certificate2 certificate, X509Certificate2 issuer)
    {
        var parts = new AsnReader(certificate.RawData, AsnEncodingRules.BER).ReadSequence();
        var signed = parts.ReadEncodedValue();
        return HashBySignatureAlgorithm.TryGetValue(parts.ReadSequence().ReadObjectIdentifier(), out var hash)
            && Verifies(issuer, signed.Span, parts.ReadBitString(out _), hash);
    }
}
