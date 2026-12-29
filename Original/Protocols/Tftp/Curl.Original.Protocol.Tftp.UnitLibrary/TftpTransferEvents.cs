using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Reports a TFTP transfer's steps to <see cref="ITransferEvents" /> in curl 8.21.0's words,
/// for <c>-v</c>, <c>--trace</c> and <c>--trace-ascii</c> (ADR-0046): the connect lines,
/// each <c>set timeouts</c> line, the options an OACK carried, <c>Connected for receive</c>
/// or <c>transmit</c>, a retransmission's <c>Timeout waiting</c> line, the <c>Received</c>
/// lines for an out-of-order ACK or DATA block, an ERROR packet's
/// text, each downloaded block's bytes as data received, and <c>shutting down
/// connection</c> (measured by BL-933).
/// </summary>
/// <remarks>
/// An upload's DATA blocks are not reported as data sent: curl 8.21.0 reports none.
/// </remarks>
/// <param name="events">Where the steps are reported.</param>
internal sealed class TftpTransferEvents(ITransferEvents events)
{
    /// <summary>curl's number for the transfer's state before the server has answered.</summary>
    internal const int StartState = 0;

    /// <summary>curl's number for a download's state once the server has answered.</summary>
    internal const int ReceiveState = 1;

    /// <summary>curl's number for an upload's state once the server has answered.</summary>
    internal const int TransmitState = 2;

    /// <summary>curl's failure for a <c>.onion</c> name, which it refuses to look up.</summary>
    internal const string OnionRefusalMessage = "Not resolving .onion address (RFC 7686)";

    /// <summary>
    /// Reports what the server's name resolved to as curl 8.23.0 notes it before <c>Trying</c>:
    /// <c>Hostname H was found in DNS cache</c> when a <c>--resolve</c> entry or an earlier transfer's
    /// resolve answered, then <c>Host H:P was resolved.</c>, <c>IPv6: ...</c> and <c>IPv4: ...</c>, each
    /// family's addresses in order joined by <c>, </c> or <c>(none)</c>. A host named by an IP address
    /// literal reports the first line only (BL-7547), and a result that carries no resolution none (BL-6224).
    /// </summary>
    /// <param name="resolution">What the open resolved, or <see langword="null" />.</param>
    public void Resolved(DatagramResolution? resolution)
    {
        if (resolution is null)
        {
            return;
        }

        if (resolution.IsFromDnsCache)
        {
            events.ReportInfo($"Hostname {resolution.Host} was found in DNS cache");
        }

        if (IPAddress.TryParse(resolution.Host.Trim('[', ']'), out _))
        {
            return;
        }

        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Host {resolution.Host}:{resolution.Port} was resolved."));
        events.ReportInfo($"IPv6: {AddressesOf(resolution.Addresses, AddressFamily.InterNetworkV6)}");
        events.ReportInfo($"IPv4: {AddressesOf(resolution.Addresses, AddressFamily.InterNetwork)}");
    }

    private static string AddressesOf(IReadOnlyList<IPAddress> addresses, AddressFamily family) =>
        addresses.Where(address => address.AddressFamily == family).Select(address => address.ToString()).ToArray() is { Length: > 0 } inFamily
            ? string.Join(", ", inFamily)
            : "(none)";

    /// <summary>
    /// Reports <c>  Trying &lt;endpoint&gt;...</c> and the <c>Established connection</c>
    /// line, whose local end curl leaves empty for an unconnected UDP socket.
    /// </summary>
    /// <param name="hostName">The host the URL names.</param>
    /// <param name="server">The server's endpoint the request goes to.</param>
    public void Connected(string hostName, EndPoint server)
    {
        events.ReportInfo($"  Trying {server}...");
        string remote = server is IPEndPoint address
            ? string.Create(CultureInfo.InvariantCulture, $"{address.Address} port {address.Port}")
            : server.ToString()!;
        events.ReportInfo($"Established connection to {hostName} ({remote}) from  port 0 ");
    }

    /// <summary>
    /// Reports <c>set timeouts for state N; Total T, retry R maxtry M</c>.
    /// </summary>
    /// <param name="state">curl's state number: <see cref="StartState" />, <see cref="ReceiveState" /> or <see cref="TransmitState" />.</param>
    /// <param name="schedule">The schedule just derived.</param>
    public void TimeoutsSet(int state, TftpRetrySchedule schedule) =>
        events.ReportInfo(string.Create(
            CultureInfo.InvariantCulture,
            $"set timeouts for state {state}; Total {schedule.TimeLeftMilliseconds}, retry {schedule.RetrySeconds} maxtry {schedule.RetryLimit}"));

