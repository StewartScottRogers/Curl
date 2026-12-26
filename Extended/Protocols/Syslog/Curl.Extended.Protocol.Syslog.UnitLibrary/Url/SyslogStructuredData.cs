using System.Text.RegularExpressions;

namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>
/// What RFC 5424 section 6.3 allows as STRUCTURED-DATA: NILVALUE, or elements <c>[id name="value" ...]</c> with no
/// SD-ID given twice. An SD-ID or PARAM-NAME is 1 to 32 printable US-ASCII characters other than <c>=</c>, <c>]</c> and
/// <c>"</c>; in a value, <c>"</c>, <c>\</c> and <c>]</c> are each escaped with a <c>\</c>. Whether an SD-ID is
/// registered, or an enterprise number follows its <c>@</c>, is not checked (ADR-1971).
/// </summary>
internal static partial class SyslogStructuredData
{
    /// <summary>Says whether <paramref name="value" /> is STRUCTURED-DATA.</summary>
    public static bool IsValid(string value)
    {
        if (value == SyslogSyntax.Nil)
        {
            return true;
        }

        HashSet<string> identifiers = new(StringComparer.Ordinal);
        int next = 0;
        foreach (Match element in Element().Matches(value))
        {
            if (element.Index != next || !identifiers.Add(element.Groups["id"].Value))
            {
                return false;
            }

            next += element.Length;
        }

        return next > 0 && next == value.Length;
    }

    // An SD-NAME's class is ! to ~ without " (between ! and #), = (between < and >) and ] (between \ and ^).
    [GeneratedRegex("""\[(?<id>[!#-<>-\\^-~]{1,32})( [!#-<>-\\^-~]{1,32}="([^"\\\]]|\\["\\\]])*")*\]""")]
    private static partial Regex Element();
}
