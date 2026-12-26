using System.Globalization;

namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>
/// What RFC 5424 section 6.2.3 allows as TIMESTAMP: NILVALUE, or a date that exists, <c>T</c>, a time with no leap
/// second and at most six digits of a second's fraction, then <c>Z</c> or a numeric offset.
/// </summary>
internal static class SyslogTimestamp
{
    // In a shape, 9 stands for any digit and every other character for itself.
    private const string DateAndTimeShape = "9999-99-99T99:99:99";
    private const string OffsetShape = "99:99";
    private const int MaximumFractionDigits = 6;

    /// <summary>Says whether <paramref name="value" /> is a TIMESTAMP.</summary>
    public static bool IsValid(string value) => value == SyslogSyntax.Nil || IsDateTimeAndOffset(value);

    private static bool IsDateTimeAndOffset(string value) =>
        value.Length > DateAndTimeShape.Length
        && IsDateAndTime(value.AsSpan(0, DateAndTimeShape.Length))
        && IsFractionAndOffset(value.AsSpan(DateAndTimeShape.Length));

    private static bool IsDateAndTime(ReadOnlySpan<char> text) =>
        HasShape(text, DateAndTimeShape)
        && IsDate(NumberIn(text[..4]), NumberIn(text.Slice(5, 2)), NumberIn(text.Slice(8, 2)))
        && IsHourAndMinute(text.Slice(11, 5))
        && NumberIn(text.Slice(17, 2)) <= 59;

    // Year 0000 is a leap year like 2000, and DateTime starts at year 1.
    private static bool IsDate(int year, int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year == 0 ? 2000 : year, month);

    private static bool IsHourAndMinute(ReadOnlySpan<char> text) =>
        NumberIn(text[..2]) <= 23 && NumberIn(text.Slice(3, 2)) <= 59;

    private static bool IsFractionAndOffset(ReadOnlySpan<char> text)
    {
        if (text[0] != '.')
        {
            return IsOffset(text);
        }

        int digits = text[1..].IndexOfAnyExceptInRange('0', '9');
        return digits is >= 1 and <= MaximumFractionDigits && IsOffset(text[(digits + 1)..]);
    }

    private static bool IsOffset(ReadOnlySpan<char> text) =>
        text is "Z" || IsNumericOffset(text);

    private static bool IsNumericOffset(ReadOnlySpan<char> text) =>
        text is ['+' or '-', ..] && HasShape(text[1..], OffsetShape) && IsHourAndMinute(text[1..]);

    private static bool HasShape(ReadOnlySpan<char> text, string shape)
    {
        if (text.Length != shape.Length)
        {
            return false;
        }

        for (int index = 0; index < shape.Length; index++)
        {
            if (!(shape[index] == '9' ? char.IsAsciiDigit(text[index]) : text[index] == shape[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static int NumberIn(ReadOnlySpan<char> digits) => int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
}
