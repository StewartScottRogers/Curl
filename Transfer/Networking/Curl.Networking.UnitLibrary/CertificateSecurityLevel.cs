using System.Collections.Frozen;
using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Networking;

/// <summary>
/// The highest OpenSSL security level, 0 to 5, a certificate's public key and its signature each reach, as
/// OpenSSL's <c>check_key_level</c> and <c>check_sig_level</c> (<c>crypto/x509/x509_vfy.c</c>) judge them:
/// levels 1 to 5 ask for 80, 112, 128, 192 and 256 bits of security. A key or signature not listed here, or
/// one that does not decode, reaches no level above 0 (STD-519, BL-6975, ADR-1684).
/// </summary>
internal static class CertificateSecurityLevel
{
    private const string RsaEncryption = "1.2.840.113549.1.1.1";

    private const string RsassaPss = "1.2.840.113549.1.1.10";

    private const string Dsa = "1.2.840.10040.4.1";

    private const string EcPublicKey = "1.2.840.10045.2.1";

    private const string Sha1 = "1.3.14.3.2.26";

    // The bits of security levels 1 to 5 ask for (OpenSSL's minbits_table).
    private static readonly int[] StrengthOfLevel = [80, 112, 128, 192, 256];

    // The smallest RSA modulus OpenSSL gives that strength: its ossl_ifc_ffc_compute_security_bits rounds the
    // FIPS 140 IG 7.5 formula to a multiple of 8, so a 920-bit key counts as 80 bits (each bound measured
    // with openssl verify -auth_level on OpenSSL 3.5.10, one bit either side).
    private static readonly int[] RsaModulusOfLevel = [920, 1963, 2671, 6947, 13914];

    // The smallest DSA prime of that strength (OpenSSL's BN_security_bits, which goes in these steps).
    private static readonly int[] DsaPrimeOfLevel = [1024, 2048, 3072, 7680, 15360];

    // The order, in bits, of each named curve with 160 bits or more; a key is worth half of them.
    private static readonly FrozenDictionary<string, int> CurveOrderBits = new Dictionary<string, int>
    {
        ["1.2.840.10045.3.1.1"] = 192, // prime192v1
        ["1.2.840.10045.3.1.2"] = 192, // prime192v2
        ["1.2.840.10045.3.1.3"] = 192, // prime192v3
        ["1.2.840.10045.3.1.4"] = 239, // prime239v1
        ["1.2.840.10045.3.1.5"] = 239, // prime239v2
        ["1.2.840.10045.3.1.6"] = 239, // prime239v3
        ["1.2.840.10045.3.1.7"] = 256, // prime256v1
        ["1.3.132.0.1"] = 163, // sect163k1
        ["1.3.132.0.2"] = 162, // sect163r1
        ["1.3.132.0.3"] = 238, // sect239k1
        ["1.3.132.0.8"] = 161, // secp160r1
        ["1.3.132.0.9"] = 161, // secp160k1
        ["1.3.132.0.10"] = 256, // secp256k1
        ["1.3.132.0.15"] = 163, // sect163r2
        ["1.3.132.0.16"] = 281, // sect283k1
        ["1.3.132.0.17"] = 282, // sect283r1
        ["1.3.132.0.24"] = 193, // sect193r1
        ["1.3.132.0.25"] = 193, // sect193r2
        ["1.3.132.0.26"] = 232, // sect233k1
        ["1.3.132.0.27"] = 233, // sect233r1
        ["1.3.132.0.30"] = 161, // secp160r2
        ["1.3.132.0.31"] = 192, // secp192k1
        ["1.3.132.0.32"] = 225, // secp224k1
        ["1.3.132.0.33"] = 224, // secp224r1
        ["1.3.132.0.34"] = 384, // secp384r1
        ["1.3.132.0.35"] = 521, // secp521r1
        ["1.3.132.0.36"] = 407, // sect409k1
        ["1.3.132.0.37"] = 409, // sect409r1
        ["1.3.132.0.38"] = 570, // sect571k1
        ["1.3.132.0.39"] = 570, // sect571r1
        ["1.3.36.3.3.2.8.1.1.1"] = 160, // brainpoolP160r1
        ["1.3.36.3.3.2.8.1.1.2"] = 160, // brainpoolP160t1
        ["1.3.36.3.3.2.8.1.1.3"] = 192, // brainpoolP192r1
        ["1.3.36.3.3.2.8.1.1.4"] = 192, // brainpoolP192t1
        ["1.3.36.3.3.2.8.1.1.5"] = 224, // brainpoolP224r1
        ["1.3.36.3.3.2.8.1.1.6"] = 224, // brainpoolP224t1
        ["1.3.36.3.3.2.8.1.1.7"] = 256, // brainpoolP256r1
        ["1.3.36.3.3.2.8.1.1.8"] = 256, // brainpoolP256t1
        ["1.3.36.3.3.2.8.1.1.9"] = 320, // brainpoolP320r1
        ["1.3.36.3.3.2.8.1.1.10"] = 320, // brainpoolP320t1
        ["1.3.36.3.3.2.8.1.1.11"] = 384, // brainpoolP384r1
        ["1.3.36.3.3.2.8.1.1.12"] = 384, // brainpoolP384t1
        ["1.3.36.3.3.2.8.1.1.13"] = 512, // brainpoolP512r1
        ["1.3.36.3.3.2.8.1.1.14"] = 512, // brainpoolP512t1
        ["1.2.156.10197.1.301"] = 256, // SM2
    }.ToFrozenDictionary();

