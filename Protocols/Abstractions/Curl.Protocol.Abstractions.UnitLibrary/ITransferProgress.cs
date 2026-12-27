namespace Curl.Protocol.Abstractions;

/// <summary>
/// Where a protocol handler reports how far a transfer has got, for <c>Curl.Console</c>'s
/// progress meter to draw (ADR-0045).
/// </summary>
/// <remarks>
/// Every member is synchronous and cheap, because handlers call the byte members from
/// inside their copy loops. No member carries a timestamp and no implementation in a
/// protocol library reads a clock: the consumer measures rate and time on its injected
/// <see cref="TimeProvider" /> when each report arrives. No handler is obliged to report
/// bytes; the counters of one that never does stay at zero. <see cref="NoTransferProgress" />
/// is the sink used when nobody is listening.
/// </remarks>
public interface ITransferProgress
{
    /// <summary>
    /// Reports that the transfer is past connect or open: a connection is established, or
    /// the source is open. Called at most once per transfer, before the handler can fail
    /// past that point; the consumer ignores a repeat.
    /// </summary>
    void ReportTransferStarted();

    /// <summary>
    /// Reports that a request a response asked for within the same transfer - an authentication
    /// retry or a resend without <c>Expect</c> - starts, with its byte counts from zero. curl 8.21.0
    /// draws it on a progress-meter line of its own, as it draws a redirect hop, but keeps the
    /// transfer's start time (measured, BL-2131 Notes). The default body reports it as
    /// <see cref="ReportTransferStarted" />, so a sink that does not tell the two apart needs no change.
    /// </summary>
    void ReportRequestRetried() => ReportTransferStarted();

    /// <summary>
    /// Reports that a request whose reused connection died before its response began is sent
    /// again on a fresh connection, with its byte counts from zero. curl 8.22.0 draws the dead
    /// attempt's line once more (<c>Curl_pgrsDone</c>), ends it, and starts a new line (measured,
    /// BL-2200 Notes). The default body reports it as <see cref="ReportRequestRetried" />, so a
    /// sink that does not tell the two apart needs no change.
    /// </summary>
    void ReportRequestResentOnFreshConnection() => ReportRequestRetried();

    /// <summary>
    /// Reports that the counters went back to zero within a transfer that has started, as libcurl's
    /// <c>Curl_pgrsReset</c> puts them when FTP begins a transfer over a connection that is logged in: curl 8.24.0
    /// draws one more zero line on the same meter line, with the first command (measured, BL-7215). The default
    /// body does nothing, so a sink that draws no meter needs no change.
    /// </summary>
    void ReportCountersReset()
    {
    }

    /// <summary>
    /// Reports that the size of the body to download is known before its first byte arrives, as
    /// libcurl's <c>Curl_pgrsSetDownloadSize</c> does once FTP has the <c>SIZE</c> reply: the total
    /// a progress callback sees from then on, with no callback call of its own. The default body
    /// does nothing, so a sink that draws no total needs no change.
    /// </summary>
    /// <param name="expectedTotal">The body size the handler expects to receive.</param>
    void ReportDownloadSizeKnown(long expectedTotal)
    {
    }

    /// <summary>
    /// Reports the body bytes received so far in this transfer.
    /// </summary>
    /// <param name="bytesSoFar">The running total of body bytes received, never a delta and never decreasing.</param>
    /// <param name="expectedTotal">The body size the handler expects to receive, or <see langword="null" /> when it is not known.</param>
    void ReportDownloaded(long bytesSoFar, long? expectedTotal);

    /// <summary>
    /// Reports the body bytes sent so far in this transfer.
    /// </summary>
    /// <param name="bytesSoFar">The running total of body bytes sent, never a delta and never decreasing.</param>
    /// <param name="expectedTotal">The size of the upload, or <see langword="null" /> when it is not known.</param>
    void ReportUploaded(long bytesSoFar, long? expectedTotal);

    /// <summary>
    /// Reports that the transfer's data is complete and the handler is about to report what
    /// became of its connection, so the consumer can finish drawing before the connection-end
    /// <c>-v</c> line (ADR-0045, ADR-0111). Called at most once per handler run, for
    /// the final exchange only, whether that exchange succeeded or failed; the default body
    /// does nothing, so a handler that never calls it and a sink that ignores it need no change.
    /// </summary>
    void ReportTransferDone()
    {
    }

    /// <summary>
    /// Reports that the handler is exchanging commands and replies with the server, not moving
    /// the transfer's data, so <c>-Y</c>/<c>--speed-limit</c> is not measured until
    /// <see cref="ReportDataPhaseBegan" />: curl applies the limit only to the data transfer, and a
    /// mail or POP3 server may take longer than <c>-y</c> to answer a command (STD-485). The default
    /// body does nothing, so a handler that never calls it and a sink that ignores it need no change.
    /// </summary>
    void ReportControlPhaseBegan()
    {
    }

    /// <summary>
    /// Reports that the handler is moving the transfer's data again after
    /// <see cref="ReportControlPhaseBegan" />, so the speed is measured from now, as curl's
    /// first speed check on entering its data state finds a speed of zero. The default body does nothing.
    /// </summary>
    void ReportDataPhaseBegan()
    {
    }
}
