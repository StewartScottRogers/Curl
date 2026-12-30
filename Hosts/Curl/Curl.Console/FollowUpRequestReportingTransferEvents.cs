using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to <paramref name="inner" /> and calls <paramref name="followUpRequestSent" /> once a
/// follow-up request has been sent: the next <c>completely sent off</c> line after an
/// <c>Issue another request to this URL</c> line, which a transfer writes when it answers a challenge or follows a
/// redirect. A <c>-Z</c> run then stops holding transfers for that transfer's connection (BL-7642).
/// </summary>
/// <param name="inner">The transfer's own events.</param>
/// <param name="followUpRequestSent">Called after the line has been passed on.</param>
internal sealed class FollowUpRequestReportingTransferEvents(ITransferEvents inner, Action followUpRequestSent) : ITransferEvents
{
    /// <summary>The info line of a request with no body once it is sent.</summary>
    private const string RequestSentLine = "Request completely sent off";

    /// <summary>The start of the info line of a request with a body once it is sent.</summary>
    private const string UploadSentPrefix = "upload completely sent off: ";

    /// <summary>Whether a follow-up request was announced and has not been sent yet.</summary>
    private bool isFollowUpPending;

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        inner.ReportInfo(text);
        if (text.StartsWith(RedirectFollower.IssueAnotherRequestMessagePrefix, StringComparison.Ordinal))
        {
            isFollowUpPending = true;
        }
        else if (isFollowUpPending && (text == RequestSentLine || text.StartsWith(UploadSentPrefix, StringComparison.Ordinal)))
        {
            isFollowUpPending = false;
            followUpRequestSent();
        }
    }

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened) => inner.ReportConnectionOpened(opened);

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused) => inner.ReportConnectionReused(reused);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => inner.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);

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
