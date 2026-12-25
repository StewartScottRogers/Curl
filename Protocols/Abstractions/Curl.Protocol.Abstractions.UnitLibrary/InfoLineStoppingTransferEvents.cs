
namespace Curl.Protocol.Abstractions;

/// <summary>
/// Passes every event on to <paramref name="transferEvents" /> until <see cref="StopInfoLines" />,
/// after which info lines are dropped and every other event is still passed on. The FTP handler
/// gives it to its control connection's connector and stops it before <c>QUIT</c>: curl 8.21.0
/// sends <c>QUIT</c> as it closes the connection, where its trace writes no <c>[TCP] send</c> or
/// <c>recv</c> line for the command or its reply (measured, BL-1259 Notes).
/// </summary>
/// <param name="transferEvents">The transfer's own events.</param>
/// <param name="writtenOncePrefix">
/// Info lines starting with this are passed on only the first time, or <see langword="null" /> for none. The HTTP handler
/// gives an <c>--http3</c> race one for its timeout line, which curl writes once however many attempts <c>-m</c> ends (BL-7299).
/// </param>
public sealed class InfoLineStoppingTransferEvents(ITransferEvents transferEvents, string? writtenOncePrefix = null) : ITransferEvents
{
    private bool writesInfoLines = true;

    private string? writtenOnceLine;

    private volatile bool reportedFailedToConnect;

    private volatile bool reportedTryingAfterFailedToConnect;

    /// <summary>Gets the line with the once-only prefix that was passed on, or <see langword="null" /> when none was.</summary>
    public string? WrittenOnceLine => writtenOnceLine;

    /// <summary>
    /// Gets a value indicating whether an address was tried (<c>  Trying </c>) after a <c>Failed to connect to </c>
    /// line: curl then starts its error message afresh, so an <c>--http3</c> race no longer fails with the earlier
    /// attempt's (measured with curl 8.24.0, BL-7342).
    /// </summary>
    public bool ReportedTryingAfterFailedToConnect => reportedTryingAfterFailedToConnect;

    /// <summary>Drops every info line reported from now on.</summary>
    public void StopInfoLines() => writesInfoLines = false;

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        NoteConnectProgress(text);
        if (writesInfoLines && !IsRepeat(text))
        {
            transferEvents.ReportInfo(text);
        }
    }

    private void NoteConnectProgress(string text)
    {
        reportedFailedToConnect |= text.StartsWith("Failed to connect to ", StringComparison.Ordinal);
        reportedTryingAfterFailedToConnect |= reportedFailedToConnect && text.StartsWith("  Trying ", StringComparison.Ordinal);
    }

    // The two attempts of a race report from different threads.
    private bool IsRepeat(string text) =>
        writtenOncePrefix is not null && text.StartsWith(writtenOncePrefix, StringComparison.Ordinal) && Interlocked.CompareExchange(ref writtenOnceLine, text, null) is not null;

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened) => transferEvents.ReportConnectionOpened(opened);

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
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => transferEvents.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => transferEvents.ReportTlsEarlyData(bytes);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => transferEvents.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => transferEvents.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => transferEvents.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => transferEvents.ReportDataReceived(bytes);
}
