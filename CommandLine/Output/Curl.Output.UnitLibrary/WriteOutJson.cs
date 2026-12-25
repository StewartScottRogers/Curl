using System.Globalization;
using System.Text;

namespace Curl.Output;

/// <summary>
/// The hand-written JSON <c>%{json}</c> and <c>%{header_json}</c> print, as curl 8.21.0's
/// <c>tool_writeout_json.c</c> writes it. Measured on 2026-09-27 against curl 8.21.0 (mingw,
/// Schannel); the commands are in BL-227's Notes. See ADR-0063.
/// </summary>
internal static class WriteOutJson
{
    /// <summary>The characters curl writes as a backslash and one more character.</summary>
    private static readonly Dictionary<char, string> ShortEscapes = new()
    {
        ['"'] = "\\\"",
        ['\\'] = "\\\\",
        ['\b'] = "\\b",
        ['\f'] = "\\f",
        ['\n'] = "\\n",
        ['\r'] = "\\r",
        ['\t'] = "\\t",
    };

    /// <summary>
    /// Quotes <paramref name="text"/> as curl's <c>jsonquoted</c> does: <c>"</c> and <c>\</c>
    /// escaped with a backslash, backspace, form feed, line feed, carriage return and tab as
    /// <c>\b</c>, <c>\f</c>, <c>\n</c>, <c>\r</c> and <c>\t</c>, any other character below
    /// U+0020 as <c>\u</c> and four lower-case hex digits, and everything else as it is.
    /// </summary>
    /// <param name="text">The text to quote.</param>
    /// <returns>The text between double quotes.</returns>
    public static string Quote(string text)
    {
        StringBuilder quoted = new(text.Length + 2);
        quoted.Append('"');
        foreach (char character in text)
        {
            AppendEscaped(quoted, character);
        }

        return quoted.Append('"').ToString();
    }

    /// <summary>
    /// Quotes <paramref name="bytesAsText"/>, each character of which holds one received byte (Latin-1),
    /// as curl 8.24.0's <c>jsonescape</c> does: a valid UTF-8 sequence stays as received, and a
    /// byte from 0x80 that starts none is written as <c>\u00</c> and two lower-case hex digits.
    /// Other characters are escaped as <see cref="Quote(string)"/> does.
    /// </summary>
    /// <param name="bytesAsText">The received bytes, one per character.</param>
    /// <returns>The text between double quotes.</returns>
    public static string QuoteBytes(string bytesAsText)
    {
        StringBuilder quoted = new(bytesAsText.Length + 2);
        quoted.Append('"');
        int index = 0;
        while (index < bytesAsText.Length)
        {
            int sequenceLength = bytesAsText[index] >= 0x80 ? Utf8SequenceLength(bytesAsText, index) : 0;
            if (sequenceLength > 0)
            {
                quoted.Append(bytesAsText, index, sequenceLength);
                index += sequenceLength;
                continue;
            }

            char current = bytesAsText[index];
            if (current is >= '\u0080' and <= '\u00FF')
            {
                quoted.Append("\\u").Append(((int)current).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                AppendEscaped(quoted, current);
            }

            index++;
        }

        return quoted.Append('"').ToString();
    }

    /// <summary>
    /// The length of the valid UTF-8 sequence that starts at <paramref name="start"/>, or 0, as
    /// curl's <c>utf8len</c>: no overlong forms, no surrogates, nothing above U+10FFFF.
    /// </summary>
    private static int Utf8SequenceLength(string bytesAsText, int start)
    {
        int lead = bytesAsText[start];
        int length = Utf8SequenceLengthForLeadByte(lead);
        if (length == 0 || bytesAsText.Length - start < length)
        {
            return 0;
        }

        int second = bytesAsText[start + 1];
        if (second < Utf8SecondByteLowest(lead) || second > Utf8SecondByteHighest(lead))
        {
            return 0;
        }

        return AreContinuationBytes(bytesAsText, start + 2, length - 2) ? length : 0;
    }

    private static int Utf8SequenceLengthForLeadByte(int lead)
    {
        return lead switch
        {
            >= 0xC2 and <= 0xDF => 2,
            >= 0xE0 and <= 0xEF => 3,
            >= 0xF0 and <= 0xF4 => 4,
            _ => 0,
        };
    }

    /// <summary>The lowest allowed second byte: 0xE0 and 0xF0 allow no overlong form.</summary>
    private static int Utf8SecondByteLowest(int lead)
    {
        return lead switch
        {
            0xE0 => 0xA0,
            0xF0 => 0x90,
            _ => 0x80,
        };
    }

    /// <summary>The highest allowed second byte: 0xED allows no surrogate, 0xF4 nothing above U+10FFFF.</summary>
    private static int Utf8SecondByteHighest(int lead)
    {
        return lead switch
        {
            0xED => 0x9F,
            0xF4 => 0x8F,
            _ => 0xBF,
        };
    }
    private static bool AreContinuationBytes(string bytesAsText, int start, int count)
    {
        for (int offset = 0; offset < count; offset++)
        {
            if ((bytesAsText[start + offset] & 0xC0) != 0x80)
            {
                return false;
            }
        }

        return true;
    }
    /// <summary>
    /// The object <c>%{header_json}</c> prints: one member per header name, lower-cased, in
    /// the order the name first appeared, holding every value of that name in order, trimmed
    /// of spaces and tabs; members separated by a comma and a line feed, and a line feed
    /// before the closing brace, so no headers print <c>{</c>, a line feed and <c>}</c>.
    /// </summary>
    /// <param name="headers">The response headers in the order received.</param>
    /// <param name="valueWhitespace">The characters trimmed from both ends of each value.</param>
    /// <returns>The JSON object.</returns>
    public static string FormatHeaders(IReadOnlyList<KeyValuePair<string, string>> headers, char[] valueWhitespace)
    {
        List<(string Name, List<string> Values)> members = [];
        Dictionary<string, List<string>> valuesByName = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> header in headers)
        {
            string name = LowerAsciiLetters(header.Key);
            if (!valuesByName.TryGetValue(name, out List<string>? values))
            {
                values = [];
                valuesByName.Add(name, values);
                members.Add((name, values));
            }

            values.Add(QuoteBytes(header.Value.Trim(valueWhitespace)));
        }

        IEnumerable<string> formatted = members.Select(member => $"{QuoteBytes(member.Name)}:[{string.Join(',', member.Values)}]");
        return "{" + string.Join(",\n", formatted) + "\n}";
    }

    /// <summary>
    /// Lowers only the ASCII letters of a header name, as curl's <c>Curl_strntolower</c>
    /// does: a byte from 0x80, held as one Latin-1 character, stays as it is.
    /// </summary>
    private static string LowerAsciiLetters(string name)
    {
        return string.Create(name.Length, name, static (lowered, text) =>
        {
            for (int index = 0; index < text.Length; index++)
            {
                lowered[index] = char.IsAsciiLetterUpper(text[index]) ? (char)(text[index] | 0x20) : text[index];
            }
        });
    }

    private static void AppendEscaped(StringBuilder quoted, char character)
    {
        if (ShortEscapes.TryGetValue(character, out string? shortEscape))
        {
            quoted.Append(shortEscape);
        }
        else if (character < ' ')
        {
            quoted.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
        }
        else
        {
            quoted.Append(character);
        }
    }
}