    // Algorithms whose one identifier names both the key and the signature it makes, with the level both reach.
    private static readonly FrozenDictionary<string, int> KeyAndSignatureLevels = new Dictionary<string, int>
    {
        ["1.3.101.112"] = 3, // Ed25519
        ["1.3.101.113"] = 4, // Ed448, 224 bits
        ["2.16.840.1.101.3.4.3.17"] = 3, // ML-DSA-44
        ["2.16.840.1.101.3.4.3.18"] = 4, // ML-DSA-65
        ["2.16.840.1.101.3.4.3.19"] = 5, // ML-DSA-87
        ["2.16.840.1.101.3.4.3.20"] = 3, // SLH-DSA-SHA2-128s
        ["2.16.840.1.101.3.4.3.21"] = 3, // SLH-DSA-SHA2-128f
        ["2.16.840.1.101.3.4.3.22"] = 4, // SLH-DSA-SHA2-192s
        ["2.16.840.1.101.3.4.3.23"] = 4, // SLH-DSA-SHA2-192f
        ["2.16.840.1.101.3.4.3.24"] = 5, // SLH-DSA-SHA2-256s
        ["2.16.840.1.101.3.4.3.25"] = 5, // SLH-DSA-SHA2-256f
        ["2.16.840.1.101.3.4.3.26"] = 3, // SLH-DSA-SHAKE-128s
        ["2.16.840.1.101.3.4.3.27"] = 3, // SLH-DSA-SHAKE-128f
        ["2.16.840.1.101.3.4.3.28"] = 4, // SLH-DSA-SHAKE-192s
        ["2.16.840.1.101.3.4.3.29"] = 4, // SLH-DSA-SHAKE-192f
        ["2.16.840.1.101.3.4.3.30"] = 5, // SLH-DSA-SHAKE-256s
        ["2.16.840.1.101.3.4.3.31"] = 5, // SLH-DSA-SHAKE-256f
    }.ToFrozenDictionary();

