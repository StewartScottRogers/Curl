using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The events of a connect to an origin through an HTTPS proxy: passes every event on to <paramref name="inner" />, and marks the
/// origin's trust, the second reported, with <see cref="TlsTrustEvent.TrustAnchorsAlreadyNamed" /> when it is verified against the
/// anchors the proxy was. curl's OpenSSL build loads them once for both and names them once (measured with curl 8.24.0,
/// STD-549, ADR-1998).
/// </summary>
/// <param name="inner">The connect's own events.</param>
internal sealed class SharedTrustAnchorNotingTransferEvents(ITransferEvents inner) : ITransferEvents
{
    private TlsTrustEvent? _proxyTrust;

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
    public void ReportTlsTrust(TlsTrustEvent trust)
    {
        var alreadyNamed = _proxyTrust is { } proxyTrust && SharesTrustAnchors(proxyTrust, trust);
        _proxyTrust ??= trust;
        inner.ReportTlsTrust(alreadyNamed ? trust with { TrustAnchorsAlreadyNamed = true } : trust);
    }

    // curl keeps the anchors only when it verifies the peer, with no blob and no revocation lists among them.
    private static bool SharesTrustAnchors(TlsTrustEvent proxy, TlsTrustEvent origin) =>
        KeepsTrustAnchors(proxy)
        && KeepsTrustAnchors(origin)
        && proxy.CaCertificateFile == origin.CaCertificateFile
        && proxy.CaCertificateDirectory == origin.CaCertificateDirectory;

    private static bool KeepsTrustAnchors(TlsTrustEvent trust) =>
        trust is { VerifiesPeer: true, TrustAnchorsFailedToLoad: false, HasCaCertificateBlob: false, CertificateRevocationListFile: null };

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
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => inner.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
