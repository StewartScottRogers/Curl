using System.Globalization;
using System.Text;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The <c>-v</c> lines the handler reports through <see cref="ITransferEvents.ReportInfo" />
/// about the connection and the request sent on it, as curl 8.21.0 prints them (ADR-0050,
/// BL-336, BL-407 and BL-449 Notes).
/// </summary>
internal static class HttpConnectionInfoLines
{
    /// <summary>
    /// Formats the line for a reused connection that failed before any byte of the response
    /// arrived, or an HTTP/3 stream the server refused (ADR-0187), written before the
    /// connection is closed and the request is sent again on a fresh one.
    /// </summary>
    /// <param name="retryCount">The transfer's retries so far, this one included.</param>
    /// <returns>The line.</returns>
    internal static string ConnectionDiedRetrying(int retryCount) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection died, retrying a fresh connect (retry count: {retryCount})");

    /// <summary>
    /// The line written when an HTTP/3 stream the server refused before any byte of its
    /// response is sent again, or given up on (<c>Curl_retry_request</c>, ADR-0187).
    /// </summary>
    internal const string RefusedStreamRetrying = "REFUSED_STREAM, retrying a fresh connect";

    /// <summary>Formats the line curl's nghttp2 layer writes when the server sends GOAWAY.</summary>
    /// <param name="goAway">The GOAWAY's payload.</param>
    /// <returns>The line.</returns>
    internal static string GoAwayReceived(Http2GoAwayPayload goAway) =>
        string.Create(CultureInfo.InvariantCulture, $"received GOAWAY, error={(uint)goAway.ErrorCode}, last_stream={goAway.LastStreamId}");
    /// <summary>
    /// The line written when the server resets an HTTP/2 stream with HTTP_1_1_REQUIRED and the
    /// request is sent again over HTTP/1.1 (<c>multi_runsingle</c>, CGR-032).
    /// </summary>
    internal const string DowngradesToHttp11 = "Downgrades to HTTP/1.1";

    /// <summary>
    /// The line written before the first request on a connection this transfer opened, when
    /// <c>--http2-prior-knowledge</c> is ignored because the request goes to a forwarding proxy
    /// (measured, BL-6152 Notes). curl 8.24.0 writes no <c>using HTTP/1.x</c> line after it or
    /// on any other new HTTP/1 connection (measured, BL-6907, STD-487).
    /// </summary>
    internal const string IgnoringPriorKnowledgeForProxy = "Ignoring HTTP/2 prior knowledge due to proxy";

    /// <summary>
    /// The line written before the first request on a new connection when the connection speaks
    /// HTTP/2 (measured, ADR-0141).
    /// </summary>
    internal const string UsingHttp2 = "using HTTP/2";

    /// <summary>
    /// The line written before the first request on a new connection when the connection is QUIC and
    /// speaks HTTP/3 (measured, ADR-0144).
    /// </summary>
    internal const string UsingHttp3 = "using HTTP/3";

    /// <summary>
    /// The line written after the head of the <c>101</c> an h2c upgrade request is answered
    /// with, as the connection switches to HTTP/2 (measured, BL-716 Notes).
    /// </summary>
    internal const string SwitchingToHttp2 = "Received 101, Switching to HTTP/2";

    /// <summary>
    /// The line written after <see cref="SwitchingToHttp2" /> when HTTP/2 bytes arrived with the
    /// <c>101</c>'s head (measured, BL-716 Notes).
    /// </summary>
    /// <param name="length">How many bytes arrived after the head.</param>
    /// <returns>The line.</returns>
    internal static string CopiedHttp2DataAfterUpgrade(int length) =>
        string.Create(CultureInfo.InvariantCulture, $"Copied HTTP/2 data in stream buffer to connection buffer after upgrade: len={length}");

    /// <summary>
    /// The line written once a request without a body has been sent.
    /// </summary>
    internal const string RequestSent = "Request completely sent off";

    /// <summary>
    /// The line written before the body of a request that waited for <c>100 Continue</c>
    /// when the wait ran out with nothing received (measured, BL-449 Notes).
    /// </summary>
    internal const string DoneWaitingForContinue = "Done waiting for 100-continue";

    /// <summary>
    /// The line written before every HTTP/1.0 status line, whether or not a
    /// <c>Connection: keep-alive</c> header follows (measured, BL-449 Notes).
    /// </summary>
    internal const string AssumeCloseAfterBody = "HTTP 1.0, assume close after body";

