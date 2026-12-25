using System.Buffers.Binary;
using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Curl.Extension.Sigstore.UnitTests;

/// <summary>A stand-in certificate transparency log, which signs timestamps written out byte by byte from RFC 6962 sections 3.2 and 3.3.</summary>
internal sealed class CertificateLogFixture : IDisposable
{
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] LogId => SHA256.HashData(key.ExportSubjectPublicKeyInfo());

    public CertificateLogKey Trusted => new(LogId, key.ExportSubjectPublicKeyInfo(), ValidityPeriod.Always);

    /// <summary>Gives the certificate extension holding <paramref name="timestamps" />.</summary>
    public static X509Extension Extension(params byte[][] timestamps) => ExtensionOf(Vector([.. timestamps.SelectMany(Vector)]));

    /// <summary>Gives the certificate extension holding a list's bytes, whatever they are.</summary>
    public static X509Extension ExtensionOf(byte[] list)
    {
        AsnWriter writer = new(AsnEncodingRules.DER);
        writer.WriteOctetString(list);
        return new("1.3.6.1.4.1.11129.2.4.2", writer.Encode(), false);
    }

    /// <summary>Signs a timestamp for a certificate that has no such extension yet.</summary>
    public byte[] Timestamp(X509Certificate2 unlogged, X509Certificate2 issuer, ulong? milliseconds = null)
    {
        var time = new byte[8];
        BinaryPrimitives.WriteUInt64BigEndian(time, milliseconds ?? (ulong)SigstoreFixture.IssuedAt.ToUnixTimeMilliseconds());
        var tbs = new AsnReader(unlogged.RawData, AsnEncodingRules.DER).ReadSequence().ReadEncodedValue().ToArray();
        byte[] signed =
        [
            0, 0, .. time, 0, 1, .. SHA256.HashData(issuer.PublicKey.ExportSubjectPublicKeyInfo()),
            (byte)(tbs.Length >> 16), (byte)(tbs.Length >> 8), (byte)tbs.Length, .. tbs, 0, 2, 0xCA, 0xFE,
        ];
        return [0, .. LogId, .. time, 0, 2, 0xCA, 0xFE, 4, 3, .. Vector(key.SignData(signed, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence))];
    }

    public void Dispose() => key.Dispose();

    private static byte[] Vector(byte[] contents) => [(byte)(contents.Length >> 8), (byte)contents.Length, .. contents];
}