    // The level of a digest, whose strength is half its length, by the digest's own identifier (RSA-PSS names it
    // in its parameters) and by that of each signature algorithm over it. SHA-1 counts as 63 bits and MD5 as 39,
    // below level 1, so they are left out.
    private static readonly FrozenDictionary<string, int> DigestLevels = new Dictionary<string, int>
    {
        ["1.3.36.3.3.1.2"] = 1, // ripemd160WithRSA
        ["2.16.840.1.101.3.4.2.4"] = 2, // SHA-224
        ["1.2.840.113549.1.1.14"] = 2, // sha224WithRSAEncryption
        ["1.2.840.10045.4.3.1"] = 2, // ecdsa-with-SHA224
        ["2.16.840.1.101.3.4.3.1"] = 2, // dsa_with_SHA224
        ["2.16.840.1.101.3.4.2.5"] = 2, // SHA-512/224
        ["1.2.840.113549.1.1.15"] = 2, // sha512-224WithRSAEncryption
        ["2.16.840.1.101.3.4.2.7"] = 2, // SHA3-224
        ["2.16.840.1.101.3.4.3.5"] = 2, // dsa_with_SHA3-224
        ["2.16.840.1.101.3.4.3.9"] = 2, // ecdsa_with_SHA3-224
        ["2.16.840.1.101.3.4.3.13"] = 2, // RSA-SHA3-224
        ["2.16.840.1.101.3.4.2.1"] = 3, // SHA-256
        ["1.2.840.113549.1.1.11"] = 3, // sha256WithRSAEncryption
        ["1.2.840.10045.4.3.2"] = 3, // ecdsa-with-SHA256
        ["2.16.840.1.101.3.4.3.2"] = 3, // dsa_with_SHA256
        ["2.16.840.1.101.3.4.2.6"] = 3, // SHA-512/256
        ["1.2.840.113549.1.1.16"] = 3, // sha512-256WithRSAEncryption
        ["2.16.840.1.101.3.4.2.8"] = 3, // SHA3-256
        ["2.16.840.1.101.3.4.3.6"] = 3, // dsa_with_SHA3-256
        ["2.16.840.1.101.3.4.3.10"] = 3, // ecdsa_with_SHA3-256
        ["2.16.840.1.101.3.4.3.14"] = 3, // RSA-SHA3-256
        ["1.2.156.10197.1.501"] = 3, // SM2-with-SM3
        ["2.16.840.1.101.3.4.2.2"] = 4, // SHA-384
        ["1.2.840.113549.1.1.12"] = 4, // sha384WithRSAEncryption
        ["1.2.840.10045.4.3.3"] = 4, // ecdsa-with-SHA384
        ["2.16.840.1.101.3.4.3.3"] = 4, // dsa_with_SHA384
        ["2.16.840.1.101.3.4.2.9"] = 4, // SHA3-384
        ["2.16.840.1.101.3.4.3.7"] = 4, // dsa_with_SHA3-384
        ["2.16.840.1.101.3.4.3.11"] = 4, // ecdsa_with_SHA3-384
        ["2.16.840.1.101.3.4.3.15"] = 4, // RSA-SHA3-384
        ["2.16.840.1.101.3.4.2.3"] = 5, // SHA-512
        ["1.2.840.113549.1.1.13"] = 5, // sha512WithRSAEncryption
        ["1.2.840.10045.4.3.4"] = 5, // ecdsa-with-SHA512
        ["2.16.840.1.101.3.4.3.4"] = 5, // dsa_with_SHA512
        ["2.16.840.1.101.3.4.2.10"] = 5, // SHA3-512
        ["2.16.840.1.101.3.4.3.8"] = 5, // dsa_with_SHA3-512
        ["2.16.840.1.101.3.4.3.12"] = 5, // ecdsa_with_SHA3-512
        ["2.16.840.1.101.3.4.3.16"] = 5, // RSA-SHA3-512
    }.ToFrozenDictionary();

    /// <summary>Returns the highest security level a certificate's public key reaches.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>0 to 5.</returns>
    internal static int OfKey(X509Certificate2 certificate) => OfPublicKeyInfo(certificate.PublicKey.ExportSubjectPublicKeyInfo());

