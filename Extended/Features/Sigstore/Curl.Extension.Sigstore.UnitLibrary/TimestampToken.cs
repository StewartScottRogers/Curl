using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore;

/// <summary>
/// An RFC 3161 timestamp token: the <c>TSTInfo</c> in its CMS <c>SignedData</c> (RFC 5652), signed by one timestamp
/// authority certificate that its ESS signing certificate attribute names (RFC 5816). Built by hand because
/// <c>System.Security.Cryptography.Pkcs</c> is a package, not part of the .NET runtime.
/// </summary>
internal sealed class TimestampToken
{
    private const string SignedDataOid = "1.2.840.113549.1.7.2";
    private const string TstInfoOid = "1.2.840.113549.1.9.16.1.4";
    private const string ContentTypeOid = "1.2.840.113549.1.9.3";
    private const string MessageDigestOid = "1.2.840.113549.1.9.4";
    private const string SigningCertificateOid = "1.2.840.113549.1.9.16.2.12";
    private const string SigningCertificateV2Oid = "1.2.840.113549.1.9.16.2.47";
    private const string TimeStampingOid = "1.3.6.1.5.5.7.3.8";
    private const byte SetOfTag = 0x31;

    private static readonly Asn1Tag Tagged0 = new(TagClass.ContextSpecific, 0, isConstructed: true);
    private static readonly Asn1Tag Tagged1 = new(TagClass.ContextSpecific, 1, isConstructed: true);

    private readonly List<X509Certificate2> certificates = [];
    private readonly byte[] tstInfo;
    private readonly DateTimeOffset generatedAt;
    private readonly HashAlgorithmName imprintAlgorithm;
    private readonly byte[] imprint;
    private readonly HashAlgorithmName digestAlgorithm;
    private readonly byte[] contentDigest;
    private readonly byte[] signedAttributes;
    private readonly byte[] signature;
    private readonly HashAlgorithmName signerHashAlgorithm;
    private readonly byte[] signerHash;

    private TimestampToken(byte[] response)
    {
        AsnReader reader = new(response, AsnEncodingRules.BER);
        var timeStampResponse = reader.ReadSequence();
        reader.ThrowIfNotEmpty();
        timeStampResponse.ReadSequence(); // The PKIStatusInfo: a refusal holds no token, so the next read fails.
        var contentInfo = timeStampResponse.ReadSequence();
        RequireOid(contentInfo, SignedDataOid);
        var signedData = contentInfo.ReadSequence(Tagged0).ReadSequence();
        signedData.ReadInteger();
        signedData.ReadSetOf();
        var encapsulated = signedData.ReadSequence();
        RequireOid(encapsulated, TstInfoOid);
        tstInfo = encapsulated.ReadSequence(Tagged0).ReadOctetString();
        ReadCertificatesAndCrls(signedData);
        var signers = signedData.ReadSetOf();
        var signer = signers.ReadSequence();
        signers.ThrowIfNotEmpty();

        signer.ReadInteger();
        signer.ReadEncodedValue(); // The signer identifier: the ESS signing certificate attribute names the certificate by its hash.
        digestAlgorithm = ReadHashAlgorithm(signer);
        signedAttributes = SignedAttributesOf(signer);
        signer.ReadSequence();
        signature = signer.ReadOctetString();

        var attributes = AttributesIn(signedAttributes);
        RequireOid(attributes[ContentTypeOid], TstInfoOid);
        contentDigest = attributes[MessageDigestOid].ReadOctetString();
        (signerHashAlgorithm, signerHash) = SignerCertificateHashIn(attributes);

        var information = new AsnReader(tstInfo, AsnEncodingRules.BER).ReadSequence();
        information.ReadInteger();
        information.ReadObjectIdentifier();
        var messageImprint = information.ReadSequence();
        imprintAlgorithm = ReadHashAlgorithm(messageImprint);
        imprint = messageImprint.ReadOctetString();
        information.ReadInteger();
        generatedAt = information.ReadGeneralizedTime();
    }

    /// <summary>Gives the time a trusted authority saw a signature.</summary>
    /// <param name="response">The DER <c>TimeStampResp</c>.</param>
    /// <param name="timestampedSignature">The bytes the timestamp must be over: the bundle's signature.</param>
    /// <param name="authorities">The trusted timestamp authorities.</param>
    /// <returns>The timestamp's time, or <see langword="null" /> when it is not one a trusted authority made over those bytes.</returns>
    public static DateTimeOffset? AuthenticatedTimeOf(byte[] response, byte[] timestampedSignature, IReadOnlyList<TrustedCertificateAuthority> authorities)
    {
        try
        {
            TimestampToken token = new(response);
            return token.Covers(timestampedSignature) && token.IsSignedByOneOf(authorities) ? token.generatedAt : null;
        }
        catch (Exception exception) when (exception is AsnContentException or CryptographicException or KeyNotFoundException)
        {
            return null;
        }
    }

