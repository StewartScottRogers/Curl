using Curl.Tls;

using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// OpenSSL's <c>X509_chain_check_suiteb</c>: every certificate is version 3 with a key on P-256 or P-384 that the mode
/// allows, signs the certificate below it with that curve's ECDSA digest, and the top one's own signature does too.
/// One instance judges one chain.
/// </summary>
internal sealed class OpenSslSuiteBChain(OpenSslSuiteB mode)
{
    private const string EllipticCurveKey = "1.2.840.10045.2.1";

    // Each curve's DER-encoded object identifier, as a certificate's key parameters hold it.
    private static readonly byte[] P256Parameters = [0x06, 0x08, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x03, 0x01, 0x07];

    private static readonly byte[] P384Parameters = [0x06, 0x05, 0x2B, 0x81, 0x04, 0x00, 0x22];

    private const string EcdsaWithSha256 = "1.2.840.10045.4.3.2";

    private const string EcdsaWithSha384 = "1.2.840.10045.4.3.3";

    private const long InvalidVersion = 56;

    private const long InvalidAlgorithm = 57;

    private const long InvalidCurve = 58;

    private const long InvalidSignatureAlgorithm = 59;

    private const long LevelNotAllowed = 60;

    private const long CannotSignP384WithP256 = 61;

    private readonly bool _allowsP384 = mode.Allows(TlsNamedGroup.Secp384r1);

    // Lost once a P-384 key is met: nothing above it may be P-256.
    private bool _allowsP256 = mode.Allows(TlsNamedGroup.Secp256r1);

    /// <summary>Returns OpenSSL's text for a verify result <see cref="Refusal" /> gave.</summary>
    /// <param name="verifyResult">The verify result, 56 to 61.</param>
    /// <returns>The <c>X509_verify_cert_error_string</c> text.</returns>
    public static string ErrorText(long verifyResult) => "Suite B: " + verifyResult switch
    {
        InvalidVersion => "certificate version invalid",
        InvalidAlgorithm => "invalid public key algorithm",
        InvalidCurve => "invalid ECC curve",
        InvalidSignatureAlgorithm => "invalid signature algorithm",
        LevelNotAllowed => "curve not allowed for this LOS",
        _ => "cannot sign P-384 with P-256",
    };

    /// <summary>Returns the verify result the chain is refused with, or <see langword="null" /> when Suite B allows it.</summary>
    /// <param name="certificates">The verified chain, the server's certificate first and the trust anchor last.</param>
    /// <returns>The verify result, 56 to 61.</returns>
    public long? Refusal(X509Certificate2[] certificates)
    {
        for (var depth = 0; depth < certificates.Length; depth++)
        {
            var signed = depth == 0 ? null : certificates[depth - 1].SignatureAlgorithm.Value;
            if (RefusalOf(certificates[depth], signed) is { } refusal)
            {
                return refusal;
            }
        }

        return certificates.Length == 0 ? null : RefusalOf(certificates[^1], certificates[^1].SignatureAlgorithm.Value);
    }

    // signatureAlgorithm is one the certificate's key made, or null for the server's own key, which made none here.
    private long? RefusalOf(X509Certificate2 certificate, string? signatureAlgorithm)
    {
        if (certificate.Version != 3)
        {
            return InvalidVersion;
        }

        return certificate.PublicKey.Oid.Value == EllipticCurveKey
            ? RefusalOfCurve(certificate.PublicKey.EncodedParameters!.RawData, signatureAlgorithm)
            : InvalidAlgorithm;
    }

    private long? RefusalOfCurve(ReadOnlySpan<byte> curve, string? signatureAlgorithm)
    {
        if (curve.SequenceEqual(P384Parameters))
        {
            var refusal = RefusalOfUse(signatureAlgorithm, EcdsaWithSha384, _allowsP384);
            _allowsP256 = false;
            return refusal;
        }

        return curve.SequenceEqual(P256Parameters) ? RefusalOfUse(signatureAlgorithm, EcdsaWithSha256, _allowsP256) : InvalidCurve;
    }

    private long? RefusalOfUse(string? signatureAlgorithm, string curvesAlgorithm, bool allowed)
    {
        if (signatureAlgorithm is not null && signatureAlgorithm != curvesAlgorithm)
        {
            return InvalidSignatureAlgorithm;
        }

        if (allowed)
        {
            return null;
        }

        // OpenSSL names the P-384-below-P-256 case when the refusal comes from a P-384 key met lower down.
        return mode.Allows(TlsNamedGroup.Secp256r1) && !_allowsP256 ? CannotSignP384WithP256 : LevelNotAllowed;
    }
}
