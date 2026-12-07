using System.Formats.Asn1;

namespace Curl.Tls;

/// <summary>
/// The parts of a DER X.509 certificate that checking an OCSP response needs (RFC 5280
/// section 4.1): the signed body and its signature, the serial number, the issuer and
/// subject names as DER, the public key, its validity period, whether the extended key
/// usage allows OCSP signing (RFC 6960 section 4.2.2.2), and what says whether the
/// certificate's own revocation is checked: <c>id-pkix-ocsp-nocheck</c> and CRL
/// distribution points; and the DER certificate itself, which the Schannel build's check of a
/// responder the issuer did not sign hands to a chain builder.
/// </summary>
/// <param name="TbsCertificate">The DER <c>tbsCertificate</c>, the bytes the issuer signed.</param>
/// <param name="SignatureAlgorithm">The DER <c>AlgorithmIdentifier</c> of the issuer's signature.</param>
/// <param name="Signature">The contents of the <c>signatureValue</c> bit string.</param>
/// <param name="SerialNumber">The contents of the <c>serialNumber</c> integer.</param>
/// <param name="Issuer">The DER issuer <c>Name</c>.</param>
/// <param name="Subject">The DER subject <c>Name</c>.</param>
/// <param name="PublicKey">The subject's public key.</param>
/// <param name="NotBefore">The first moment the certificate is valid.</param>
/// <param name="NotAfter">The last moment the certificate is valid.</param>
/// <param name="CanSignOcspResponses">Whether the extended key usage names <c>id-kp-OCSPSigning</c>.</param>
/// <param name="HasOcspNoCheck">Whether it carries <c>id-pkix-ocsp-nocheck</c> (RFC 6960 section 4.2.2.2.1).</param>
/// <param name="HasCrlDistributionPoints">Whether it carries the CRL distribution points extension (RFC 5280 section 4.2.1.13).</param>
/// <param name="HasAiaOcspLocation">Whether its authority information access extension names an <c>id-ad-ocsp</c> location (RFC 5280 section 4.2.2.1).</param>
/// <param name="Encoded">The DER certificate the fields were read from.</param>
internal sealed record OcspCertificateFields(
    byte[] TbsCertificate,
    byte[] SignatureAlgorithm,
    byte[] Signature,
    byte[] SerialNumber,
    byte[] Issuer,
    byte[] Subject,
    TlsCertificatePublicKey PublicKey,
    DateTimeOffset NotBefore,
    DateTimeOffset NotAfter,
    bool CanSignOcspResponses,
    bool HasOcspNoCheck,
    bool HasCrlDistributionPoints,
    bool HasAiaOcspLocation,
    byte[] Encoded)
{
    private const string AuthorityInfoAccessOid = "1.3.6.1.5.5.7.1.1";
    private const string OcspAccessMethodOid = "1.3.6.1.5.5.7.48.1";

    private const string ExtendedKeyUsageOid = "2.5.29.37";
    private const string OcspSigningOid = "1.3.6.1.5.5.7.3.9";
    private const string OcspNoCheckOid = "1.3.6.1.5.5.7.48.1.5";
    private const string CrlDistributionPointsOid = "2.5.29.31";

    private static readonly Asn1Tag VersionTag = new(TagClass.ContextSpecific, 0, true);
    private static readonly Asn1Tag ExtensionsTag = new(TagClass.ContextSpecific, 3, true);

    /// <summary>Reads the DER certificate <paramref name="certificate" />.</summary>
    /// <param name="certificate">The DER certificate.</param>
    /// <returns>Its fields.</returns>
    /// <exception cref="AsnContentException">The bytes are not a DER certificate.</exception>
    public static OcspCertificateFields Read(byte[] certificate)
    {
        AsnReader outer = new(certificate, AsnEncodingRules.DER);
        AsnReader sequence = outer.ReadSequence();
        outer.ThrowIfNotEmpty();
        byte[] tbsCertificate = sequence.ReadEncodedValue().ToArray();
        byte[] signatureAlgorithm = sequence.ReadEncodedValue().ToArray();
        byte[] signature = sequence.ReadBitString(out _);
        sequence.ThrowIfNotEmpty();

        AsnReader tbs = new AsnReader(tbsCertificate, AsnEncodingRules.DER).ReadSequence();
        if (tbs.PeekTag().HasSameClassAndValue(VersionTag))
        {
            tbs.ReadEncodedValue();
        }

        byte[] serialNumber = tbs.ReadIntegerBytes().ToArray();
        tbs.ReadEncodedValue();
        byte[] issuer = tbs.ReadEncodedValue().ToArray();
        AsnReader validity = tbs.ReadSequence();
        DateTimeOffset notBefore = ReadTime(validity);
        DateTimeOffset notAfter = ReadTime(validity);
        byte[] subject = tbs.ReadEncodedValue().ToArray();
        TlsCertificatePublicKey publicKey = TlsCertificatePublicKey.ReadSubjectPublicKeyInfo(tbs.ReadEncodedValue().ToArray());
        Dictionary<string, byte[]> extensions = ReadExtensionValues(tbs);
        return new OcspCertificateFields(
            tbsCertificate,
            signatureAlgorithm,
            signature,
            serialNumber,
            issuer,
            subject,
            publicKey,
            notBefore,
            notAfter,
            extensions.TryGetValue(ExtendedKeyUsageOid, out byte[]? usages) && KeyUsagesIncludeOcspSigning(usages),
            extensions.ContainsKey(OcspNoCheckOid),
            extensions.ContainsKey(CrlDistributionPointsOid),
            extensions.TryGetValue(AuthorityInfoAccessOid, out byte[]? access) && AccessIncludesOcsp(access),
            certificate);
    }

    /// <summary>Whether an <c>AuthorityInfoAccessSyntax</c> holds an <c>id-ad-ocsp</c> access description (RFC 5280 section 4.2.2.1).</summary>
    private static bool AccessIncludesOcsp(byte[] authorityInfoAccess)
    {
        AsnReader descriptions = new AsnReader(authorityInfoAccess, AsnEncodingRules.DER).ReadSequence();
        while (descriptions.HasData)
        {
            AsnReader description = descriptions.ReadSequence();
            if (description.ReadObjectIdentifier() == OcspAccessMethodOid)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The next <c>Time</c> of a <c>Validity</c>: a <c>UTCTime</c> through 2049, a <c>GeneralizedTime</c> after (RFC 5280 section 4.1.2.5).</summary>
    private static DateTimeOffset ReadTime(AsnReader validity) =>
        validity.PeekTag().HasSameClassAndValue(Asn1Tag.UtcTime)
            ? validity.ReadUtcTime()
            : validity.ReadGeneralizedTime();

    /// <summary>Reads the rest of a <c>tbsCertificate</c> after its key: the unique IDs, skipped, and the extensions' values by OID.</summary>
    private static Dictionary<string, byte[]> ReadExtensionValues(AsnReader tbs)
    {
        Dictionary<string, byte[]> values = [];
        while (tbs.HasData)
        {
            if (tbs.PeekTag().HasSameClassAndValue(ExtensionsTag))
            {
                AddExtensionValues(tbs.ReadSequence(ExtensionsTag).ReadSequence(), values);
            }
            else
            {
                tbs.ReadEncodedValue();
            }
        }

        return values;
    }

    private static void AddExtensionValues(AsnReader extensions, Dictionary<string, byte[]> values)
    {
        while (extensions.HasData)
        {
            AsnReader extension = extensions.ReadSequence();
            string oid = extension.ReadObjectIdentifier();
            if (extension.PeekTag().HasSameClassAndValue(Asn1Tag.Boolean))
            {
                extension.ReadBoolean();
            }

            values.TryAdd(oid, extension.ReadOctetString());
        }
    }

    private static bool KeyUsagesIncludeOcspSigning(byte[] extendedKeyUsage)
    {
        AsnReader usages = new AsnReader(extendedKeyUsage, AsnEncodingRules.DER).ReadSequence();
        while (usages.HasData)
        {
            if (usages.ReadObjectIdentifier() == OcspSigningOid)
            {
                return true;
            }
        }

        return false;
    }
}
