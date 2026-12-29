using System.Formats.Asn1;
using System.Numerics;

namespace Curl.Networking;

/// <summary>
/// Writes a DSA key's private value as Windows' PKCS#12 import reads it: the sign byte and then exactly as many octets as q has.
/// That import takes the octets of a shorter INTEGER from their first one, without aligning them on the right, so a value with a
/// leading zero byte (about one key in 256) is refused with <c>NTE_INVALID_PARAMETER</c> or becomes another key, whose signatures
/// do not verify (measured, BL-7573). OpenSSL reads the minimal INTEGER, so nothing is changed off Windows.
/// </summary>
internal static class Pkcs12DsaPrivateValue
{
    private const string DsaOid = "1.2.840.10040.4.1";

    /// <summary>The <c>PrivateKeyInfo</c> with its private value widened, when it is a DSA key read by Windows; else the bytes unchanged.</summary>
    /// <param name="privateKeyInfo">The PKCS #8 <c>PrivateKeyInfo</c>.</param>
    /// <param name="isReadByWindows">Whether Windows imports it.</param>
    /// <returns>The key to import. It holds a private value in the clear, so the caller zeroes it.</returns>
    public static byte[] Widened(byte[] privateKeyInfo, bool isReadByWindows)
    {
        try
        {
            return isReadByWindows ? WidenedDsa(privateKeyInfo) : privateKeyInfo;
        }
        catch (AsnContentException)
        {
            return privateKeyInfo;
        }
    }

    // PrivateKeyInfo ::= SEQUENCE { version, SEQUENCE { id-dsa, SEQUENCE { p, q, g } }, OCTET STRING { INTEGER x }, ... }.
    private static byte[] WidenedDsa(byte[] privateKeyInfo)
    {
        var info = new AsnReader(privateKeyInfo, AsnEncodingRules.BER).ReadSequence();
        var version = info.ReadEncodedValue();
        var encodedAlgorithm = info.PeekEncodedValue();
        var algorithm = info.ReadSequence();
        if (algorithm.ReadObjectIdentifier() != DsaOid)
        {
            return privateKeyInfo;
        }

        var parameters = algorithm.ReadSequence();
        parameters.ReadInteger();
        var width = parameters.ReadInteger().GetByteCount(isUnsigned: true);
        var value = new AsnReader(info.ReadOctetString(), AsnEncodingRules.BER).ReadInteger();
        return value.Sign > 0 && value.GetByteCount(isUnsigned: true) <= width
            ? Encode(version, encodedAlgorithm, value, width, info)
            : privateKeyInfo;
    }

    private static byte[] Encode(ReadOnlyMemory<byte> version, ReadOnlyMemory<byte> algorithm, BigInteger value, int width, AsnReader rest)
    {
        // AsnWriter writes only the minimal INTEGER, so this one is encoded here: tag 2, length, zeros, value.
        var bytes = value.ToByteArray(isUnsigned: true, isBigEndian: true);
        var integer = new byte[width + 3];
        integer[0] = 0x02;
        integer[1] = (byte)(width + 1);
        bytes.CopyTo(integer, integer.Length - bytes.Length);
        AsnWriter writer = new(AsnEncodingRules.BER);
        using (writer.PushSequence())
        {
            writer.WriteEncodedValue(version.Span);
            writer.WriteEncodedValue(algorithm.Span);
            writer.WriteOctetString(integer);
            while (rest.HasData)
            {
                writer.WriteEncodedValue(rest.ReadEncodedValue().Span);
            }
        }

        Array.Clear(bytes);
        Array.Clear(integer);
        return writer.Encode();
    }
}
