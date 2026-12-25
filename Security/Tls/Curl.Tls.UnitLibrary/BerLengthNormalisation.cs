using System.Formats.Asn1;
using System.Numerics;

namespace Curl.Tls;

/// <summary>
/// Writes a BER value again with every length as DER writes it: definite, and in the fewest octets (X.690 section 10.1). Tags and the
/// contents of primitive values stay as they are, and a string sent in parts stays in parts, which a DER reader then refuses.
/// </summary>
internal static class BerLengthNormalisation
{
    // OpenSSL's own limit on nested values; an OCSP response needs about ten.
    private const int DeepestNesting = 30;

    private const byte LongForm = 0x80;

    /// <summary>Normalises the lengths of one value and of all the values in it.</summary>
    /// <param name="value">The BER value, and nothing after it.</param>
    /// <returns>The value with DER lengths; a copy of <paramref name="value" /> when it had them already.</returns>
    /// <exception cref="AsnContentException">The value is malformed, or nested too deeply.</exception>
    public static byte[] Normalise(ReadOnlyMemory<byte> value)
    {
        List<byte> written = new(value.Length);
        Append(value, written, nesting: 1);
        return [.. written];
    }

    private static void Append(ReadOnlyMemory<byte> value, List<byte> written, int nesting)
    {
        if (nesting > DeepestNesting)
        {
            throw new AsnContentException("The BER value is nested too deeply.");
        }

        AsnReader reader = new(value, AsnEncodingRules.BER);
        Asn1Tag tag = reader.PeekTag();
        ReadOnlyMemory<byte> contents = reader.PeekContentBytes();
        if (tag.IsConstructed)
        {
            contents = NormaliseEach(contents, nesting + 1);
        }

        written.AddRange(value.Span[..tag.CalculateEncodedSize()]);
        AppendLength(contents.Length, written);
        written.AddRange(contents.Span);
    }

    private static byte[] NormaliseEach(ReadOnlyMemory<byte> values, int nesting)
    {
        List<byte> written = new(values.Length);
        AsnReader reader = new(values, AsnEncodingRules.BER);
        while (reader.HasData)
        {
            Append(reader.ReadEncodedValue(), written, nesting);
        }

        return [.. written];
    }

    private static void AppendLength(int length, List<byte> written)
    {
        if (length < LongForm)
        {
            written.Add((byte)length);
            return;
        }

        int octets = (BitOperations.Log2((uint)length) / 8) + 1;
        written.Add((byte)(LongForm | octets));
        for (int octet = octets - 1; octet >= 0; octet--)
        {
            written.Add((byte)(length >> (8 * octet)));
        }
    }
}