    /// <summary>Returns the highest security level a public key reaches.</summary>
    /// <param name="publicKeyInfo">The DER of its <c>SubjectPublicKeyInfo</c> (RFC 5280, section 4.1).</param>
    /// <returns>0 to 5.</returns>
    internal static int OfPublicKeyInfo(ReadOnlyMemory<byte> publicKeyInfo)
    {
        try
        {
            var info = new AsnReader(publicKeyInfo, AsnEncodingRules.BER).ReadSequence();
            var algorithm = info.ReadSequence();
            return algorithm.ReadObjectIdentifier() switch
            {
                RsaEncryption or RsassaPss => LevelReached(RsaModulusOfLevel, RsaModulusBits(info.ReadBitString(out _))),
                Dsa => OfDsaParameters(algorithm.ReadSequence()),
                EcPublicKey => LevelReached(StrengthOfLevel, CurveOrderBitsOf(algorithm) / 2),
                var other => KeyAndSignatureLevels.GetValueOrDefault(other),
            };
        }
        catch (AsnContentException)
        {
            return 0;
        }
    }

    /// <summary>Returns the highest security level the signature over a certificate reaches.</summary>
    /// <param name="certificate">The certificate.</param>
    /// <returns>0 to 5.</returns>
    internal static int OfSignature(X509Certificate2 certificate)
    {
        // Certificate ::= SEQUENCE { tbsCertificate, signatureAlgorithm, signatureValue }; it already parsed.
        var fields = new AsnReader(certificate.RawDataMemory, AsnEncodingRules.BER).ReadSequence();
        fields.ReadEncodedValue();
        return OfSignatureAlgorithm(fields.ReadEncodedValue());
    }

    /// <summary>Returns the highest security level a signature algorithm reaches.</summary>
    /// <param name="signatureAlgorithm">The DER of its <c>AlgorithmIdentifier</c>.</param>
    /// <returns>0 to 5.</returns>
    internal static int OfSignatureAlgorithm(ReadOnlyMemory<byte> signatureAlgorithm)
    {
        try
        {
            var algorithm = new AsnReader(signatureAlgorithm, AsnEncodingRules.BER).ReadSequence();
            var oid = algorithm.ReadObjectIdentifier();
            return oid == RsassaPss
                ? DigestLevels.GetValueOrDefault(DigestOfPssParameters(algorithm.ReadSequence()))
                : DigestLevels.GetValueOrDefault(oid, KeyAndSignatureLevels.GetValueOrDefault(oid));
        }
        catch (AsnContentException)
        {
            return 0;
        }
    }

    private static int LevelReached(int[] minimumOfLevel, int bits) => minimumOfLevel.Count(minimum => bits >= minimum);

    private static int RsaModulusBits(byte[] rsaPublicKey) => BitLength(new AsnReader(rsaPublicKey, AsnEncodingRules.BER).ReadSequence());

    private static int BitLength(AsnReader integer) => (int)BigInteger.Abs(integer.ReadInteger()).GetBitLength();

    // Dss-Parms ::= SEQUENCE { p, q, g }: the weaker of the prime's strength and half the subgroup's bits.
    private static int OfDsaParameters(AsnReader parameters) =>
        Math.Min(LevelReached(DsaPrimeOfLevel, BitLength(parameters)), LevelReached(StrengthOfLevel, BitLength(parameters) / 2));

    // A named curve's order, 0 for a curve not listed, or the order of explicit ECParameters ::= SEQUENCE
    // { version, fieldID, curve, base, order, ... }, which OpenSSL judges alike (measured).
    private static int CurveOrderBitsOf(AsnReader algorithm)
    {
        if (algorithm.PeekTag() == Asn1Tag.ObjectIdentifier)
        {
            return CurveOrderBits.GetValueOrDefault(algorithm.ReadObjectIdentifier());
        }

        var explicitCurve = algorithm.ReadSequence();
        for (var field = 0; field < 4; field++)
        {
            explicitCurve.ReadEncodedValue();
        }

        return BitLength(explicitCurve);
    }

    // RSASSA-PSS-params ::= SEQUENCE { [0] hashAlgorithm DEFAULT sha1, ... } (RFC 4055, section 3.1).
    private static string DigestOfPssParameters(AsnReader parameters)
    {
        var hashAlgorithm = new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true);
        return parameters.HasData && parameters.PeekTag() == hashAlgorithm
            ? parameters.ReadSequence(hashAlgorithm).ReadSequence().ReadObjectIdentifier()
            : Sha1;
    }
}
