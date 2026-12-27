using Curl.Extended.Protocol.Syslog.Message;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>
/// Reads a syslog URL's query into the header of its messages. Keys are matched as written; an empty element between
/// two <c>&amp;</c> is passed over; an element with no <c>=</c> has an empty value (ADR-1971).
/// </summary>
internal static class SyslogQuery
{
    private static readonly string[] Keys = ["facility", "severity", "host", "app", "procid", "msgid", "time", "sd"];

    /// <summary>Gives the header <paramref name="query" /> asks for, with the default of every key it leaves out.</summary>
    /// <param name="query">The URL's query without its <c>?</c>, or <see langword="null" />.</param>
    /// <param name="hostName">Gives this computer's host name.</param>
    /// <returns>The header.</returns>
    /// <exception cref="SyslogException">An unknown key, a key twice, or a value RFC 5424 does not allow (exit 3).</exception>
    public static SyslogMessageHeader HeaderOf(string? query, Func<string> hostName)
    {
        Dictionary<string, string> values = ValuesOf(query ?? string.Empty);
        return new SyslogMessageHeader(
            FacilityOf(values.GetValueOrDefault("facility", "user")),
            SeverityOf(values.GetValueOrDefault("severity", "notice")),
            HostNameOf(values, hostName),
            FieldOf(values, "app", "curl", SyslogSyntax.MaximumAppNameLength),
            FieldOf(values, "procid", SyslogSyntax.Nil, SyslogSyntax.MaximumProcessIdLength),
            FieldOf(values, "msgid", SyslogSyntax.Nil, SyslogSyntax.MaximumMessageIdLength),
            TimestampOf(values),
            StructuredDataOf(values));
    }

    /// <summary>Gives the failure a malformed URL ends with (exit 3).</summary>
    /// <param name="message">What is wrong with the URL.</param>
    /// <returns>The failure.</returns>
    public static SyslogException Malformed(string message) => new(CurlExitCode.UrlMalformat, message);

    private static Dictionary<string, string> ValuesOf(string query)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (string element in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = element.Split('=', 2);
            string key = parts[0];
            if (!Keys.Contains(key, StringComparer.Ordinal))
            {
                throw Malformed($"A syslog URL has no query key \"{key}\"");
            }

            string value = UrlPercentDecoding.Utf8TextOf(RawValueOf(key, parts))
                ?? throw Malformed($"The syslog URL's \"{key}\" is not valid UTF-8");
            if (!values.TryAdd(key, value))
            {
                throw Malformed($"The syslog URL gives the query key \"{key}\" twice");
            }
        }

        return values;
    }

    // --url-query writes a space as + (and a plus as %2B), so + is a space, except in time, where it is a zone's sign.
    private static string RawValueOf(string key, string[] parts)
    {
        string raw = parts.Length == 2 ? parts[1] : string.Empty;
        return key == "time" ? raw : raw.Replace('+', ' ');
    }

    private static int FacilityOf(string value) =>
        SyslogSyntax.FacilityOf(value) ?? throw NotAllowed("facility", value);

    private static int SeverityOf(string value) =>
        SyslogSyntax.SeverityOf(value) ?? throw NotAllowed("severity", value);

    private static string HostNameOf(Dictionary<string, string> values, Func<string> hostName) =>
        values.TryGetValue("host", out string? value)
            ? Allowed("host", value, SyslogSyntax.IsHostName(value))
            : SyslogSyntax.HostNameOrNil(hostName());

    private static string FieldOf(Dictionary<string, string> values, string key, string absent, int maximumLength) =>
        values.TryGetValue(key, out string? value)
            ? Allowed(key, value, SyslogSyntax.IsHeaderField(value, maximumLength))
            : absent;

    private static string? TimestampOf(Dictionary<string, string> values) =>
        values.TryGetValue("time", out string? value) ? Allowed("time", value, SyslogTimestamp.IsValid(value)) : null;

    private static string StructuredDataOf(Dictionary<string, string> values) =>
        values.TryGetValue("sd", out string? value)
            ? Allowed("sd", value, SyslogStructuredData.IsValid(value))
            : SyslogSyntax.Nil;

    private static string Allowed(string key, string value, bool allowed) =>
        allowed ? value : throw NotAllowed(key, value);

    private static SyslogException NotAllowed(string key, string value) =>
        Malformed($"RFC 5424 does not allow \"{value}\" as the syslog URL's \"{key}\"");
}