    /// <summary>
    /// Reports each option an OACK carried as <c>got option=(name) value=(value)</c>,
    /// followed for a <c>blksize</c> granted by the size parsed and the size requested, and
    /// for a download's <c>tsize</c> taken by the size parsed. An option curl rejected is
    /// reported with no parsed line, and the options after it not at all, as curl stops there.
    /// </summary>
    /// <param name="options">The options read from the OACK (<see cref="TftpOptionAcknowledgement.Options" />).</param>
    /// <param name="requestedBlockSize">The <c>blksize</c> asked for.</param>
    public void OptionsAcknowledged(IReadOnlyList<TftpAcknowledgedOption> options, int requestedBlockSize)
    {
        foreach (TftpAcknowledgedOption option in options)
        {
            events.ReportInfo($"got option=({option.Name}) value=({option.Value})");
            if (option.BlockSize is { } blockSize)
            {
                events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"blksize parsed from OACK ({blockSize}) requested ({requestedBlockSize})"));
            }

            if (option.TransferSize is { } transferSize)
            {
                events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"tsize parsed from OACK ({transferSize})"));
            }
        }
    }

    /// <summary>Reports <c>Connected for receive</c> or <c>Connected for transmit</c>, then the answered state's timeouts.</summary>
    /// <param name="isDownload">Whether the transfer is a download.</param>
    /// <param name="schedule">The schedule derived once the server answered.</param>
    public void Answered(bool isDownload, TftpRetrySchedule schedule)
    {
        events.ReportInfo(isDownload ? "Connected for receive" : "Connected for transmit");
        TimeoutsSet(isDownload ? ReceiveState : TransmitState, schedule);
    }

    /// <summary>Reports <c>Timeout waiting for block N ACK. Retries = R</c>.</summary>
    /// <param name="block">The block curl waits for next.</param>
    /// <param name="retries">The retry count, this timeout included.</param>
    public void TimedOut(int block, int retries) =>
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Timeout waiting for block {block} ACK. Retries = {retries}"));

    /// <summary>Reports <c>Received ACK for block N, expecting M</c> for an upload's out-of-order ACK.</summary>
    /// <param name="block">The block the ACK named.</param>
    /// <param name="expectedBlock">The block last sent, which the ACK should have named.</param>
    public void UnexpectedAcknowledgement(ushort block, ushort expectedBlock) =>
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Received ACK for block {block}, expecting {expectedBlock}"));

    /// <summary>Reports <c>Received last DATA packet block N again.</c> for a download's repeated block.</summary>
    /// <param name="block">The block received again.</param>
    public void RepeatedData(ushort block) =>
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Received last DATA packet block {block} again."));

    /// <summary>Reports <c>Received unexpected DATA packet block N, expecting block M</c> for a download's out-of-order block.</summary>
    /// <param name="block">The block received.</param>
    /// <param name="expectedBlock">The next block, which wraps from 65535 to 0.</param>
    public void UnexpectedData(ushort block, ushort expectedBlock) =>
        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Received unexpected DATA packet block {block}, expecting block {expectedBlock}"));

    /// <summary>
    /// Reports <c>TFTP error: &lt;text&gt;</c> for an ERROR packet whose text ends in a NUL,
    /// and nothing for one whose text does not, as curl does.
    /// </summary>
    /// <param name="packet">The ERROR packet, at least four bytes long.</param>
    public void ErrorPacket(ReadOnlySpan<byte> packet)
    {
        ReadOnlySpan<byte> text = packet[TftpPackets.DataHeaderLength..];
        int end = text.IndexOf((byte)0);
        if (end >= 0)
        {
            events.ReportInfo($"TFTP error: {Encoding.UTF8.GetString(text[..end])}");
        }
    }

    /// <summary>
    /// Reports the lines curl 8.22.0 notes when the server's or a SOCKS proxy's name does not
    /// resolve: the failure twice, <c>Could not resolve: host:port</c> and <c>closing connection
    /// #N</c> (BL-6124, BL-6135). The refusal of a <c>.onion</c> name
    /// (<see cref="OnionRefusalMessage" />) is noted once, and <c>Could not resolve: host</c>
    /// follows the <c>host:port</c> line. A failure a negative DNS cache entry answered is noted
    /// as <c>Negative DNS entry</c>, the failure once, then both <c>Could not resolve:</c> lines
    /// (BL-6140).
    /// </summary>
    /// <param name="message">The failure, such as <c>Could not resolve host: name</c>.</param>
    /// <param name="host">The name that did not resolve.</param>
    /// <param name="port">The port it was resolved for.</param>
    /// <param name="connectionNumber">The number the failed open was given.</param>
    /// <param name="isNegativeDnsCacheEntry">Whether a negative DNS cache entry answered.</param>
    public void NameNotResolved(
        string message, string host, int port, long connectionNumber, bool isNegativeDnsCacheEntry = false)
    {
        bool isNotedOnce = message == OnionRefusalMessage || isNegativeDnsCacheEntry;
        if (isNegativeDnsCacheEntry)
        {
            events.ReportInfo("Negative DNS entry");
        }

        events.ReportInfo(message);
        if (!isNotedOnce)
        {
            events.ReportInfo(message);
        }

        events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Could not resolve: {host}:{port}"));
        if (isNotedOnce)
        {
            events.ReportInfo($"Could not resolve: {host}");
        }

        Closing(connectionNumber);
    }

    /// <summary>
    /// Reports the lines curl 8.22.0 notes when it cannot send the SOCKS greeting on the unconnected
    /// UDP socket: <c>  Trying &lt;endpoint&gt;...</c>, the send's failure, <c>Failed to send SOCKS
    /// request</c> and <c>closing connection #N</c> (BL-6124).
    /// </summary>
    /// <param name="proxy">The proxy's endpoint.</param>
    /// <param name="sendFailure">The send's failure message.</param>
    /// <param name="connectionNumber">The number the open was given.</param>
    public void SocksGreetingNotSent(EndPoint proxy, string sendFailure, long connectionNumber)
    {
        events.ReportInfo($"  Trying {proxy}...");
        events.ReportInfo(sendFailure);
        events.ReportInfo("Failed to send SOCKS request: Failed sending data to the peer");
        Closing(connectionNumber);
    }

    /// <summary>Reports <c>closing connection #N</c>.</summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    internal void Closing(long connectionNumber) => events.ReportInfo(ClosingLine(connectionNumber));

    /// <summary>Gets <c>closing connection #N</c>, curl's line for a connection it drops.</summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The line.</returns>
    internal static string ClosingLine(long connectionNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"closing connection #{connectionNumber}");

    /// <summary>Gets <c>shutting down connection #N</c>, curl's line for a connection it ends in order.</summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The line.</returns>
    internal static string ShuttingDownLine(long connectionNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"shutting down connection #{connectionNumber}");

    /// <summary>
    /// Reports the message curl 8.21.0 notes when it refuses to send a request, such as
    /// <c>TFTP filename too long</c>.
    /// </summary>
    /// <param name="message">The refusal's message.</param>
    public void Refused(string message) => events.ReportInfo(message);

    /// <summary>
    /// Reports a message curl 8.21.0 notes for a packet whose opcode the transfer's state
    /// does not handle, such as <c>tftp_rx: internal error</c> (<see cref="TftpUnexpectedOpcode" />).
    /// </summary>
    /// <param name="message">The message.</param>
    public void InternalError(string message) => events.ReportInfo(message);

    /// <summary>
    /// Reports the message curl 8.21.0's download writer notes when a download passes
    /// <c>--max-filesize</c>, such as <c>Exceeded the maximum allowed file size (3) with 3 bytes</c>.
    /// </summary>
    /// <param name="message">The message.</param>
    public void MaxFileSizeExceeded(string message) => events.ReportInfo(message);

    /// <summary>Reports a downloaded block's bytes as data received, unless it is empty.</summary>
    /// <param name="payload">The block's bytes.</param>
    public void DataReceived(ReadOnlySpan<byte> payload)
    {
        if (!payload.IsEmpty)
        {
            events.ReportDataReceived(payload);
        }
    }

    /// <summary>Reports <c>shutting down connection #N</c>, N the number the channel was opened with (BL-969).</summary>
    /// <param name="connectionNumber">curl's number for the transfer's connection.</param>
    public void ShuttingDown(long connectionNumber) => events.ReportInfo(ShuttingDownLine(connectionNumber));
}