    /// <summary>
    /// The line written before each header line of an HTTP/1.0 head that
    /// <see cref="HttpConnectionPersistence.KeepsHttp10Alive" /> (measured, BL-467 Notes).
    /// </summary>
    internal const string Http10KeepAlive = "HTTP/1.0 connection set to keep alive";

    /// <summary>
    /// The line written before a <c>Proxy-Connection</c> header line naming <c>keep-alive</c> in an
    /// HTTP/1.0 head received through an HTTP proxy (<c>lib/http.c</c>, measured, BL-1430 Notes).
    /// </summary>
    internal const string Http10ProxyKeepAlive = "HTTP/1.0 proxy connection set to keep alive";

    /// <summary>
    /// The line written before a <c>Proxy-Connection</c> header line naming <c>close</c> in an
    /// HTTP/1.1 head received through an HTTP proxy (<c>lib/http.c</c>, measured, BL-1430 Notes).
    /// </summary>
    internal const string Http11ProxyClose = "HTTP/1.1 proxy connection set close";

    /// <summary>
    /// The line written before a request is resent without <c>Expect</c> after a <c>417</c> that
    /// arrived while the body still waited for <c>100 Continue</c> (<c>lib/http.c</c>, BL-1430).
    /// </summary>
    internal const string Got417WhileWaiting = "Got HTTP failure 417 while waiting for a 100";

    /// <summary>
    /// The line written before a request is resent without <c>Expect</c> after a <c>417</c> that
    /// arrived while the body was being sent (<c>lib/http.c</c>, measured, BL-319 and BL-1430 Notes).
    /// </summary>
    internal const string Got417WhileSending = "Got HTTP failure 417 while sending data";
    /// <summary>
    /// The line written before the empty line of an HTTP/1.1 head whose body can only end when
    /// the server closes (<see cref="HttpConnectionPersistence.LacksEndOfMessageIndicator" />,
    /// measured, BL-467 Notes).
    /// </summary>
    internal const string NoEndOfMessageIndicator = "no chunk, no close, no size. Assume close to signal end";

    /// <summary>
    /// The line written before a Content-Length header line whose number is too large for a
    /// signed 64-bit integer (<see cref="HttpContentLength.OverflowsLine" />): the length stays
    /// unknown and the connection is shut down after the body (measured, BL-1387).
    /// </summary>
    internal const string OverflowContentLength = "Overflow Content-Length: value";

    /// <summary>
    /// Formats the line written when the read that completes a chunked body holds bytes after
    /// it, which are dropped (curl 8.21.0 <c>lib/http_chunks.c</c>, measured, BL-1387).
    /// </summary>
    /// <param name="length">How many bytes follow the body in that read.</param>
    /// <returns>The line.</returns>
    internal static string LeftoversAfterChunking(int length) =>
        string.Create(CultureInfo.InvariantCulture, $"Leftovers after chunking: {length} bytes");

    /// <summary>
    /// The line written before the empty line of a head whose body is read and discarded on a
    /// connection that stays open, as for a redirect <c>-L</c> follows (measured, BL-449 Notes).
    /// </summary>
    internal const string IgnoringBody = "Ignoring the response-body";

    /// <summary>
    /// The line written after <see cref="IgnoringBody" /> when that body's length is known from
    /// its Content-Length (measured, BL-449 Notes).
    /// </summary>
    internal const string SettingSizeWhileIgnoring = "setting size while ignoring";

    /// <summary>
    /// The line written after the status line of a <c>3xx</c> that <c>-L</c> may follow when the
    /// request sent a body, which the next request would have to send again (measured, BL-1213 Notes).
    /// </summary>
    internal const string NeedToRewindUpload = "Need to rewind upload for next request";

    /// <summary>
    /// Formats the line written when a request body is abandoned because a response arrived
    /// first, as after a <c>417</c> that is answered with a resend: with the bytes sent when some
    /// were (measured, BL-1446 Notes), and bare when none were (measured, BL-5952 Notes).
    /// </summary>
    /// <param name="bytesSent">The body bytes sent before sending stopped.</param>
    /// <returns>
    /// The line: <c>abort upload</c> for no bytes, else such as
    /// <c>abort upload after having sent 524288 bytes</c>.
    /// </returns>
    internal static string AbortUpload(long bytesSent) =>
        bytesSent == 0
            ? "abort upload"
            : string.Create(CultureInfo.InvariantCulture, $"abort upload after having sent {bytesSent} bytes");

