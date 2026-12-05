namespace Curl.Conformance.UnitProgram.ToolParsers;

/// <summary>
/// The part of curl 8.23.0's <c>lib/curlx/strparse.c</c> that <c>unit1664</c> checks, as a C# reader of a
/// string: <c>curlx_str_word</c>, <c>curlx_str_until</c>, <c>curlx_str_quotedword</c>, <c>curlx_str_single</c>,
/// <c>curlx_str_singlespace</c>, <c>curlx_str_number</c>, <c>curlx_str_hex</c>, <c>curlx_str_octal</c> and
/// <c>curlx_str_newline</c>. A function takes the text and a position, answers one of the <c>STRE_*</c>
/// codes, and moves the position only when it answers <see cref="Ok"/>, as the C function moves the line pointer.
/// The end of the text reads as the C string's NUL byte.
/// </summary>
public static class CurlxStrParse
{
    /// <summary><c>STRE_OK</c>.</summary>
    public const int Ok = 0;

    /// <summary><c>STRE_BIG</c>: the word is longer than the maximum.</summary>
    public const int Big = 1;

    /// <summary><c>STRE_SHORT</c>: the word has no bytes.</summary>
    public const int Short = 2;

    /// <summary><c>STRE_BEGQUOTE</c>: no quote opens the word.</summary>
    public const int BeginQuote = 3;

    /// <summary><c>STRE_ENDQUOTE</c>: no quote closes the word.</summary>
    public const int EndQuote = 4;

    /// <summary><c>STRE_BYTE</c>: the byte is not the one asked for.</summary>
    public const int Byte = 5;

    /// <summary><c>STRE_NEWLINE</c>: the byte is no carriage return or line feed.</summary>
    public const int Newline = 6;

    /// <summary><c>STRE_OVERFLOW</c>: the number is larger than the maximum.</summary>
    public const int Overflow = 7;

    /// <summary><c>STRE_NO_NUM</c>: no digit starts the text.</summary>
    public const int NoNumber = 8;

    /// <summary><c>curlx_str_word</c>: a word up to the first space or the end, at least one byte and at most <paramref name="max"/>.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the word when it is read.</param>
    /// <param name="max">The longest word accepted.</param>
    /// <param name="word">The word, empty unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int Word(string line, ref int position, long max, out string word) => Until(line, ref position, max, ' ', out word);

    /// <summary><c>curlx_str_until</c>: a word up to the first <paramref name="delimiter"/> or the end, at least one byte and at most <paramref name="max"/>.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the word when it is read.</param>
    /// <param name="max">The longest word accepted.</param>
    /// <param name="delimiter">The byte that ends the word.</param>
    /// <param name="word">The word, empty unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int Until(string line, ref int position, long max, char delimiter, out string word)
    {
        ArgumentNullException.ThrowIfNull(line);
        word = string.Empty;
        int end = position;
        long length = 0;
        while (At(line, end) != '\0' && At(line, end) != delimiter)
        {
            end++;
            if (++length > max)
            {
                return Big;
            }
        }

        if (length == 0)
        {
            return Short;
        }

        word = line.Substring(position, (int)length);
        position = end;
        return Ok;
    }

    /// <summary><c>curlx_str_quotedword</c>: a word between double quotes, where a backslash escapes the byte after it and both count.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the closing quote when the word is read.</param>
    /// <param name="max">The longest word accepted, counting each backslash.</param>
    /// <param name="word">The word between the quotes, backslashes kept, empty unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int QuotedWord(string line, ref int position, long max, out string word)
    {
        ArgumentNullException.ThrowIfNull(line);
        word = string.Empty;
        int end = position;
        long length = 0;
        if (At(line, end) != '"')
        {
            return BeginQuote;
        }

        end++;
        if (!TryScanQuoted(line, ref end, max, out length))
        {
            return Big;
        }

        if (At(line, end) != '"')
        {
            return EndQuote;
        }

        word = line.Substring(position + 1, (int)length);
        position = end + 1;
        return Ok;
    }

