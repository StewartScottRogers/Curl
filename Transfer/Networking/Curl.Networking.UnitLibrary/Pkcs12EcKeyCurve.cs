using System.Formats.Asn1;
using System.Globalization;
using System.Numerics;

namespace Curl.Networking;

/// <summary>
/// Names the curve of a PKCS#12 file's EC private key that spells the curve's parameters out. On Linux the base class library hands
/// OpenSSL such a key as it is, which TLS does not sign with, so no certificate is sent, where curl 8.24.0 sends it (BL-7377).
/// </summary>
internal static class Pkcs12EcKeyCurve
{
    private const string EcPublicKeyOid = "1.2.840.10045.2.1";

    // Each curve's order, which is its own. These are the curves curl sends a certificate of; of secp256k1 it sends none.
    private static readonly Dictionary<BigInteger, string> NamedCurveByOrder = new()
    {
        [Order("00FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551")] = "1.2.840.10045.3.1.7",
        [Order("00FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFC7634D81F4372DDF581A0DB248B0A77AECEC196ACCC52973")] = "1.3.132.0.34",
        [Order("01FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFA51868783BF2F966B7FCC0148F709A5D03BB5C9B8899C47AEBB6FB71E91386409")] = "1.3.132.0.35",
    };

    /// <summary>
    /// The <c>PrivateKeyInfo</c> with its curve named, when it is an EC key that spells out one of those curves; else the bytes
    /// unchanged.
    /// </summary>
    public static byte[] Named(byte[] privateKeyInfo)
    {
        try
        {
            // PrivateKeyInfo ::= SEQUENCE { version, SEQUENCE { id-ecPublicKey, parameters }, privateKey OCTET STRING, ... }
            var info = new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadSequence();
            info.ReadInteger();
            var algorithm = info.ReadSequence();
            return algorithm.ReadObjectIdentifier() == EcPublicKeyOid && NameOf(algorithm) is { } curve
                ? Encode(curve, info.ReadOctetString())
                : privateKeyInfo;
        }
        catch (AsnContentException)
        {
            return privateKeyInfo;
        }
    }

    /// <summary>Gives the order of a named curve's group.</summary>
    /// <param name="curveOid">The curve's object identifier.</param>
    /// <returns>The order, or <see langword="null" /> for a curve other than P-256, P-384 and P-521.</returns>
    internal static BigInteger? OrderOf(string? curveOid)
    {
        foreach (var (order, curve) in NamedCurveByOrder)
        {
            if (curve == curveOid)
            {
                return order;
            }
        }

        return null;
    }

    private static BigInteger Order(string hex) => BigInteger.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // SpecifiedECDomain ::= SEQUENCE { version, fieldID, curve, base, order, ... } (SEC 1 appendix C.2). Null for a curve
    // already named, or spelled out and not among those above.
    private static string? NameOf(AsnReader parameters)
    {
        if (parameters.PeekTag() != Asn1Tag.Sequence)
        {
            return null;
        }

        var domain = parameters.ReadSequence();
        domain.ReadInteger();
        domain.ReadSequence();
        domain.ReadSequence();
        domain.ReadOctetString();
        return NamedCurveByOrder.GetValueOrDefault(domain.ReadInteger());
    }

    private static byte[] Encode(string curve, byte[] ecPrivateKey)
    {
        AsnWriter info = new(AsnEncodingRules.DER);
        using (info.PushSequence())
        {
            info.WriteInteger(0);
            using (info.PushSequence())
            {
                info.WriteObjectIdentifier(EcPublicKeyOid);
                info.WriteObjectIdentifier(curve);
            }

            info.WriteOctetString(ecPrivateKey);
        }

        return info.Encode();
    }
}