    private bool Covers(byte[] timestampedSignature) =>
        CryptographicOperations.HashData(imprintAlgorithm, timestampedSignature).AsSpan().SequenceEqual(imprint)
        && CryptographicOperations.HashData(digestAlgorithm, tstInfo).AsSpan().SequenceEqual(contentDigest);

    // The authority may leave its certificates out of the token; the trusted root's chain then holds the signer's.
    private bool IsSignedByOneOf(IReadOnlyList<TrustedCertificateAuthority> authorities) =>
        certificates.Concat(authorities.SelectMany(authority => authority.Certificates)).FirstOrDefault(IsNamedSigner) is { } signer
        && MayTimestamp(signer)
        && SignatureVerifies(signer)
        && authorities.Any(authority => authority.Issued(signer, generatedAt, TimeStampingOid));

    private bool IsNamedSigner(X509Certificate2 certificate) =>
        CryptographicOperations.HashData(signerHashAlgorithm, certificate.RawData).AsSpan().SequenceEqual(signerHash);

    // RFC 3161 section 2.3: the usage must be there. A chain alone would also allow a certificate without any.
    private static bool MayTimestamp(X509Certificate2 certificate) =>
        certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Any(usages => usages.EnhancedKeyUsages[TimeStampingOid] is not null);

    private bool SignatureVerifies(X509Certificate2 signer)
    {
        using var ecdsa = signer.GetECDsaPublicKey();
        if (ecdsa is not null)
        {
            return ecdsa.VerifyData(signedAttributes, signature, digestAlgorithm, DSASignatureFormat.Rfc3279DerSequence);
        }

        using var rsa = signer.GetRSAPublicKey();
        return rsa is not null && rsa.VerifyData(signedAttributes, signature, digestAlgorithm, RSASignaturePadding.Pkcs1);
    }

    private void ReadCertificatesAndCrls(AsnReader signedData)
    {
        if (signedData.PeekTag() == Tagged0)
        {
            var encoded = signedData.ReadSetOf(Tagged0);
            while (encoded.HasData)
            {
                certificates.Add(X509CertificateLoader.LoadCertificate(encoded.ReadEncodedValue().Span));
            }
        }

        if (signedData.PeekTag() == Tagged1)
        {
            signedData.ReadEncodedValue();
        }
    }

    // RFC 5652 section 5.4: what is signed is the attributes' encoding with the SET OF tag in place of [0].
    private static byte[] SignedAttributesOf(AsnReader signer)
    {
        if (signer.PeekTag() != Tagged0)
        {
            throw new AsnContentException();
        }

        var encoded = signer.ReadEncodedValue().ToArray();
        encoded[0] = SetOfTag;
        return encoded;
    }

    private static Dictionary<string, AsnReader> AttributesIn(byte[] encoded)
    {
        Dictionary<string, AsnReader> values = [];
        var attributes = new AsnReader(encoded, AsnEncodingRules.BER).ReadSetOf();
        while (attributes.HasData)
        {
            var attribute = attributes.ReadSequence();
            values[attribute.ReadObjectIdentifier()] = attribute.ReadSetOf();
        }

        return values;
    }

    private static (HashAlgorithmName Algorithm, byte[] Hash) SignerCertificateHashIn(Dictionary<string, AsnReader> attributes)
    {
        if (attributes.TryGetValue(SigningCertificateOid, out var version1))
        {
            return (HashAlgorithmName.SHA1, version1.ReadSequence().ReadSequence().ReadSequence().ReadOctetString());
        }

        var identifier = attributes[SigningCertificateV2Oid].ReadSequence().ReadSequence().ReadSequence();
        var algorithm = identifier.PeekTag() == Asn1Tag.Sequence ? ReadHashAlgorithm(identifier) : HashAlgorithmName.SHA256;
        return (algorithm, identifier.ReadOctetString());
    }

    private static HashAlgorithmName ReadHashAlgorithm(AsnReader reader) => reader.ReadSequence().ReadObjectIdentifier() switch
    {
        "2.16.840.1.101.3.4.2.1" => HashAlgorithmName.SHA256,
        "2.16.840.1.101.3.4.2.2" => HashAlgorithmName.SHA384,
        "2.16.840.1.101.3.4.2.3" => HashAlgorithmName.SHA512,
        _ => throw new AsnContentException(),
    };

    private static void RequireOid(AsnReader reader, string oid)
    {
        if (reader.ReadObjectIdentifier() != oid)
        {
            throw new AsnContentException();
        }
    }
}
