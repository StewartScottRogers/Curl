using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Cryptography;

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

        // An RSA key's parameters are NULL (RFC 3279 section 2.3.1); off Windows .NET finds the key of a certificate by the whole public key field.
        var parameters = keyAlgorithmOid == "1.2.840.113549.1.1.1" ? new AsnEncodedData([0x05, 0x00]) : null;
        var subjectPublicKey = new PublicKey(new Oid(keyAlgorithmOid), parameters, new AsnEncodedData(publicKey));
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

    /// <summary>Encodes a bag that holds an unencrypted private key with the attribute <c>openssl pkcs12 -LMK</c> writes, the local machine key set.</summary>
    public static byte[] LocalMachineKeyBag(byte[] privateKeyInfo) => Sequence(
        ObjectIdentifier(KeyBagOid),
        Encode(writer =>
        {
            using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0, isConstructed: true)))
            {
                writer.WriteEncodedValue(privateKeyInfo);
            }
        }),
        Encode(writer =>
        {
            using (writer.PushSetOf())
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.3.6.1.4.1.311.17.2");
                using (writer.PushSetOf())
                {
                }
            }
        }));

    /// <summary>Gives a bag the <c>localKeyID</c> attribute that pairs a key with a certificate.</summary>
    public static byte[] WithLocalKeyId(byte[] bag)
    {
        var values = new AsnReader(bag, AsnEncodingRules.BER).ReadSequence();
        return Sequence(values.ReadEncodedValue().ToArray(), values.ReadEncodedValue().ToArray(), Encode(writer =>
        {
            using (writer.PushSetOf())
            using (writer.PushSequence())
            {
                writer.WriteObjectIdentifier("1.2.840.113549.1.9.21");
                using (writer.PushSetOf())
                {
                    writer.WriteOctetString([1, 2, 3, 4]);
                }
            }
        }));
    }

    /// <summary>Encodes a bag that says its key is encrypted by the algorithm, and holds nothing a passphrase would open.</summary>
    public static byte[] UnopenableKeyBag(byte[] algorithm) => EncryptedKeyBag(algorithm, new byte[16]);

    /// <summary>Encodes a bag that holds a private key encrypted by the algorithm.</summary>
    public static byte[] EncryptedKeyBag(byte[] algorithm, byte[] encryptedKey) => TypedValue(ShroudedKeyBagOid, Sequence(algorithm, OctetString(encryptedKey)));

    /// <summary>Encodes a bag that holds a certificate.</summary>
    public static byte[] CertificateBag(X509Certificate2 certificate) =>
        TypedValue(CertificateBagOid, TypedValue(X509CertificateOid, OctetString(certificate.RawData)));

    /// <summary>Encodes a safe that holds the bags unencrypted.</summary>
    public static byte[] Safe(params byte[][] bags) => TypedValue(DataOid, OctetString(Sequence(bags)));

    /// <summary>Encodes a safe that says it is encrypted by the algorithm, and holds nothing a passphrase would open.</summary>
    public static byte[] UnopenableSafe(byte[] algorithm) => EncryptedSafe(algorithm, new byte[16]);

    /// <summary>Encodes a safe whose bags are encrypted by the algorithm.</summary>
    public static byte[] EncryptedSafe(byte[] algorithm, byte[] encryptedBags) => TypedValue(
        EncryptedDataOid,
        Sequence(
            Encode(writer => writer.WriteInteger(0)),
            Sequence(ObjectIdentifier(DataOid), algorithm, Encode(writer => writer.WriteOctetString(encryptedBags, new Asn1Tag(TagClass.ContextSpecific, 0))))));

    /// <summary>Encodes a file without a MAC that holds the safes.</summary>
    public static byte[] FileOf(params byte[][] safes) =>
        Sequence(Encode(writer => writer.WriteInteger(3)), TypedValue(DataOid, OctetString(Sequence(safes))));

    /// <summary>Encodes a file that holds the safes and an HMAC-SHA-1 over them, its key derived with one iteration for the purpose 3 (RFC 7292 appendix B).</summary>
    public static byte[] WithMac(string passphrase, params byte[][] safes) => WithMac(passphrase, 1, safes);

    /// <summary>Encodes a file that holds the safes and an HMAC-SHA-1 over them, its key derived with the iterations.</summary>
    public static byte[] WithMac(string passphrase, int iterations, params byte[][] safes) => WithMac(passphrase, iterations, HashAlgorithmName.SHA1, safes);

    /// <summary>Encodes a file that holds the safes and an HMAC over them of SHA-1 or SHA-256, its key derived as RFC 7292 appendix B says.</summary>
    public static byte[] WithMac(string passphrase, int iterations, HashAlgorithmName hash, params byte[][] safes)
    {
        byte[] salt = [8, 7, 6, 5, 4, 3, 2, 1];
        var authenticatedSafe = Sequence(safes);
        var key = CryptographicOperations.HashData(hash, []);
        Pkcs12KeyDerivation.Derive(hash, passphrase, salt, iterations, Pkcs12KeyDerivation.MacKey, key);
        byte[] macData =
        [
            .. Sequence(Sequence(ObjectIdentifier(hash == HashAlgorithmName.SHA1 ? "1.3.14.3.2.26" : "2.16.840.1.101.3.4.2.1"), Encode(writer => writer.WriteNull())), OctetString(CryptographicOperations.HmacData(hash, key, authenticatedSafe))),
            .. OctetString(salt),
            .. iterations == 1 ? [] : Encode(writer => writer.WriteInteger(iterations)),
        ];
        return Sequence(
            Encode(writer => writer.WriteInteger(3)),
            TypedValue(DataOid, OctetString(authenticatedSafe)),
            Encode(writer =>
            {
                using (writer.PushSequence())
                {
                    AsnReader values = new(macData, AsnEncodingRules.BER);
                    while (values.HasData)
                    {
                        writer.WriteEncodedValue(values.ReadEncodedValue().Span);
                    }
                }
            }));
    }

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
