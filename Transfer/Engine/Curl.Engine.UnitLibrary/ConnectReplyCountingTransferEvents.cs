using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Passes every event on to <paramref name="inner" /> unchanged and holds what <see cref="ConnectionEndPointRecorder" />
/// needs to count a CONNECT reply's header lines as curl does (ADR-2037): whether <c>--suppress-connect-headers</c> was
/// given, and whether a response header line was reported since <see cref="ForgetReplies" />, one an FTP, IMAP, POP3 or
/// SMTP server sent.
/// </summary>
/// <param name="inner">The transfer's own events.</param>
internal sealed class ConnectReplyCountingTransferEvents(ITransferEvents inner) : IConnectReplyHeadWritingEvents
{
    /// <summary>Gets whether <c>--suppress-connect-headers</c> was given, so that no line of a CONNECT reply counts.</summary>
    internal bool SuppressesConnectHeaders { get; init; }

    /// <summary>Gets whether a response header line was reported since the last <see cref="ForgetReplies" />.</summary>
    internal bool HasReplied { get; private set; }

    /// <summary>Forgets the lines reported so far, which were the proxy's when a CONNECT has just been answered.</summary>
    internal void ForgetReplies() => HasReplied = false;

    /// <inheritdoc />
    public ValueTask WriteConnectReplyHeadAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken) =>
        IConnectReplyHeadWritingEvents.PassOnAsync(inner, head, cancellationToken);

    /// <inheritdoc />
    public void ReportInfo(string text) => inner.ReportInfo(text);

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
    public void ReportWarning(string text) => inner.ReportWarning(text);

    /// <inheritdoc />
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) =>
        inner.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => inner.ReportTlsEarlyData(bytes);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => inner.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
    {
        HasReplied = true;
        inner.ReportResponseHeader(bytes);
    }

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
