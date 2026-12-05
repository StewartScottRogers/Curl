using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to <paramref name="inner" /> and tells the <c>-Z</c> transfer's
/// <paramref name="abort" /> when it is connecting: from a <c>  Trying </c> line until a connection is opened or
/// reused, or a request or data passes on it. A proxy <c>CONNECT</c> request head is such a request, so a transfer
/// waiting for the proxy's reply counts as connected, as curl 8.22.0 aborts it there (BL-6167, ADR-1517). Each
/// event is passed on first, so its lines are written before an abort it lets through.
/// </summary>
/// <param name="inner">The transfer's own events.</param>
/// <param name="abort">The transfer's part in the <c>--fail-early</c> abort.</param>
internal sealed class ConnectWatchingTransferEvents(ITransferEvents inner, ParallelTransferAbort abort) : ITransferEvents
{
    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        inner.ReportInfo(text);
        if (text.StartsWith("  Trying ", StringComparison.Ordinal))
        {
            abort.NoteConnecting();
        }
    }

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened)
    {
        inner.ReportConnectionOpened(opened);
        abort.NoteConnected();
    }

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused)
    {
        inner.ReportConnectionReused(reused);
        abort.NoteConnected();
    }

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
    {
        inner.ReportRequestHeader(bytes);
        abort.NoteConnected();
    }

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes)
    {
        inner.ReportDataSent(bytes);
        abort.NoteConnected();
    }

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes)
    {
        inner.ReportDataReceived(bytes);
        abort.NoteConnected();
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => inner.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportWarning(string text) => inner.ReportWarning(text);

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake) => inner.ReportTlsHandshake(handshake);

    /// <inheritdoc />
    public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => inner.ReportTlsData(bytes, sent);

    /// <inheritdoc />
    public void ReportTlsMessage(TlsMessageEvent message) => inner.ReportTlsMessage(message);

    /// <inheritdoc />
    public void ReportTlsTrust(TlsTrustEvent trust) => inner.ReportTlsTrust(trust);

    /// <inheritdoc />
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => inner.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => inner.ReportTlsEarlyData(bytes);
}
