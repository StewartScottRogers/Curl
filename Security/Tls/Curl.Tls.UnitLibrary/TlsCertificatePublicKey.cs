using System.Formats.Asn1;
using System.Numerics;
using System.Security.Cryptography;
using Curl.Cryptography;

namespace Curl.Tls;

/// <summary>
/// The public key of an X.509 certificate, read straight from its DER
/// <c>SubjectPublicKeyInfo</c> so that RSA-PSS and Ed25519 keys read the same on every
/// platform, and the CertificateVerify check against it (RFC 8446 section 4.4.3).
/// </summary>
/// <param name="AlgorithmOid">The key's algorithm OID.</param>
/// <param name="CurveOid">The named curve OID of an EC key, otherwise <see langword="null" />.</param>
/// <param name="KeyBits">The contents of the <c>subjectPublicKey</c> bit string.</param>
/// <param name="SubjectPublicKeyInfo">The whole DER <c>SubjectPublicKeyInfo</c>.</param>
public sealed record TlsCertificatePublicKey(string AlgorithmOid, string? CurveOid, byte[] KeyBits, byte[] SubjectPublicKeyInfo)
{
    private const int Pkcs1Type1Overhead = 11;
    private const int MaximumRsaModulusLength = 16384 / 8;
    private const int MaximumRsaExponentBits = 64;

    private static readonly Asn1Tag VersionTag = new(TagClass.ContextSpecific, 0, true);

