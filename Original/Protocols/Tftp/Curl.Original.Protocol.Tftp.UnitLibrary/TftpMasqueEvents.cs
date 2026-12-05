using System.Globalization;
using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Reports a <c>tftp://</c> transfer's CONNECT-UDP exchange with an HTTP or HTTPS proxy to
/// <see cref="ITransferEvents" /> in curl 8.22.0's words, for <c>-v</c>, <c>--trace</c> and
/// <c>--trace-ascii</c> (BL-6223): the ALPN line, <c>Establishing HTTP proxy UDP tunnel to</c>,
/// the request head, each reply line, and the lines that follow the reply.
/// </summary>
/// <remarks>
/// Measured with curl 8.22.0 (Schannel, the machine's build) through a recording proxy: a
/// <c>101</c> or <c>2xx</c> reply continues with <c>CONNECT-UDP phase completed for HTTP proxy</c>,
/// <c>CONNECT-UDP tunnel established, response N</c>, the <c>Established connection</c> line naming
/// the proxy's address, and <c>set timeouts for state 0</c>; any other reply ends with
/// <c>CONNECT-UDP tunnel failed, response N</c>; a proxy that closes first ends with
/// <c>Proxy CONNECT aborted</c>. A <c>Content-Length</c> or <c>Transfer-Encoding</c> line of a
/// <c>101</c> or <c>2xx</c> reply is followed by <c>Ignoring &lt;field&gt; in CONNECT-UDP N response</c>.
/// </remarks>
/// <param name="events">Where the steps are reported.</param>
/// <param name="serverHost">The TFTP server's host, which the <c>Established connection</c> line names.</param>
/// <param name="proxy">The proxy, which the <c>Established connection</c> line names when its connection has no address.</param>
/// <param name="schedule">The request schedule the <c>set timeouts</c> line reports.</param>
internal sealed class TftpMasqueEvents(ITransferEvents events, string serverHost, ProxyEndpoint proxy, TftpRetrySchedule schedule)
{
    private static readonly string[] FieldsIgnoredInSuccessReply = ["Content-Length", "Transfer-Encoding"];

    /// <summary>
    /// Reports the ALPN line, <c>Establishing HTTP proxy UDP tunnel to &lt;authority&gt;</c> and the
    /// request head.
    /// </summary>
    /// <param name="agreedProtocol">The protocol the proxy's TLS handshake agreed, or <see langword="null" /> for none.</param>
    /// <param name="authority">The <c>host:port</c> the tunnel is asked for.</param>
    /// <param name="request">The request's bytes, ending with the empty line.</param>
    public void TunnelRequested(string? agreedProtocol, string authority, ReadOnlySpan<byte> request)
    {
        events.ReportInfo(agreedProtocol is null ? "CONNECT-UDP: no ALPN negotiated" : $"CONNECT-UDP: '{agreedProtocol}' negotiated");
        events.ReportInfo($"Establishing HTTP proxy UDP tunnel to {authority}");
        events.ReportRequestHeader(request);
    }

    /// <summary>
    /// Reports one line of the proxy's reply head, and after a <c>Content-Length</c> or
    /// <c>Transfer-Encoding</c> line of a reply that opens the tunnel the line saying it is ignored.
    /// </summary>
    /// <param name="line">The line, its line end included.</param>
    /// <param name="statusCode">The reply's status code, 0 when its first line is not an HTTP status line.</param>
    public void ReplyLine(ReadOnlySpan<byte> line, int statusCode)
    {
        events.ReportResponseHeader(line);
        if (!OpensTunnel(statusCode))
        {
            return;
        }

        var text = Encoding.Latin1.GetString(line);
        foreach (var field in FieldsIgnoredInSuccessReply.Where(name => text.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase)))
        {
            events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Ignoring {field} in CONNECT-UDP {statusCode:D3} response"));
        }
    }

    /// <summary>
    /// Reports the lines that follow a reply that opened the tunnel: its completion, the
    /// <c>Established connection</c> line and the <c>set timeouts</c> line.
    /// </summary>
    /// <param name="statusCode">The reply's status code.</param>
    /// <param name="proxyEndPoint">The proxy connection's remote end, or <see langword="null" /> when it has none.</param>
    public void TunnelOpened(int statusCode, EndPoint? proxyEndPoint)
    {
        events.ReportInfo("CONNECT-UDP phase completed for HTTP proxy");
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"CONNECT-UDP tunnel established, response {statusCode}"));
        var remote = proxyEndPoint is IPEndPoint address
            ? string.Create(CultureInfo.InvariantCulture, $"{address.Address} port {address.Port}")
            : string.Create(CultureInfo.InvariantCulture, $"{proxy.Host} port {proxy.Port}");
        events.ReportInfo($"Established connection to {serverHost} ({remote}) from  port 0 ");
        new TftpTransferEvents(events).TimeoutsSet(TftpTransferEvents.StartState, schedule);
    }

    /// <summary>Reports the message a failed exchange ends with, which curl notes as it fails.</summary>
    /// <param name="message">The failure's message.</param>
    public void Failed(string message) => events.ReportInfo(message);

    // A 101 opens a CONNECT-UDP tunnel as a 2xx does.
    internal static bool OpensTunnel(int statusCode) => statusCode == 101 || statusCode / 100 == 2;
}
