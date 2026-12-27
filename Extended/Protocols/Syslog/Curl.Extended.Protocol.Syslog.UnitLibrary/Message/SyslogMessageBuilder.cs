using System.Globalization;
using System.Text;

namespace Curl.Extended.Protocol.Syslog.Message;

/// <summary>
/// Builds the RFC 5424 messages of one transfer (section 6): <c>&lt;PRI&gt;1</c>, TIMESTAMP, HOSTNAME, APP-NAME, PROCID,
/// MSGID and STRUCTURED-DATA, then a space and the text exactly as given, with no byte order mark. A message with no
/// text ends at STRUCTURED-DATA. The framing TCP and TLS put around a message is not part of it.
/// </summary>
/// <param name="header">The parts that come from the URL.</param>
/// <param name="timeProvider">Gives the time of a message whose URL names none.</param>
internal sealed class SyslogMessageBuilder(SyslogMessageHeader header, TimeProvider timeProvider)
{
    private const int SeveritiesPerFacility = 8;

    /// <summary>Builds one message.</summary>
    /// <param name="text">MSG: the bytes to send, possibly none.</param>
    /// <returns>The message.</returns>
    public byte[] Build(ReadOnlySpan<byte> text)
    {
        int priority = (header.Facility * SeveritiesPerFacility) + header.Severity;
        string timestamp = header.Timestamp ?? CurrentTimestamp();
        string fields = string.Create(
            CultureInfo.InvariantCulture,
            $"<{priority}>1 {timestamp} {header.HostName} {header.AppName} {header.ProcessId} {header.MessageId} {header.StructuredData}");
        byte[] head = Encoding.UTF8.GetBytes(fields);
        return text.IsEmpty ? head : [.. head, (byte)' ', .. text];
    }

    private string CurrentTimestamp() =>
        timeProvider.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