    /// <summary>Reads the public key of the DER certificate <paramref name="certificate" />.</summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <returns>The key, or <see langword="null" /> when the certificate does not parse.</returns>
    public static TlsCertificatePublicKey? Read(byte[] certificate)
    {
        try
        {
            AsnReader tbs = new AsnReader(certificate, AsnEncodingRules.DER).ReadSequence().ReadSequence();
            if (tbs.PeekTag().HasSameClassAndValue(VersionTag))
            {
                tbs.ReadEncodedValue();
            }

            for (int field = 0; field < 5; field++)
            {
                tbs.ReadEncodedValue();
            }

            return ReadSubjectPublicKeyInfo(tbs.ReadEncodedValue().ToArray());
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    /// <summary>Reads a DER <c>SubjectPublicKeyInfo</c>.</summary>
    /// <param name="subjectPublicKeyInfo">The DER <c>SubjectPublicKeyInfo</c>.</param>
    /// <returns>The key.</returns>
    /// <exception cref="AsnContentException">The bytes are not a <c>SubjectPublicKeyInfo</c>.</exception>
    internal static TlsCertificatePublicKey ReadSubjectPublicKeyInfo(byte[] subjectPublicKeyInfo)
    {
        AsnReader spki = new AsnReader(subjectPublicKeyInfo, AsnEncodingRules.DER).ReadSequence();
        AsnReader algorithm = spki.ReadSequence();
        string algorithmOid = algorithm.ReadObjectIdentifier();
        string? curveOid = algorithm.HasData && algorithm.PeekTag().HasSameClassAndValue(Asn1Tag.ObjectIdentifier)
            ? algorithm.ReadObjectIdentifier()
            : null;
        return new TlsCertificatePublicKey(algorithmOid, curveOid, spki.ReadBitString(out _), subjectPublicKeyInfo);
    }

    /// <summary>Checks a TLS 1.3 CertificateVerify signature made with this key.</summary>
    /// <param name="scheme">The signature scheme the CertificateVerify names.</param>
    /// <param name="content">The signed content (<see cref="TlsSignatureScheme.BuildCertificateVerifyContent" />).</param>
    /// <param name="signature">The signature.</param>
    /// <returns>
    /// <see langword="null" /> when the signature verifies;
    /// <see cref="TlsAlertDescription.IllegalParameter" /> when the scheme is not a TLS 1.3
    /// CertificateVerify scheme or does not fit this key;
    /// <see cref="TlsAlertDescription.BadCertificate" /> when the key does not import; or
    /// <see cref="TlsAlertDescription.DecryptError" /> when the signature is wrong.
    /// </returns>
    public TlsAlertDescription? VerifySignature(ushort scheme, byte[] content, byte[] signature) =>
        VerifySignature(TlsSignatureScheme.FindRule(scheme), content, signature);

    /// <summary>
    /// Checks a signature by <paramref name="rule" />, with the alerts of
    /// <see cref="VerifySignature(ushort, byte[], byte[])" />: a missing rule, or one that
    /// does not fit this key, is <see cref="TlsAlertDescription.IllegalParameter" />. A rule
    /// with no curve fits an EC key on any curve.
    /// </summary>
    internal TlsAlertDescription? VerifySignature(TlsSignatureRule? rule, byte[] content, byte[] signature)
    {
        if (rule is null || rule.KeyOid != AlgorithmOid || (rule.CurveOid is not null && rule.CurveOid != CurveOid))
        {
            return TlsAlertDescription.IllegalParameter;
        }

        try
        {
            return Verify(rule, content, signature) ? null : TlsAlertDescription.DecryptError;
        }
        catch (Exception exception) when (exception is CryptographicException or AsnContentException)
        {
            return TlsAlertDescription.BadCertificate;
        }
    }

    /// <summary>
    /// Encrypts a TLS 1.2 and below RSA pre-master secret to this key with PKCS #1 v1.5
    /// (RFC 5246 section 7.4.7.1).
    /// </summary>
    /// <param name="preMasterSecret">The secret.</param>
    /// <param name="minimumKeyBits">The length in bits of the shortest key to encrypt to.</param>
    /// <returns>The encrypted pre-master secret, or <see langword="null" /> when this is not an <c>rsaEncryption</c> key, it does not import or it is too short.</returns>
    internal byte[]? EncryptPkcs1(byte[] preMasterSecret, int minimumKeyBits)
    {
        if (AlgorithmOid != TlsSignatureScheme.RsaEncryptionOid)
        {
            return null;
        }

        try
        {
            using RSA rsa = RSA.Create();
            rsa.ImportRSAPublicKey(KeyBits, out _);
            return rsa.KeySize < minimumKeyBits ? null : rsa.Encrypt(preMasterSecret, RSAEncryptionPadding.Pkcs1);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private bool Verify(TlsSignatureRule rule, byte[] content, byte[] signature) => rule.Kind switch
    {
        TlsSignatureKind.Ecdsa => VerifyEcdsa(rule.Hash, content, signature),
        TlsSignatureKind.Ed25519 => VerifyEd25519(content, signature),
        TlsSignatureKind.Dsa => VerifyDsa(rule.Hash, content, signature),
        TlsSignatureKind.Ed448 => VerifyEd448(content, signature),
        TlsSignatureKind.MlDsa => VerifyMlDsa(content, signature),
        _ => VerifyRsa(rule, content, signature),
    };

    private bool VerifyRsa(TlsSignatureRule rule, byte[] content, byte[] signature) => rule.Kind switch
    {
        TlsSignatureKind.RsaMd5Sha1 or TlsSignatureKind.RsaPkcs1Sha224 => VerifyHandBuiltPkcs1(rule.Kind, content, signature),
        TlsSignatureKind.RsaPss when rule.PssEncoding is { } encoding => VerifyStatedRsaPss(rule.Hash, encoding, content, signature),
        _ => VerifyRsa(rule.Hash, rule.Kind == TlsSignatureKind.RsaPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1, content, signature),
    };

    /// <summary>The BCL's RSASSA-PSS takes only a salt as long as the hash and MGF1 over that hash, so a signature that states them is checked by <see cref="RsaPssVerification" />.</summary>
    private bool VerifyStatedRsaPss(HashAlgorithmName hash, (HashAlgorithmName MaskHash, int SaltLength) encoding, byte[] content, byte[] signature)
    {
        using RSA rsa = RSA.Create();
        rsa.ImportRSAPublicKey(KeyBits, out _);
        return RsaPssVerification.Verify(rsa.ExportParameters(false), content, signature, hash, encoding.MaskHash, encoding.SaltLength);
    }

    /// <summary>
    /// The BCL verifies PKCS #1 v1.5 only with a DigestInfo of a hash it computes, so TLS 1.0
    /// and 1.1's bare MD5 and SHA-1 block and <c>rsa_pkcs1_sha224</c>'s block are checked with
    /// the public operation s^e mod n, which involves no secret.
    /// </summary>
    private bool VerifyHandBuiltPkcs1(TlsSignatureKind kind, byte[] content, byte[] signature)
    {
        AsnReader key = new AsnReader(KeyBits, AsnEncodingRules.DER).ReadSequence();
        BigInteger modulus = key.ReadInteger();
        BigInteger exponent = key.ReadInteger();
        key.ThrowIfNotEmpty();
        var value = new BigInteger(signature, isUnsigned: true, isBigEndian: true);
        if (!IsUsableHandBuiltPkcs1Key(modulus, exponent, TlsSignatureScheme.HandBuiltPkcs1PayloadLength(kind)) || signature.Length != modulus.GetByteCount(isUnsigned: true) || value >= modulus)
        {
            return false;
        }

        BigInteger recovered = BigInteger.ModPow(value, exponent, modulus);
        return recovered == new BigInteger(TlsSignatureScheme.BuildHandBuiltPkcs1Block(kind, content, signature.Length), isUnsigned: true, isBigEndian: true);
    }

    /// <summary>
    /// Whether a server's RSA key can carry a block of <paramref name="payloadLength" /> bytes
    /// and 11 of padding within OpenSSL's limits on the public operation: a modulus of at
    /// most 16384 bits and an exponent of at most 64 bits.
    /// </summary>
    private static bool IsUsableHandBuiltPkcs1Key(BigInteger modulus, BigInteger exponent, int payloadLength) =>
        modulus.Sign > 0
        && modulus.GetByteCount(isUnsigned: true) >= payloadLength + Pkcs1Type1Overhead
        && modulus.GetByteCount(isUnsigned: true) <= MaximumRsaModulusLength
        && exponent.Sign > 0
        && exponent.GetBitLength() <= MaximumRsaExponentBits;

    private bool VerifyRsa(HashAlgorithmName hash, RSASignaturePadding padding, byte[] content, byte[] signature)
    {
        using RSA rsa = RSA.Create();
        rsa.ImportRSAPublicKey(KeyBits, out _);
        return rsa.VerifyData(content, signature, hash, padding);
    }

    private bool VerifyEcdsa(HashAlgorithmName hash, byte[] content, byte[] signature) => CurveOid switch
    {
        TlsSignatureScheme.BrainpoolP256r1Oid => VerifyBrainpoolEcdsa(Cryptography.BrainpoolCurve.BrainpoolP256r1, hash, content, signature),
        TlsSignatureScheme.BrainpoolP384r1Oid => VerifyBrainpoolEcdsa(Cryptography.BrainpoolCurve.BrainpoolP384r1, hash, content, signature),
        TlsSignatureScheme.BrainpoolP512r1Oid => VerifyBrainpoolEcdsa(Cryptography.BrainpoolCurve.BrainpoolP512r1, hash, content, signature),
        _ => VerifyBclEcdsa(hash, content, signature),
    };

    private bool VerifyBclEcdsa(HashAlgorithmName hash, byte[] content, byte[] signature)
    {
        using ECDsa ecdsa = ECDsa.Create();
        ecdsa.ImportSubjectPublicKeyInfo(SubjectPublicKeyInfo, out _);
        return ecdsa.VerifyHash(Cryptography.DsaSignature.HashData(content, hash), signature, DSASignatureFormat.Rfc3279DerSequence);
    }

    /// <summary>
    /// Checks an ECDSA signature by a brainpool key (RFC 7027) with the hand-built
    /// <see cref="Cryptography.BrainpoolEcdsa" /> of <c>Curl.Cryptography</c>, since the BCL has no
    /// brainpool curve on every platform. A key that is not an uncompressed point of the
    /// curve's length is a bad certificate; the signature is the DER <c>ECDSA-Sig-Value</c>
    /// of r and s (RFC 8422 section 5.4), and one that does not decode does not verify.
    /// </summary>
    private bool VerifyBrainpoolEcdsa(Cryptography.BrainpoolCurve curve, HashAlgorithmName hash, byte[] content, byte[] signature)
    {
        if (KeyBits.Length != Cryptography.BrainpoolEcdh.GetPublicKeyLength(curve))
        {
            throw new CryptographicException("A brainpool public key is an uncompressed point of the curve's length.");
        }

        byte[]? rs = DecodeDerSignature(signature, Cryptography.BrainpoolEcdsa.GetSignatureLength(curve) / 2);
        return rs is not null && Cryptography.BrainpoolEcdsa.VerifyHash(curve, KeyBits, Cryptography.DsaSignature.HashData(content, hash), rs);
    }

    /// <summary>
    /// Checks a DSA signature with the hand-built DSA of <c>Curl.Cryptography</c>, which
    /// reads the same on every platform where the BCL's does not (ADR-0118). The domain
    /// parameters p, q and g are the key's <c>Dss-Parms</c> and y the INTEGER in its bit
    /// string (RFC 3279 section 2.3.2); a key that does not read so is a bad certificate. The
    /// signature is the DER <c>Dss-Sig-Value</c> of r and s (RFC 5246 section 4.7), and one
    /// that does not decode does not verify.
    /// </summary>
    private bool VerifyDsa(HashAlgorithmName hash, byte[] content, byte[] signature)
    {
        AsnReader algorithm = new AsnReader(SubjectPublicKeyInfo, AsnEncodingRules.DER).ReadSequence().ReadSequence();
        algorithm.ReadObjectIdentifier();
        AsnReader domain = algorithm.ReadSequence();
        byte[] prime = ReadPositiveInteger(domain);
        byte[] subprime = ReadPositiveInteger(domain);
        byte[] generator = ReadPositiveInteger(domain);
        domain.ThrowIfNotEmpty();
        AsnReader keyBits = new(KeyBits, AsnEncodingRules.DER);
        byte[] publicKey = ReadPositiveInteger(keyBits);
        keyBits.ThrowIfNotEmpty();
        byte[]? rs = DecodeDerSignature(signature, subprime.Length);
        return rs is not null && Cryptography.DsaSignature.VerifyHash(prime, subprime, generator, publicKey, Cryptography.DsaSignature.HashData(content, hash), rs);
    }

    private static byte[] ReadPositiveInteger(AsnReader reader)
    {
        BigInteger value = reader.ReadInteger();
        return value.Sign > 0
            ? value.ToByteArray(isUnsigned: true, isBigEndian: true)
            : throw new CryptographicException("A DSA key's p, q, g and y are positive.");
    }

    /// <summary>Returns r || s, each <paramref name="subprimeLength" /> bytes, from a DER <c>Dss-Sig-Value</c> or <c>ECDSA-Sig-Value</c> (the same SEQUENCE of two INTEGERs), or <see langword="null" /> when it does not decode or a value is negative or longer than q.</summary>
    private static byte[]? DecodeDerSignature(byte[] signature, int subprimeLength)
    {
        try
        {
            AsnReader reader = new(signature, AsnEncodingRules.DER);
            AsnReader values = reader.ReadSequence();
            reader.ThrowIfNotEmpty();
            byte[] rs = new byte[2 * subprimeLength];
            bool fits = TryWriteFixedLength(values.ReadInteger(), rs.AsSpan(0, subprimeLength))
                & TryWriteFixedLength(values.ReadInteger(), rs.AsSpan(subprimeLength));
            values.ThrowIfNotEmpty();
            return fits ? rs : null;
        }
        catch (AsnContentException)
        {
            return null;
        }
    }

    private static bool TryWriteFixedLength(BigInteger value, Span<byte> destination)
    {
        if (value.Sign < 0 || value.GetByteCount(isUnsigned: true) > destination.Length)
        {
            return false;
        }

        _ = value.TryWriteBytes(destination[^value.GetByteCount(isUnsigned: true)..], out _, isUnsigned: true, isBigEndian: true);
        return true;
    }

    private bool VerifyEd25519(byte[] content, byte[] signature)
    {
        if (KeyBits.Length != Cryptography.Ed25519.PublicKeySize)
        {
            throw new CryptographicException("An Ed25519 public key is 32 bytes.");
        }

        return signature.Length == Cryptography.Ed25519.SignatureSize && Cryptography.Ed25519.Verify(KeyBits, content, signature);
    }

    private bool VerifyEd448(byte[] content, byte[] signature)
    {
        if (KeyBits.Length != Cryptography.Ed448.PublicKeySize)
        {
            throw new CryptographicException("An Ed448 public key is 57 bytes.");
        }

        return signature.Length == Cryptography.Ed448.SignatureSize && Cryptography.Ed448.Verify(KeyBits, content, signature);
    }

    /// <summary>
    /// Checks a pure ML-DSA signature with an empty context (draft-ietf-tls-mldsa) with the
    /// hand-built <see cref="Cryptography.MlDsa" />; the key's OID names the parameter set and
    /// its bit string is the raw public key (RFC 9881).
    /// </summary>
    private bool VerifyMlDsa(byte[] content, byte[] signature)
    {
        Cryptography.MlDsaParameterSet parameterSet = AlgorithmOid switch
        {
            TlsSignatureScheme.MlDsa44Oid => Cryptography.MlDsaParameterSet.MlDsa44,
            TlsSignatureScheme.MlDsa65Oid => Cryptography.MlDsaParameterSet.MlDsa65,
            _ => Cryptography.MlDsaParameterSet.MlDsa87,
        };
        if (KeyBits.Length != Cryptography.MlDsa.GetPublicKeySize(parameterSet))
        {
            throw new CryptographicException("An ML-DSA public key is its parameter set's length.");
        }

        return signature.Length == Cryptography.MlDsa.GetSignatureSize(parameterSet) && Cryptography.MlDsa.VerifyData(parameterSet, KeyBits, content, [], signature);
    }
}