    /// <summary>
    /// The line written before a head's empty line when a final status of <c>300</c> or above
    /// that leads to no resend arrived while the request body was being sent (measured, BL-1527 Notes).
    /// </summary>
    internal const string StopSendingBeforeEndOfSend = "HTTP error before end of send, stop sending";

    /// <summary>
    /// The line written after a response that closes its connection was read while the request
    /// body still waited for <c>100 Continue</c> (measured, BL-5960 Notes).
    /// </summary>
    internal const string DoneReadingStopSending = "we are done reading and this is set to close, stop send";

    /// <summary>
    /// The line written before a head's empty line when a redirect <c>-L</c> follows arrived while
    /// the request body was being sent (measured, BL-1527 Notes).
    /// </summary>
    internal const string KeepSendingToTossAway = "Keep sending data to get tossed away";

    /// <summary>
    /// Formats the line written after <see cref="NeedToRewindUpload" /> when the redirect's status
    /// line arrived while the request body was being sent (measured, BL-1527 Notes).
    /// </summary>
    /// <param name="knownLength">The body's length, or <see langword="null" /> for a body of unknown length.</param>
    /// <param name="bytesSent">The body bytes sent before sending stopped.</param>
    /// <returns>The line, such as <c>close instead of sending 1441947 more bytes</c>.</returns>
    internal static string CloseInsteadOfSending(long? knownLength, long bytesSent) =>
        knownLength is { } length
            ? string.Create(CultureInfo.InvariantCulture, $"close instead of sending {length - bytesSent} more bytes")
            : "close instead of sending unknown amount of more bytes";

    /// <summary>
    /// Formats the line written once a request's whole body has been sent.
    /// </summary>
    /// <param name="bytesSent">The body bytes sent, chunk framing included.</param>
    /// <returns>The line, such as <c>upload completely sent off: 2 bytes</c>.</returns>
    internal static string UploadSent(long bytesSent) =>
        string.Create(CultureInfo.InvariantCulture, $"upload completely sent off: {bytesSent} bytes");

    /// <summary>
    /// Formats curl 8.18.0's line for a body sent on an HTTP/2 stream whose response had already
    /// ended, which that send closes (measured, BL-5972 Notes).
    /// </summary>
    /// <param name="streamId">The stream's identifier.</param>
    /// <returns>The line, such as <c>stream 1 closed</c>.</returns>
    internal static string StreamClosed(int streamId) =>
        string.Create(CultureInfo.InvariantCulture, $"stream {streamId} closed");

    /// <summary>
    /// Formats the line for a connection left open for another transfer.
    /// </summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <param name="host">The host the connection was opened to; an IPv6 address is written in brackets.</param>
    /// <param name="port">The port the connection was opened to.</param>
    /// <returns>The line, such as <c>Connection #0 to host 127.0.0.1:18231 left intact</c>.</returns>
    internal static string LeftIntact(long connectionNumber, string host, int port)
    {
        var shown = host.Contains(':') && !host.StartsWith('[') ? $"[{host}]" : host;
        return string.Create(CultureInfo.InvariantCulture, $"Connection #{connectionNumber} to host {shown}:{port} left intact");
    }

    /// <summary>
    /// Formats the line for a connection closed because its response did not let it persist.
    /// </summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The line, such as <c>shutting down connection #0</c>.</returns>
    internal static string ShuttingDown(long connectionNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"shutting down connection #{connectionNumber}");

    /// <summary>
    /// Formats the line for a connection closed because its transfer failed.
    /// </summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The line, such as <c>closing connection #0</c>.</returns>
    internal static string Closing(long connectionNumber) =>
        string.Create(CultureInfo.InvariantCulture, $"closing connection #{connectionNumber}");

    /// <summary>
    /// Formats the line written before a request is sent again on a fresh connection.
    /// </summary>
    /// <param name="url">The URL the request is sent to.</param>
    /// <param name="encoding">The command-line text encoding the URL was typed in.</param>
    /// <returns>The line, such as <c>Issue another request to this URL: 'http://127.0.0.1:18240/b'</c>.</returns>
    internal static string IssueAnotherRequest(CurlUrl url, Encoding encoding) =>
        $"Issue another request to this URL: '{HttpUrlText.Origin(url)}{HttpUrlText.Path(url, encoding)}{HttpUrlText.Query(url)}'";
}
