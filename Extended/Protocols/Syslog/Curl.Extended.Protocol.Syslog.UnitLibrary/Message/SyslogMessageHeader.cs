namespace Curl.Extended.Protocol.Syslog.Message;

/// <summary>The parts of an RFC 5424 message that come from the URL (section 6), each already one RFC 5424 allows.</summary>
/// <param name="Facility">The facility, 0 to 23.</param>
/// <param name="Severity">The severity, 0 to 7.</param>
/// <param name="HostName">HOSTNAME.</param>
/// <param name="AppName">APP-NAME.</param>
/// <param name="ProcessId">PROCID.</param>
/// <param name="MessageId">MSGID.</param>
/// <param name="Timestamp">TIMESTAMP as the URL gave it, or <see langword="null" /> for the time each message is built.</param>
/// <param name="StructuredData">STRUCTURED-DATA.</param>
internal sealed record SyslogMessageHeader(
    int Facility,
    int Severity,
    string HostName,
    string AppName,
    string ProcessId,
    string MessageId,
    string? Timestamp,
    string StructuredData);
