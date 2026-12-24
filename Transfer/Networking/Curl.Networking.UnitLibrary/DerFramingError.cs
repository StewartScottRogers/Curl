namespace Curl.Networking;

/// <summary>
/// Names OpenSSL's error for a DER SEQUENCE, a certificate or a stapled OCSP response, whose tags and lengths do not fit together, in the
/// order OpenSSL meets them (measured with curl 8.24.0 on OpenSSL 4.1.1, ADR-1735 and ADR-1895). A fault in what a well-framed element means is not judged here.
/// </summary>
internal static class DerFramingError
{
    private const byte SequenceTag = 0x30;

    private const byte ConstructedBit = 0x20;

    private const byte LongFormLength = 0x80;

    private const int MaximumLengthOctets = 4;

    private static ReadOnlySpan<byte> EndOfContents => [0, 0];

    // Deeper than any certificate or OCSP response nests; bounds the recursion over a hostile file.
    private const int MaximumDepth = 32;

    /// <summary>Checks the framing of the SEQUENCE at the start of some bytes.</summary>
    /// <param name="contents">The bytes, not empty.</param>
    /// <param name="length">How many of them the SEQUENCE takes, when there is no error.</param>
    /// <returns>The OpenSSL error string, or <see langword="null" /> when every length fits.</returns>
    internal static string? Of(ReadOnlySpan<byte> contents, out int length)
    {
        var error = ReadElement(contents, out var headerLength, out length);
        if (error is not null)
        {
            return error;
        }

        if (contents[0] != SequenceTag)
        {
            return TlsFailureMessages.OpenSslWrongTag;
        }

        return length == headerLength ? TlsFailureMessages.OpenSslFieldMissing : OfElements(contents[headerLength..length], 1);
    }

    private static string? OfElements(ReadOnlySpan<byte> elements, int depth)
    {
        while (!elements.IsEmpty)
        {
            var error = OfFirstElement(elements, depth, out var length);
            if (error is not null)
            {
                return error;
            }

            elements = elements[length..];
        }

        return null;
    }

    private static string? OfFirstElement(ReadOnlySpan<byte> elements, int depth, out int length)
    {
        length = 0;
        if (elements.StartsWith(EndOfContents))
        {
            return TlsFailureMessages.OpenSslUnexpectedEndOfContents;
        }

        var error = ReadElement(elements, out var headerLength, out length);
        var isLeaf = (elements[0] & ConstructedBit) == 0 || depth == MaximumDepth;
        return error is not null || isLeaf ? error : OfElements(elements[headerLength..length], depth + 1);
    }

    // The length of an element's header and of the whole element, or the error for one that is cut short.
    private static string? ReadElement(ReadOnlySpan<byte> bytes, out int headerLength, out int length)
    {
        length = 0;
        var lengthOctets = LengthOctetsAfterTheFirst(bytes);
        headerLength = 2 + lengthOctets;
        if (lengthOctets < 0 || bytes.Length < headerLength)
        {
            return TlsFailureMessages.OpenSslHeaderTooLong;
        }

        long valueLength = lengthOctets == 0 ? bytes[1] : 0;
        foreach (var octet in bytes[2..headerLength])
        {
            valueLength = (valueLength << 8) | octet;
        }

        if (valueLength > bytes.Length - headerLength)
        {
            return TlsFailureMessages.OpenSslTooLong;
        }

        length = headerLength + (int)valueLength;
        return null;
    }

    // How many octets after the first length octet hold the length, or -1 for a length OpenSSL does not read.
    private static int LengthOctetsAfterTheFirst(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 2)
        {
            return -1;
        }

        var octets = bytes[1] - LongFormLength;
        return octets switch
        {
            < 0 => 0,
            0 or > MaximumLengthOctets => -1,
            _ => octets,
        };
    }
}
