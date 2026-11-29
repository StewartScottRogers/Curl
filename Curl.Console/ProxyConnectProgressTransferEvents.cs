using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to <paramref name="inner" /> and tells the running transfer's progress sink about a
/// proxy <c>CONNECT</c>, so curl's meter is drawn as the request is sent (measured, BL-6139): a request head
/// starting <c>CONNECT </c> reports one sent, after its lines are passed on, and each response header line that
/// comes before the transfer started redraws, before the line is passed on.
/// </summary>
/// <param name="inner">The transfer's own events.</param>
/// <param name="state">The running transfer, whose progress sink changes with each attempt.</param>
internal sealed class ProxyConnectProgressTransferEvents(ITransferEvents inner, RunningTransferState state) : ITransferEvents
{
    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
    {
        inner.ReportRequestHeader(bytes);
        if (bytes.StartsWith("CONNECT "u8))
        {
            state.Progress.ReportProxyConnectSent();
        }
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
    {
        if (!state.Progress.HasTransferStarted)
        {
            state.Progress.ReportTimePassed();
        }

        inner.ReportResponseHeader(bytes);
    }

    /// <inheritdoc />
    public void ReportInfo(string text) => inner.ReportInfo(text);

    /// <inheritdoc />
    public void ReportWarning(string text) => inner.ReportWarning(text);

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened) => inner.ReportConnectionOpened(opened);

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused) => inner.ReportConnectionReused(reused);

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

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
