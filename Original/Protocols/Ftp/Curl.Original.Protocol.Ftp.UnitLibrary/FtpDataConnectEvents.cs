using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// The transfer's events while a passive data connection is dialled: every event passes to
/// <paramref name="transferEvents" />, with the connector's <c>-v</c> failure line rewritten by
/// <paramref name="failure" /> so it names the control connection as curl 8.21.0's does (BL-904),
/// and the connection opened marked the transfer's second one, named by
/// <paramref name="controlHost" />, so <c>-v</c> says <c>Established 2nd connection to &lt;control host&gt;</c>
/// as curl 8.24.0's does whichever address the data connection dialled (measured, BL-944, STD-627).
/// Through a proxy the connector's name, the proxy's host, stands, as curl 8.22.0's does
/// (measured, BL-6088), and a SOCKS tunnel's line says <c>Opened 2nd SOCKS connection</c>.
/// </summary>
/// <param name="transferEvents">The transfer's own events.</param>
/// <param name="failure">The rewrite for the data connection's failure line.</param>
/// <param name="controlHost">The host the control connection connected to, the URL's or a <c>--connect-to</c> entry's, or <see langword="null" /> through a proxy.</param>
internal sealed class FtpDataConnectEvents(ITransferEvents transferEvents, FtpDataConnectFailure failure, string? controlHost) : IConnectReplyHeadWritingEvents
{
    private const string SocksOpened = "Opened SOCKS connection ";

    /// <summary>Gets whether the connection's <c>Established</c> line is left to the session, as under <c>PROT P</c>.</summary>
    public bool HoldsInfoLine { get; init; }

    /// <summary>Gets whether a CONNECT asking an HTTP proxy for the data connection's tunnel has been sent.</summary>
    public bool HasAskedConnect { get; private set; }

    /// <summary>Gets the opened connection whose line is held, or <see langword="null" />.</summary>
    public ConnectionOpenedEvent? Held { get; private set; }

    /// <inheritdoc />
    public void ReportInfo(string text) =>
        transferEvents.ReportInfo(text.StartsWith(SocksOpened, StringComparison.Ordinal)
            ? "Opened 2nd SOCKS connection " + text[SocksOpened.Length..]
            : failure.Rewrite(text));

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened)
    {
        ConnectionOpenedEvent second = opened with { HostName = controlHost ?? opened.HostName, IsSecondConnection = true, IsInfoLineHeld = HoldsInfoLine };
        Held = HoldsInfoLine ? second : null;
        transferEvents.ReportConnectionOpened(second);
    }

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused) => transferEvents.ReportConnectionReused(reused);

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake) => transferEvents.ReportTlsHandshake(handshake);

    /// <inheritdoc />
    public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => transferEvents.ReportTlsData(bytes, sent);

    /// <inheritdoc />
    public void ReportTlsMessage(TlsMessageEvent message) => transferEvents.ReportTlsMessage(message);

    /// <inheritdoc />
    public void ReportTlsTrust(TlsTrustEvent trust) => transferEvents.ReportTlsTrust(trust);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
    {
        HasAskedConnect |= bytes.StartsWith("CONNECT "u8);
        transferEvents.ReportRequestHeader(bytes);
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => transferEvents.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => transferEvents.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => transferEvents.ReportDataReceived(bytes);

    /// <inheritdoc />
    public ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken) =>
        IConnectReplyHeadWritingEvents.PassOnAsync(transferEvents, head, cancellationToken);
}
