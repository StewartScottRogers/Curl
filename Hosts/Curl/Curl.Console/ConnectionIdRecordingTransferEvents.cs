using System.Collections.Concurrent;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to <paramref name="inner" /> unchanged and keeps the transfer's
/// <c>%{conn_id}</c> on <paramref name="state" /> right for a reused connection: a connection the
/// transfer opens takes its <c>%{conn_id}</c> and is remembered in <paramref name="connectionIds" />
/// under the pool's number for it, and a transfer that reuses that connection takes the same
/// <c>%{conn_id}</c>, as curl 8.21.0 printed <c>[1 0][0 0]</c> for
/// <c>-w '[%{num_connects} %{conn_id}]'</c> and two URLs on one kept-alive connection
/// (measured, BL-754 Notes; BL-1052). A reused connection no transfer here saw open, such as one a
/// group without <c>-w</c> opened, takes the pool's number for it, which is curl's connection number,
/// the <c>N</c> of <c>Connection #N</c> (ADR-0109).
/// Once the transfer leaves its connection for another request, a followed redirect's hop or a fresh
/// connect after a reused connection died, the line after <c>Issue another request to this URL</c>
/// takes the next <c>%{conn_id}</c>, as curl 8.22.0 printed <c>2</c> for three hops on closed
/// connections and marked the second hop's lines <c>[0-1]</c> (measured, BL-3619 Notes; CGR-090).
/// The pool's <c>Multiplexed connection found</c> and <c>MAX_CONCURRENT_STREAMS reached, skip</c> lines come before
/// the transfer has a connection, so they are reported with <see cref="RunningTransferState.IsChoosingConnection" />
/// set, which keeps their <c>--trace-ids</c> marker at <c>[&lt;xfer&gt;-x]</c> and takes no <c>%{conn_id}</c> for a
/// transfer that then joins a connection, as curl 8.18.0 numbered four <c>-Z</c> HTTP/2 connections 0, 1, 2, 3
/// (measured, BL-6249).
/// </summary>
/// <param name="inner">The transfer's own events.</param>
/// <param name="state">The running transfer whose <see cref="Curl.Engine.EngineTransferState.ConnectionId" /> is kept.</param>
/// <param name="connectionIds">The run's <c>%{conn_id}</c> of each connection, by the pool's number for it.</param>
/// <param name="takeConnectionId">Gives the transfer its <c>%{conn_id}</c>, taking the next one when it has none.</param>
internal sealed class ConnectionIdRecordingTransferEvents(
    ITransferEvents inner,
    RunningTransferState state,
    ConcurrentDictionary<long, long> connectionIds,
    Func<long> takeConnectionId) : ITransferEvents
{
    /// <summary>The start of the info line a connect attempt reports, <c>  Trying 127.0.0.1:80...</c>.</summary>
    private const string ConnectAttemptPrefix = "  Trying ";

    /// <summary>The info line a transfer reports when it joins an HTTP/2 or HTTP/3 connection another transfer opened.</summary>
    private const string MultiplexedConnectionFoundMessage = "Multiplexed connection found";

    /// <summary>The start of the info line a transfer reports for a connection that holds as many transfers as its server allows.</summary>
    private const string MaxConcurrentStreamsSkipPrefix = "MAX_CONCURRENT_STREAMS reached, skip (";

    /// <summary>The start of the line for a <c>file://</c> source that does not open, which curl 8.24.0 finds before it numbers the connection (measured, STD-648, BL-7502).</summary>
    private const string FileNotOpenedPrefix = "Could not open file ";

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened)
    {
        if (!opened.IsSecondConnection)
        {
            connectionIds[opened.ConnectionNumber] = takeConnectionId();
        }

        inner.ReportConnectionOpened(opened);
    }

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused)
    {
        state.ConnectionId = connectionIds.GetValueOrDefault(reused.ConnectionNumber, reused.ConnectionNumber);
        inner.ReportConnectionReused(reused);
    }

    /// <inheritdoc />
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => inner.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => inner.ReportTlsEarlyData(bytes);

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        ReportInfoThroughInner(text);
        if (text.StartsWith(RedirectFollower.IssueAnotherRequestMessagePrefix, StringComparison.Ordinal))
        {
            state.LeftConnectionId = state.ConnectionId;
            state.ConnectionId = null;
        }
        else if (text.StartsWith(ConnectAttemptPrefix, StringComparison.Ordinal))
        {
            state.ParallelProgress?.ReportConnectAttemptStarted();
        }
    }

    // The pool's search for a connection to share reports before the transfer has one: curl marks those lines [<xfer>-x]
    // and numbers no connection for them, so the transfer that joins a connection takes none (BL-6249).
    private void ReportInfoThroughInner(string text)
    {
        state.IsChoosingConnection = PrecedesTheConnection(text);
        try
        {
            inner.ReportInfo(text);
        }
        finally
        {
            state.IsChoosingConnection = false;
        }
    }

    private static bool PrecedesTheConnection(string text) =>
        text == MultiplexedConnectionFoundMessage
        || text.StartsWith(MaxConcurrentStreamsSkipPrefix, StringComparison.Ordinal)
        || text.StartsWith(FileNotOpenedPrefix, StringComparison.Ordinal);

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
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => inner.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => inner.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
