using System.Globalization;
using System.Text;

namespace Curl.Conformance.Extended.Syslog;

/// <summary>Takes a stream's octet-counted frames apart (RFC 6587 section 3.4.1, which RFC 5425 section 4.3 shares).</summary>
public static class SyslogReferenceOctetCounting
{
    /// <summary>Gives the message of each <c>MSG-LEN SP SYSLOG-MSG</c> frame.</summary>
    /// <param name="stream">The whole stream's octets.</param>
    /// <returns>The messages, in order.</returns>
    /// <exception cref="FormatException">A length is not a positive number without a leading zero, or a message is cut short.</exception>
    public static IReadOnlyList<byte[]> Split(ReadOnlySpan<byte> stream)
    {
        List<byte[]> messages = [];
        while (!stream.IsEmpty)
        {
            int space = stream.IndexOf((byte)' ');
            int length = LengthOf(stream[..Math.Max(space, 0)]);
            stream = stream[(space + 1)..];
            if (length > stream.Length)
            {
                throw new FormatException("A frame ends before its MSG-LEN octets.");
            }

            messages.Add(stream[..length].ToArray());
            stream = stream[length..];
        }

        return messages;
    }

    private static int LengthOf(ReadOnlySpan<byte> digits) =>
        !digits.IsEmpty && digits[0] != (byte)'0' && int.TryParse(Encoding.Latin1.GetString(digits), NumberStyles.None, CultureInfo.InvariantCulture, out int length)
            ? length
            : throw new FormatException("A frame does not begin with MSG-LEN and a space.");
}
