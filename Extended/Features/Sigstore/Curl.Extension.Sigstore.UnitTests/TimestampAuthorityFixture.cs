using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>
/// A stand-in RFC 3161 timestamp authority: a self-signed CA, one signing certificate, and <c>TimeStampResp</c> messages
/// it signs, each part of which a test can get wrong through <see cref="Shape" />.
/// </summary>
internal sealed class TimestampAuthorityFixture : IDisposable
{
    public const string TimeStampingUsage = "1.3.6.1.5.5.7.3.8";
    public const string Sha256 = "2.16.840.1.101.3.4.2.1";
    public const string Sha384 = "2.16.840.1.101.3.4.2.2";
    public const string Sha512 = "2.16.840.1.101.3.4.2.3";
    private const string TstInfo = "1.2.840.113549.1.9.16.1.4";

    private static readonly Asn1Tag Tagged0 = new(TagClass.ContextSpecific, 0);
    private static readonly Asn1Tag Tagged1 = new(TagClass.ContextSpecific, 1);

    private readonly ECDsa rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private readonly AsymmetricAlgorithm signingKey;

    private readonly X509Certificate2 root;

    public TimestampAuthorityFixture(AsymmetricAlgorithm? key = null, string? usage = TimeStampingUsage, PublicKey? certifiedKey = null)
    {
        CertificateRequest rootRequest = new("CN=timestamp-test-root", rootKey, HashAlgorithmName.SHA256);
        rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        root = rootRequest.CreateSelfSigned(SigstoreFixture.IssuedAt.AddYears(-1), SigstoreFixture.IssuedAt.AddYears(5));
        signingKey = key ?? ECDsa.Create(ECCurve.NamedCurves.nistP256);
        CertificateRequest request = new(new X500DistinguishedName("CN=timestamp-test"), certifiedKey ?? new PublicKey(signingKey), HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        if (usage is not null)
        {
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid(usage)], true));
        }

        Certificate = request.Create(root.SubjectName, X509SignatureGenerator.CreateForECDsa(rootKey), SigstoreFixture.IssuedAt.AddYears(-1), SigstoreFixture.IssuedAt.AddYears(4), [5, 6, 7, 8]);
    }

    public X509Certificate2 Certificate { get; }

    /// <summary>Gets the authority as a trusted root names it: its signing certificate, then its root.</summary>
    public TrustedCertificateAuthority Trusted => new([Certificate, root], ValidityPeriod.Always);

    /// <summary>Gets the authority named by its root alone, so that a token must bring the signing certificate.</summary>
    public TrustedCertificateAuthority TrustedByRootOnly => new([root], ValidityPeriod.Always);

    public byte[] Respond(byte[] message, Shape? given = null)
    {
        var shape = given ?? new Shape();
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            using (writer.PushSequence())
            {
                writer.WriteInteger(0);
            }

            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(shape.ContentInfoOid);
                using (writer.PushSequence(Tagged0))
                {
                    WriteSignedData(writer, TstInfoOver(message, shape), shape);
                }
            }
        }

        return [.. writer.Encode(), .. shape.Trailing];
    }

    private void WriteSignedData(AsnWriter writer, byte[] tstInfo, Shape shape)
    {
        using (writer.PushSequence())
        {
            writer.WriteInteger(3);
            using (writer.PushSetOf())
            {
                WriteAlgorithm(writer, shape.Digest);
            }

            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier(shape.EncapsulatedOid);
                using (writer.PushSequence(Tagged0))
                {
                    writer.WriteOctetString(tstInfo);
                }
            }

            if (shape.WithCertificates)
            {
                using (writer.PushSetOf(Tagged0))
                {
                    writer.WriteEncodedValue(root.RawData);
                    writer.WriteEncodedValue(Certificate.RawData);
                }
            }

            if (shape.WithCrls)
            {
                using (writer.PushSetOf(Tagged1))
                {
                }
            }

            using (writer.PushSetOf())
            {
                WriteSignerInfo(writer, tstInfo, shape);
            }
        }
    }

    private void WriteSignerInfo(AsnWriter writer, byte[] tstInfo, Shape shape)
    {
        var attributes = SignedAttributes(tstInfo, shape);
        using (writer.PushSequence())
        {
            writer.WriteInteger(1);
            using (writer.PushSequence())
            {
                writer.WriteEncodedValue(root.SubjectName.RawData);
                writer.WriteInteger(Certificate.SerialNumberBytes.Span);
            }

            WriteAlgorithm(writer, shape.Digest);
            if (shape.WithSignedAttributes)
            {
                writer.WriteEncodedValue([0xA0, .. attributes.AsSpan(1)]);
            }

            WriteAlgorithm(writer, "1.2.840.10045.4.3.2");
            writer.WriteOctetString(Sign(attributes, HashOf(shape.Digest)));
        }
    }

    private byte[] Sign(byte[] attributes, HashAlgorithmName hash) => signingKey is ECDsa ecdsa
        ? ecdsa.SignData(attributes, hash, DSASignatureFormat.Rfc3279DerSequence)
        : ((RSA)signingKey).SignData(attributes, hash, RSASignaturePadding.Pkcs1);

    private byte[] SignedAttributes(byte[] tstInfo, Shape shape)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSetOf())
        {
            WriteAttribute(writer, "1.2.840.113549.1.9.3", value => value.WriteObjectIdentifier(shape.ContentTypeOid));
            WriteAttribute(writer, "1.2.840.113549.1.9.4", value => value.WriteOctetString(shape.ContentDigest ?? CryptographicOperations.HashData(HashOf(shape.Digest), tstInfo)));
            if (shape.SigningCertificateVersion == 1)
            {
                WriteAttribute(writer, "1.2.840.113549.1.9.16.2.12", value => WriteSigningCertificate(value, null, SHA1.HashData(Certificate.RawData)));
            }

            if (shape.SigningCertificateVersion == 2)
            {
                var hash = CryptographicOperations.HashData(HashOf(shape.SigningCertificateHash ?? Sha256), Certificate.RawData);
                WriteAttribute(writer, "1.2.840.113549.1.9.16.2.47", value => WriteSigningCertificate(value, shape.SigningCertificateHash, hash));
            }
        }

        return writer.Encode();
    }

    private static void WriteSigningCertificate(AsnWriter writer, string? algorithm, byte[] hash)
    {
        using (writer.PushSequence())
        using (writer.PushSequence())
        using (writer.PushSequence())
        {
            if (algorithm is not null)
            {
                WriteAlgorithm(writer, algorithm);
            }

            writer.WriteOctetString(hash);
        }
    }

    private static void WriteAttribute(AsnWriter writer, string oid, Action<AsnWriter> value)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(oid);
            using (writer.PushSetOf())
            {
                value(writer);
            }
        }
    }

    private static byte[] TstInfoOver(byte[] message, Shape shape)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        using (writer.PushSequence())
        {
            writer.WriteInteger(1);
            writer.WriteObjectIdentifier("1.3.6.1.4.1.57264.2");
            using (writer.PushSequence())
            {
                WriteAlgorithm(writer, shape.Imprint);
                writer.WriteOctetString(shape.Imprint is Sha256 or Sha384 or Sha512 ? CryptographicOperations.HashData(HashOf(shape.Imprint), message) : SHA1.HashData(message));
            }

            writer.WriteInteger(42);
            writer.WriteGeneralizedTime(shape.Time ?? SigstoreFixture.IssuedAt.AddMinutes(5), omitFractionalSeconds: true);
        }

        return writer.Encode();
    }

    private static void WriteAlgorithm(AsnWriter writer, string oid)
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(oid);
        }
    }

    private static HashAlgorithmName HashOf(string oid) => oid switch
    {
        Sha384 => HashAlgorithmName.SHA384,
        Sha512 => HashAlgorithmName.SHA512,
        _ => HashAlgorithmName.SHA256,
    };

    public void Dispose()
    {
        Certificate.Dispose();
        root.Dispose();
        signingKey.Dispose();
        rootKey.Dispose();
    }

    /// <summary>How a response is made; the default is one the Sigstore client specification accepts.</summary>
    internal sealed record Shape
    {
        public DateTimeOffset? Time { get; init; }

        public string Digest { get; init; } = Sha256;

        public string Imprint { get; init; } = Sha256;

        public string ContentInfoOid { get; init; } = "1.2.840.113549.1.7.2";

        public string EncapsulatedOid { get; init; } = TstInfo;

        public string ContentTypeOid { get; init; } = TstInfo;

        public byte[]? ContentDigest { get; init; }

        public int SigningCertificateVersion { get; init; } = 2;

        public string? SigningCertificateHash { get; init; }

        public bool WithCertificates { get; init; }

        public bool WithCrls { get; init; }

        public bool WithSignedAttributes { get; init; } = true;

        public byte[] Trailing { get; init; } = [];
    }
}
