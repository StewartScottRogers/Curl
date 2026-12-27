using System.Net;
using Curl.Extended.Protocol.Syslog.Transport;
using Curl.Extended.Protocol.Syslog.Url;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Description;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Client;

/// <summary>The <c>syslog://</c> extension's description, option, transfer hook and handler factory (ADR-1971, ADR-1972).</summary>
public static class SyslogExtension
{
    /// <summary>Gets <c>--syslog-transport</c>, which names the transport <c>syslog://</c> messages go over.</summary>
    public static ExtensionOption TransportOption { get; } = new(
        "syslog-transport",
        ExtensionOptionArgument.Value,
        $"Send syslog:// messages over the named transport: {string.Join(", ", SyslogTransportSelection.Names)} (default {SyslogTransportSelection.Udp}). Exit 0 means sent, not received: a UDP message can be lost unnoticed, and syslogs:// only knows that no refusal came back within a second");

    /// <summary>Gets what <c>curl --extended-help</c> and <c>curl --ai-help extensions</c> say of it.</summary>
    public static ExtensionDescription Description { get; } = new(
        "syslog",
        "Sends RFC 5424 syslog messages with a syslog://host[:port]/ URL, port 514, or over TLS with syslogs://, port 6514: -d <text> sends one message, -T <file> one for each line that is not empty, over UDP (RFC 5426) or with --syslog-transport tcp over one TCP connection with octet counting (RFC 6587). syslogs:// sends the same framed messages over TLS (RFC 5425) with curl's TLS options (-k, --cacert, --cert, --key), whatever --syslog-transport says; --connect-timeout covers its handshake, and after the last message it waits up to 1 second (half of -m when smaller) for the collector to close or to refuse with a TLS alert, which is exit 56. The query sets facility, severity, host, app, procid, msgid, time and sd; in every value but time a + is a space, as --url-query writes one, and %2B a plus. -T - from a pipe cannot be sent again, so a --retry of it ends with exit 65. Nothing is written to stdout, and exit 0 means sent, not received: syslog has no reply, and a UDP message can be lost unnoticed. For syslogs:// exit 0 says the messages were sent and no TLS alert or reset came back in that wait, not that the collector stored them. A user name or password is refused with exit 4.",
        [SyslogUrl.Scheme, SyslogUrl.SecureScheme],
        [TransportOption],
        new Uri("https://www.rfc-editor.org/rfc/rfc5424"));

    /// <summary>Creates the handler over curl's connectors, with this computer's host name.</summary>
    /// <param name="services">Curl's connection services.</param>
    /// <returns>The handler.</returns>
    public static IProtocolHandler CreateHandler(ProtocolHandlerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return new SyslogProtocolHandler(services, Dns.GetHostName);
    }

    /// <summary>Gives the hook that hands <c>--syslog-transport</c> to the handler when it is given, otherwise <see langword="null" />.</summary>
    /// <param name="values">An option group's extension options.</param>
    /// <returns>The hook, or <see langword="null" />.</returns>
    public static ITransferHook? HookFor(ExtensionOptionValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.ValueOf(TransportOption) is { } transport ? new SyslogTransferHook(transport) : null;
    }
}
