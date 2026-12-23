using System.Globalization;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// The <c>-v</c> line curl writes for a connection left open for another transfer, the same for
/// every protocol (measured on curl 8.24.0 for HTTP, FTP, IMAP, POP3, RTSP and SMTP, BL-7147).
/// </summary>
public static class ConnectionLeftIntactLine
{
    /// <summary>Formats the line.</summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <param name="host">The host the line names; an IPv6 address is written in brackets.</param>
    /// <param name="port">The port the line names.</param>
    /// <returns>The line, such as <c>Connection #0 to host [::1]:8021 left intact</c>.</returns>
    public static string Format(long connectionNumber, string host, int port)
    {
        ArgumentNullException.ThrowIfNull(host);
        string shown = host.Contains(':') && !host.StartsWith('[') ? $"[{host}]" : host;
        return string.Create(CultureInfo.InvariantCulture, $"Connection #{connectionNumber} to host {shown}:{port} left intact");
    }
}
