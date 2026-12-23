using System.Formats.Asn1;
using System.Security.Cryptography;

namespace Curl.Extension.Abstractions.CertificateTransparency;

/// <summary>
/// Verifies the Signed Certificate Timestamps embedded in a certificate (RFC 6962 §3.2 and §3.3). Which logs count, and when,
/// is the caller's to say: <c>--require-sct</c> takes them from a log list, <c>--sigstore-bundle</c> from a trusted root.
/// </summary>
public static class EmbeddedTimestampVerification
{
    /// <summary>The object identifier of the certificate extension that holds the SCT list (RFC 6962 §3.3).</summary>
    public const string ExtensionOid = "1.3.6.1.4.1.11129.2.4.2";

    /// <summary>The TLS <c>HashAlgorithm</c> value of SHA-256.</summary>
    internal const byte Sha256 = 4;

    /// <summary>The TLS <c>SignatureAlgorithm</c> value of RSA (PKCS #1 v1.5).</summary>
    internal const byte Rsa = 1;

    /// <summary>The TLS <c>SignatureAlgorithm</c> value of ECDSA.</summary>
    internal const byte Ecdsa = 3;

    /// <summary>Tells whether at least one SCT embedded in a certificate is signed by a log the caller trusts.</summary>
    /// <param name="certificate">The certificate's DER encoding.</param>
    /// <param name="issuerPublicKey">The DER <c>SubjectPublicKeyInfo</c> of the certificate's issuer.</param>
    /// <param name="trustedKeyFor">Gives the DER <c>SubjectPublicKeyInfo</c> of the log an SCT names, or <see langword="null" /> when that log, or that SCT's time, is not trusted.</param>
    /// <returns>Whether one verifies over the reconstructed precertificate entry; <see langword="false" /> also when the certificate carries none.</returns>
    /// <exception cref="AsnContentException">The certificate is not well formed DER.</exception>
    /// <exception cref="FormatException">The SCT list is not well formed.</exception>
    public static bool HasTrustedTimestamp(ReadOnlyMemory<byte> certificate, byte[] issuerPublicKey, Func<SignedCertificateTimestamp, byte[]?> trustedKeyFor)
    {
        ArgumentNullException.ThrowIfNull(trustedKeyFor);
        if (EmbeddedTimestamps.Of(certificate) is not { } embedded)
        {
            return false;
        }

        var issuerKeyHash = SHA256.HashData(issuerPublicKey);
        return SignedCertificateTimestamp.ParseList(embedded.List).Any(timestamp =>
            trustedKeyFor(timestamp) is { } logKey
            && SignatureVerifies(logKey, timestamp, timestamp.SignedDataFor(issuerKeyHash, embedded.TbsCertificate.Span)));
    }

    /// <summary>Checks one SCT's signature with a log's key.</summary>
    /// <param name="logKey">The log's DER <c>SubjectPublicKeyInfo</c>.</param>
    /// <param name="timestamp">The SCT.</param>
    /// <param name="signedData">The data the log signed.</param>
    /// <returns>Whether the signature is SHA-256 with ECDSA or RSA and the key verifies it.</returns>
    internal static bool SignatureVerifies(byte[] logKey, SignedCertificateTimestamp timestamp, byte[] signedData)
    {
        if (timestamp.HashAlgorithm != Sha256)
        {
            return false;
        }

        try
        {
            return timestamp.SignatureAlgorithm switch
            {
                Ecdsa => EcdsaVerifies(logKey, signedData, timestamp.Signature.Span),
                Rsa => RsaVerifies(logKey, signedData, timestamp.Signature.Span),
                _ => false,
            };
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool EcdsaVerifies(byte[] logKey, byte[] signedData, ReadOnlySpan<byte> signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(logKey, out _);
        return key.VerifyData(signedData, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }

    private static bool RsaVerifies(byte[] logKey, byte[] signedData, ReadOnlySpan<byte> signature)
    {
        using var key = RSA.Create();
        key.ImportSubjectPublicKeyInfo(logKey, out _);
        return key.VerifyData(signedData, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    }
}
