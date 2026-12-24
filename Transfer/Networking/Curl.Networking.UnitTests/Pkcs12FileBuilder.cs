using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>Writes the parts of a PKCS#12 file (RFC 7292), and the certificates and keys to put in it, for files no tool writes.</summary>
internal static class Pkcs12FileBuilder
{
    /// <summary>The content type of an unencrypted safe.</summary>
    public const string DataOid = "1.2.840.113549.1.7.1";

    private const string EncryptedDataOid = "1.2.840.113549.1.7.6";

    private const string KeyBagOid = "1.2.840.113549.1.12.10.1.1";

    private const string ShroudedKeyBagOid = "1.2.840.113549.1.12.10.1.2";

    private const string CertificateBagOid = "1.2.840.113549.1.12.10.1.3";

    private const string X509CertificateOid = "1.2.840.113549.1.9.22.1";

    /// <summary>Makes a certificate for CN=client, signed by a key that is then lost.</summary>
    public static X509Certificate2 CertificateFor(string keyAlgorithmOid, byte[] publicKey)
    {
        using var issuerKey = RSA.Create(2048);
        var subjectPublicKey = new PublicKey(new Oid(keyAlgorithmOid), null, new AsnEncodedData(publicKey));
        return new CertificateRequest(new X500DistinguishedName("CN=client"), subjectPublicKey, HashAlgorithmName.SHA256).Create(
            new X500DistinguishedName("CN=issuer"),
            X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1),
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(1),
            RandomNumberGenerator.GetBytes(8));
    }

    /// <summary>Encodes an RSA key as a <c>PrivateKeyInfo</c> that names the algorithm without parameters.</summary>
    public static byte[] PrivateKeyInfo(string keyAlgorithmOid, RSA key) =>
        Sequence(Encode(writer => writer.WriteInteger(0)), Sequence(ObjectIdentifier(keyAlgorithmOid)), OctetString(key.ExportRSAPrivateKey()));

    /// <summary>Encodes a bag that holds an unencrypted private key.</summary>
    public static byte[] KeyBag(byte[] privateKeyInfo) => TypedValue(KeyBagOid, privateKeyInfo);

    /// <summary>Encodes a bag that says its key is encrypted by the algorithm, and holds nothing a passphrase would open.</summary>
    public static byte[] UnopenableKeyBag(byte[] algorithm) => TypedValue(ShroudedKeyBagOid, Sequence(algorithm, OctetString(new byte[16])));

    /// <summary>Encodes a bag that holds a certificate.</summary>
    public static byte[] CertificateBag(X509Certificate2 certificate) =>
        TypedValue(CertificateBagOid, TypedValue(X509CertificateOid, OctetString(certificate.RawData)));

    /// <summary>Encodes a safe that holds the bags unencrypted.</summary>
    public static byte[] Safe(params byte[][] bags) => TypedValue(DataOid, OctetString(Sequence(bags)));

    /// <summary>Encodes a safe that says it is encrypted by the algorithm, and holds nothing a passphrase would open.</summary>
    public static byte[] UnopenableSafe(byte[] algorithm) => TypedValue(
        EncryptedDataOid,
        Sequence(
            Encode(writer => writer.WriteInteger(0)),
            Sequence(ObjectIdentifier(DataOid), algorithm, Encode(writer => writer.WriteOctetString(new byte[16], new Asn1Tag(TagClass.ContextSpecific, 0))))));

    /// <summary>Encodes a file without a MAC that holds the safes.</summary>
    public static byte[] FileOf(params byte[][] safes) =>
        Sequence(Encode(writer => writer.WriteInteger(3)), TypedValue(DataOid, OctetString(Sequence(safes))));

    /// <summary>Encodes <c>SEQUENCE { OBJECT IDENTIFIER, [0] EXPLICIT value }</c>: a ContentInfo, a SafeBag and a CertBag alike.</summary>
    public static byte[] TypedValue(string oid, byte[] value) => Encode(writer =>
    {
        using (writer.PushSequence())
        {
            writer.WriteObjectIdentifier(oid);
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
            {
                writer.WriteEncodedValue(value);
            }
        }
    });

    /// <summary>Encodes a sequence of values that are encoded already.</summary>
    public static byte[] Sequence(params byte[][] values) => Encode(writer =>
    {
        using (writer.PushSequence())
        {
            foreach (var value in values)
            {
                writer.WriteEncodedValue(value);
            }
        }
    });

    /// <summary>Encodes an object identifier.</summary>
    public static byte[] ObjectIdentifier(string oid) => Encode(writer => writer.WriteObjectIdentifier(oid));

    /// <summary>Encodes an octet string.</summary>
    public static byte[] OctetString(byte[] contents) => Encode(writer => writer.WriteOctetString(contents));

    /// <summary>Encodes what the action writes.</summary>
    public static byte[] Encode(Action<AsnWriter> write)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        write(writer);
        return writer.Encode();
    }
}