    /// <summary>The C loop of <c>curlx_str_quotedword</c> that runs to the closing quote or the end, counting a backslash and the byte it escapes as two.</summary>
    private static bool TryScanQuoted(string line, ref int end, long max, out long length)
    {
        length = 0;
        while (At(line, end) != '\0' && At(line, end) != '"')
        {
            int step = At(line, end) == '\\' && At(line, end + 1) != '\0' ? 2 : 1;
            end += step;
            length += step;
            if (length > max)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary><c>curlx_str_single</c>: moves over one <paramref name="expected"/> byte.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved one byte on when it is read.</param>
    /// <param name="expected">The byte.</param>
    /// <returns><see cref="Ok"/> or <see cref="Byte"/>.</returns>
    public static int Single(string line, ref int position, char expected)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (At(line, position) != expected)
        {
            return Byte;
        }

        position++;
        return Ok;
    }

    /// <summary><c>curlx_str_singlespace</c>: moves over one space.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved one byte on when it is read.</param>
    /// <returns><see cref="Ok"/> or <see cref="Byte"/>.</returns>
    public static int SingleSpace(string line, ref int position) => Single(line, ref position, ' ');

    /// <summary><c>curlx_str_newline</c>: moves over one carriage return or line feed.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved one byte on when it is read.</param>
    /// <returns><see cref="Ok"/> or <see cref="Newline"/>.</returns>
    public static int NewlineByte(string line, ref int position)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (At(line, position) is '\n' or '\r')
        {
            position++;
            return Ok;
        }

        return Newline;
    }

    /// <summary><c>curlx_str_number</c>: an unsigned decimal number, leading zeros allowed, no sign or blank, at most <paramref name="max"/>.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the digits when the number is read.</param>
    /// <param name="max">The largest number accepted.</param>
    /// <param name="number">The number, 0 unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int Number(string line, ref int position, long max, out long number) => ReadNumber(line, ref position, max, 10, out number);

    /// <summary><c>curlx_str_hex</c>: an unsigned hexadecimal number, any case, no <c>0x</c>, at most <paramref name="max"/>.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the digits when the number is read.</param>
    /// <param name="max">The largest number accepted.</param>
    /// <param name="number">The number, 0 unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int Hex(string line, ref int position, long max, out long number) => ReadNumber(line, ref position, max, 16, out number);

    /// <summary><c>curlx_str_octal</c>: an unsigned octal number, no leading <c>0</c> needed, at most <paramref name="max"/>.</summary>
    /// <param name="line">The text.</param>
    /// <param name="position">Where to read from; moved past the digits when the number is read.</param>
    /// <param name="max">The largest number accepted.</param>
    /// <param name="number">The number, 0 unless it is read.</param>
    /// <returns>A <c>STRE_*</c> code.</returns>
    public static int Octal(string line, ref int position, long max, out long number) => ReadNumber(line, ref position, max, 8, out number);

    /// <summary>The C <c>str_num_base</c>, the base 8, 10 or 16.</summary>
    private static int ReadNumber(string line, ref int position, long max, int numberBase, out long number)
    {
        ArgumentNullException.ThrowIfNull(line);
        number = 0;
        char largestDigit = numberBase == 10 ? '9' : numberBase == 16 ? 'f' : '7';
        int end = position;
        long value = 0;
        if (!IsDigit(At(line, end), largestDigit))
        {
            return NoNumber;
        }

        int overflow = max < numberBase
            ? ReadLowMaximum(line, ref end, max, numberBase, largestDigit, ref value)
            : ReadDigits(line, ref end, max, numberBase, largestDigit, ref value);
        if (overflow == Overflow)
        {
            return Overflow;
        }

        number = value;
        position = end;
        return Ok;
    }

    /// <summary>The C branch for a maximum below the base, where each digit is checked against the maximum itself.</summary>
    private static int ReadLowMaximum(string line, ref int end, long max, int numberBase, char largestDigit, ref long value)
    {
        do
        {
            value = (value * numberBase) + DigitValue(At(line, end++));
            if (value > max)
            {
                return Overflow;
            }
        }
        while (IsDigit(At(line, end), largestDigit));

        return Ok;
    }

    /// <summary>The C branch for a maximum of at least the base, which tests for overflow only once the value passes a cutoff.</summary>
    private static int ReadDigits(string line, ref int end, long max, int numberBase, char largestDigit, ref long value)
    {
        long cutoff = (max - (numberBase - 1)) / numberBase;
        while (IsDigit(At(line, end), largestDigit))
        {
            int digit = DigitValue(At(line, end++));
            if (value > cutoff && value > ((max - digit) / numberBase))
            {
                return Overflow;
            }

            value = (value * numberBase) + digit;
        }

        return Ok;
    }

    /// <summary>The C <c>valid_digit</c>: a digit from <c>0</c> to <paramref name="largestDigit"/> that is a hexadecimal digit.</summary>
    private static bool IsDigit(char digit, char largestDigit) => digit >= '0' && digit <= largestDigit && DigitValue(digit) >= 0;

    /// <summary>The value of a hexadecimal digit, or -1 for any other byte.</summary>
    private static int DigitValue(char digit)
    {
        int index = "0123456789abcdefABCDEF".IndexOf(digit, StringComparison.Ordinal);
        return index < 16 ? index : index - 6;
    }

    /// <summary>The byte at <paramref name="index"/>, or NUL past the end as a C string does.</summary>
    private static char At(string line, int index) => index < line.Length ? line[index] : '\0';
}
