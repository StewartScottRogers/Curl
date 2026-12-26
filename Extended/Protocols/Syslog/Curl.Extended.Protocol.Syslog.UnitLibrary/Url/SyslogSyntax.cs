using System.Globalization;
using System.Text.RegularExpressions;

namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>What RFC 5424 section 6 allows in the header of a message, and the numbers of its named priorities.</summary>
internal static partial class SyslogSyntax
{
    /// <summary>NILVALUE: a field with nothing to say.</summary>
    public const string Nil = "-";

    /// <summary>The most characters APP-NAME may have.</summary>
    public const int MaximumAppNameLength = 48;

    /// <summary>The most characters PROCID may have.</summary>
    public const int MaximumProcessIdLength = 128;

    /// <summary>The most characters MSGID may have.</summary>
    public const int MaximumMessageIdLength = 32;

    private const int MaximumHostNameLength = 255;
    private const int HighestFacility = 23;
    private const int HighestSeverity = 7;

    private static readonly Dictionary<string, int> Facilities = new(StringComparer.Ordinal)
    {
        ["kern"] = 0,
        ["user"] = 1,
        ["mail"] = 2,
        ["daemon"] = 3,
        ["auth"] = 4,
        ["syslog"] = 5,
        ["lpr"] = 6,
        ["news"] = 7,
        ["uucp"] = 8,
        ["cron"] = 9,
        ["authpriv"] = 10,
        ["ftp"] = 11,
        ["local0"] = 16,
        ["local1"] = 17,
        ["local2"] = 18,
        ["local3"] = 19,
        ["local4"] = 20,
        ["local5"] = 21,
        ["local6"] = 22,
        ["local7"] = 23,
    };

    private static readonly Dictionary<string, int> Severities = new(StringComparer.Ordinal)
    {
        ["emerg"] = 0,
        ["alert"] = 1,
        ["crit"] = 2,
        ["error"] = 3,
        ["warning"] = 4,
        ["notice"] = 5,
        ["info"] = 6,
        ["debug"] = 7,
    };

    /// <summary>Gives the facility <paramref name="value" /> names or numbers, or <see langword="null" />.</summary>
    public static int? FacilityOf(string value) => NumberOf(value, Facilities, HighestFacility);

    /// <summary>Gives the severity <paramref name="value" /> names or numbers, or <see langword="null" />.</summary>
    public static int? SeverityOf(string value) => NumberOf(value, Severities, HighestSeverity);

    /// <summary>Says whether <paramref name="value" /> is 1 to <paramref name="maximumLength" /> printable US-ASCII characters.</summary>
    public static bool IsHeaderField(string value, int maximumLength) =>
        value.Length >= 1 && value.Length <= maximumLength && !value.AsSpan().ContainsAnyExceptInRange('!', '~');

    /// <summary>Says whether <paramref name="value" /> may be HOSTNAME.</summary>
    public static bool IsHostName(string value) => IsHeaderField(value, MaximumHostNameLength);

    /// <summary>Gives a computer's host name as HOSTNAME, or NILVALUE when RFC 5424 does not allow it (ADR-1971).</summary>
    public static string HostNameOrNil(string hostName) => IsHostName(hostName) ? hostName : Nil;

    /// <summary>
    /// Says whether <paramref name="value" /> is a TIMESTAMP: NILVALUE, or a date that exists and a time with no leap
    /// second, at most six digits of a second's fraction, and <c>Z</c> or a numeric offset.
    /// </summary>
    public static bool IsTimestamp(string value)
    {
        if (value == Nil)
        {
            return true;
        }

        Match match = TimestampForm().Match(value);
        if (!match.Success)
        {
            return false;
        }

        int year = int.Parse(match.Groups["year"].ValueSpan, CultureInfo.InvariantCulture);
        int month = int.Parse(match.Groups["month"].ValueSpan, CultureInfo.InvariantCulture);
        int day = int.Parse(match.Groups["day"].ValueSpan, CultureInfo.InvariantCulture);

        // Year 0000 is a leap year like 2000, and DateTime starts at year 1.
        return day <= DateTime.DaysInMonth(year == 0 ? 2000 : year, month);
    }

    private static int? NumberOf(string value, Dictionary<string, int> names, int highest)
    {
        if (names.TryGetValue(value, out int named))
        {
            return named;
        }

        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number <= highest
            ? number
            : null;
    }

    [GeneratedRegex(@"^(?<year>[0-9]{4})-(?<month>0[1-9]|1[0-2])-(?<day>0[1-9]|[12][0-9]|3[01])T([01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](\.[0-9]{1,6})?(Z|[+-]([01][0-9]|2[0-3]):[0-5][0-9])\z")]
    private static partial Regex TimestampForm();
}
