using Curl.Extended.Protocol.Syslog.Message;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.Url;

/// <summary>
/// What a <c>syslog://host[:port]/</c> or <c>syslogs://host[:port]/</c> URL asks for: the collector, and the header of
/// the messages, from the query keys <c>facility</c>, <c>severity</c>, <c>host</c>, <c>app</c>, <c>procid</c>,
/// <c>msgid</c>, <c>time</c> and <c>sd</c>, separated by <c>&amp;</c>, their values percent-decoded.
/// </summary>
/// <param name="Host">The collector's host.</param>
/// <param name="Port">The collector's port.</param>
/// <param name="Header">The header of every message the transfer sends.</param>
internal sealed record SyslogUrl(string Host, int Port, SyslogMessageHeader Header)
{
    /// <summary>The scheme sent over UDP, or TCP when asked for.</summary>
    public const string Scheme = "syslog";

    /// <summary>The scheme sent over TLS.</summary>
    public const string SecureScheme = "syslogs";

    /// <summary>The port of <c>syslog://</c> (RFC 5426 section 3.3).</summary>
    public const int DefaultPort = 514;

    /// <summary>The port of <c>syslogs://</c> (RFC 5425 section 4.1).</summary>
    public const int DefaultSecurePort = 6514;

    /// <summary>Reads what a URL asks for.</summary>
    /// <param name="url">The <c>syslog:</c> or <c>syslogs:</c> URL.</param>
    /// <param name="hostName">Gives this computer's host name, asked only when the URL gives no <c>host</c>.</param>
    /// <returns>The collector and the header.</returns>
    /// <exception cref="SyslogException">The path is not <c>/</c>, or the query has an unknown key, a key twice, or a value RFC 5424 does not allow (exit 3).</exception>
    public static SyslogUrl Read(CurlUrl url, Func<string> hostName)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(hostName);
        if (url.AbsolutePath != "/")
        {
            throw SyslogQuery.Malformed($"A {url.Scheme}: URL takes no path but \"/\"");
        }

        int defaultPort = url.Scheme == SecureScheme ? DefaultSecurePort : DefaultPort;
        SyslogMessageHeader header = SyslogQuery.HeaderOf(url.Query, hostName);
        return new SyslogUrl(url.IdnHost, url.Port >= 0 ? url.Port : defaultPort, header);
    }
}
