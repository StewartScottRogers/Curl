using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Curl.Conformance.Extended.Syslog;

/// <summary>
/// A syslog message read by RFC 5424 section 6's grammar, written from the RFC and not from the client's code. Anything
/// the grammar does not allow is refused with a <see cref="FormatException"/>.
/// </summary>
/// <param name="Priority">PRI's value, facility times 8 plus severity.</param>
/// <param name="Timestamp">TIMESTAMP, or <c>-</c>.</param>
/// <param name="HostName">HOSTNAME, or <c>-</c>.</param>
/// <param name="AppName">APP-NAME, or <c>-</c>.</param>
/// <param name="ProcessId">PROCID, or <c>-</c>.</param>
/// <param name="MessageId">MSGID, or <c>-</c>.</param>
/// <param name="StructuredData">STRUCTURED-DATA as sent, or <c>-</c>.</param>
/// <param name="Text">MSG's octets, or <see langword="null"/> when the message ends at STRUCTURED-DATA.</param>
public sealed record SyslogReferenceMessage(
    int Priority,
    string Timestamp,
    string HostName,
    string AppName,
    string ProcessId,
    string MessageId,
    string StructuredData,
    byte[]? Text)
{
    private const int HighestPriority = 191;

    // SD-NAME: up to 32 printable US-ASCII characters but '=', SP, ']' and '"'.
    private const string Name = @"[!#-<>-\\^-~]{1,32}";

    private const string Element = @"\[(?<id>" + Name + @")(?: " + Name + @"=""(?<value>(?:[^""\\\]]|\\.)*)"")*\]";

    private const string Time = @"(?<time>-|(?<date>[0-9]{4}-[0-9]{2}-[0-9]{2})T(?:[01][0-9]|2[0-3]):[0-5][0-9]:[0-5][0-9](?:\.[0-9]{1,6})?(?:Z|[+-](?:[01][0-9]|2[0-3]):[0-5][0-9]))";

    // VERSION is 1, the only one RFC 5424 defines. The octets are read as Latin-1, one character for each.
    private static readonly Regex Grammar = new(
        @"\A<(?<pri>0|[1-9][0-9]{0,2})>1 " + Time
            + " (?<host>[!-~]{1,255}) (?<app>[!-~]{1,48}) (?<proc>[!-~]{1,128}) (?<msgid>[!-~]{1,32})"
            + " (?<sd>-|(?:" + Element + @")+)(?: (?<msg>.*))?\z",
        RegexOptions.Singleline | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Reads one message.</summary>
    /// <param name="message">The message's octets, without any framing.</param>
    /// <returns>Its fields.</returns>
    /// <exception cref="FormatException">The octets are not an RFC 5424 message.</exception>
    public static SyslogReferenceMessage Parse(ReadOnlySpan<byte> message)
    {
        Match match = Grammar.Match(Encoding.Latin1.GetString(message));
        if (!match.Success)
        {
            throw new FormatException("The message does not have RFC 5424's form.");
        }

        RequireDate(match.Groups["date"]);
        RequireUniqueIds(match.Groups["id"].Captures);
        foreach (Capture value in match.Groups["value"].Captures)
        {
            RequireUtf8(value.Value, "A PARAM-VALUE");
        }

        return new SyslogReferenceMessage(
            PriorityOf(match.Groups["pri"].Value),
            match.Groups["time"].Value,
            match.Groups["host"].Value,
            match.Groups["app"].Value,
            match.Groups["proc"].Value,
            match.Groups["msgid"].Value,
            match.Groups["sd"].Value,
            TextOf(match.Groups["msg"]));
    }

    private static int PriorityOf(string digits)
    {
        int priority = int.Parse(digits, CultureInfo.InvariantCulture);
        return priority <= HighestPriority ? priority : throw new FormatException("PRI is over 191.");
    }

    private static void RequireDate(Group date)
    {
        if (date.Success && !DateOnly.TryParseExact(date.Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            throw new FormatException("TIMESTAMP names no date.");
        }
    }

    private static void RequireUniqueIds(CaptureCollection ids)
    {
        if (ids.Select(id => id.Value).Distinct(StringComparer.Ordinal).Count() != ids.Count)
        {
            throw new FormatException("STRUCTURED-DATA repeats an SD-ID.");
        }
    }

    // A MSG that begins with the byte order mark says it is UTF-8 (section 6.4).
    private static byte[]? TextOf(Group message)
    {
        if (!message.Success)
        {
            return null;
        }

        if (message.Value.StartsWith("\u00EF\u00BB\u00BF", StringComparison.Ordinal))
        {
            RequireUtf8(message.Value, "A MSG with a byte order mark");
        }

        return Encoding.Latin1.GetBytes(message.Value);
    }

    private static void RequireUtf8(string latin1, string what)
    {
        try
        {
            StrictUtf8.GetCharCount(Encoding.Latin1.GetBytes(latin1));
        }
        catch (DecoderFallbackException failure)
        {
            throw new FormatException(what + " is not UTF-8.", failure);
        }
    }
}
