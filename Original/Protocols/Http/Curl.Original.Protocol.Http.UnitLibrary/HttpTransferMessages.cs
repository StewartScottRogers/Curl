using System.Globalization;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Every failure message sending an HTTP/1.x or HTTP/2 request body or reading a response head or
/// body reports, as curl 8.21.0 prints it. Each was measured against a loopback server
/// (BL-169, BL-170, BL-171, BL-174, BL-175, BL-176, BL-178, BL-180, BL-658) except <see cref="ReceiveFailed" /> and
/// <see cref="SendFailed" />, which are the texts <c>curl_easy_strerror</c> gives exits 56 and
/// 55.
/// </summary>
internal static class HttpTransferMessages
{
    /// <summary>
    /// The exit 1 message for a response whose first bytes cannot begin <c>HTTP/</c>.
    /// </summary>
    internal const string Http09NotAllowed = "Received HTTP/0.9 when not allowed";

    /// <summary>
    /// The <c>-v</c> line curl 8.23.0 writes after the whole first line of a reply it refuses as HTTP/0.9 (STD-396).
    /// </summary>
    internal const string InvalidResponseHeader = "Invalid response header";

    /// <summary>
    /// The <c>-v</c> line curl 8.22.0's <c>add_last_chunk</c> writes for a trailer line from
    /// <c>CURLOPT_TRAILERFUNCTION</c> whose first colon is not followed by a space, which it skips
    /// (read from upstream's <c>lib/http_chunks.c</c>, BL-2475).
    /// </summary>
    internal const string MalformattedTrailer = "Malformatted trailing header, skipping trailer";

    /// <summary>
    /// The exit 1 message for an <c>HTTP/1</c> status line that is not <c>HTTP/1.0</c> or
    /// <c>HTTP/1.1</c> followed by a blank and three digits.
    /// </summary>
    internal const string UnsupportedHttp1Subversion = "Unsupported HTTP/1 subversion in response";

    /// <summary>
    /// The exit 1 message for an <c>HTTP/</c> status line naming a major version other than
    /// 1, 2 or 3.
    /// </summary>
    internal const string UnsupportedHttpVersion = "Unsupported HTTP version in response";

    /// <summary>
    /// The exit 8 message for an <c>HTTP/2</c> status line over HTTP/1.x (upstream test1704, measured, ADR-2030).
    /// </summary>
    internal const string VersionMismatchFromHttp1ToHttp2 = "Version mismatch (from HTTP/1 to HTTP/2)";

    /// <summary>
    /// The exit 8 message for an <c>HTTP/3</c> status line over HTTP/1.x (measured, ADR-2030).
    /// </summary>
    internal const string VersionMismatchFromHttp1ToHttp3 = "Version mismatch (from HTTP/1 to HTTP/3)";

    /// <summary>
    /// The exit 1 message for a status code below 100.
    /// </summary>
    internal const string UnsupportedResponseCode = "Unsupported response code in HTTP response";

    /// <summary>
    /// The exit 8 message for a header line with no colon, or a continuation line with no
    /// header before it.
    /// </summary>
    internal const string HeaderWithoutColon = "Header without colon";

    /// <summary>
    /// The exit 8 message for an HTTP/1.x status line whose status code has four or more
    /// digits, such as <c>HTTP/1.1 1000 X</c> (curl 8.21.0, measured for BL-1662).
    /// </summary>
    internal const string InvalidStatusLine = "Invalid status line";

    /// <summary>
    /// The exit 8 message for an HTTP/0.9 answer to a HEAD (<c>-I</c>) request, upstream
    /// test1144 (measured against curl 8.18.0 for BL-2005).
    /// </summary>
    internal const string WeirdServerReply = "Weird server reply";

    /// <summary>
    /// The exit 8 message for a head line holding a NUL byte (curl 8.21.0, <c>lib/http.c</c>).
    /// </summary>
    internal const string NulByteInHeader = "NUL byte in header";

    /// <summary>
    /// The exit 8 message for a second non-empty <c>Location</c> header whose value differs
    /// from the first (curl 8.21.0, <c>http_header_l</c>).
    /// </summary>
    internal const string MultipleLocationHeaders = "Multiple Location headers";

    /// <summary>
    /// The exit 8 message for a carriage return inside a head line rather than before its
    /// line feed.
    /// </summary>
    internal const string CarriageReturnInHeader = "Carriage return found in header";

    /// <summary>
    /// The exit 8 message for a head line after the status line that starts with a carriage
    /// return but is not exactly a carriage return and line feed (curl 8.24.0, <c>http_rw_hd</c>).
    /// </summary>
    internal const string InvalidHeaderTermination = "Invalid header termination";

    /// <summary>
    /// The exit 8 message for a Content-Length header that is not a list of equal decimal
    /// numbers, or that disagrees with another Content-Length header.
    /// </summary>
    internal const string InvalidContentLength = "Invalid Content-Length: value";

    /// <summary>
    /// The exit 52 message for a peer that closed before a final status line arrived.
    /// </summary>
    internal const string EmptyReply = "Empty reply from server";

    /// <summary>
    /// The prefix of the exit 56 message for a read a socket error failed, as
    /// <see cref="CurlSocketErrorText" /> words it.
    /// </summary>
    internal const string ReceiveFailurePrefix = "Recv failure: ";

    /// <summary>
    /// The exit 56 message curl falls back to for any other failed read.
    /// </summary>
    internal const string ReceiveFailed = "Failure when receiving data from the peer";

    /// <summary>
    /// The exit 56 message for a stream a GOAWAY with NO_ERROR left unprocessed before its final head,
    /// which the handler sends again on a new connection.
    /// </summary>
    internal const string Http2GoAwayReceiveFailure = ReceiveFailurePrefix + "Connection reset by peer";

    /// <summary>
    /// Gives the exit 56 message for a peer that floods the HTTP/2 session, as curl 8.23.0 words
    /// nghttp2's receive error: <c>nghttp2 recv error -904: Flooding was detected in this HTTP/2
    /// session, and it must be closed</c>, or <c>-905: Too many CONTINUATION frames following a
    /// HEADER frame</c>. The numbers are nghttp2's <c>NGHTTP2_ERR_FLOODED</c> and
    /// <c>NGHTTP2_ERR_TOO_MANY_CONTINUATIONS</c> and the texts its <c>nghttp2_strerror</c>
    /// (nghttp2 1.71 <c>nghttp2_helper.c</c>; curl 8.23.0 <c>http2.c</c> h2_process_pending_input, BL-6517).
    /// </summary>
    /// <param name="error">The receive error, not <see cref="Curl.Http2.Http2ReceiveError.None" />.</param>
    /// <returns>The message.</returns>
    internal static string Http2ReceiveFailed(Curl.Http2.Http2ReceiveError error) => error == Curl.Http2.Http2ReceiveError.Flooded
        ? "nghttp2 recv error -904: Flooding was detected in this HTTP/2 session, and it must be closed"
        : "nghttp2 recv error -905: Too many CONTINUATION frames following a HEADER frame";

    /// <summary>
    /// The exit 56 message for an HTTP/3 field section whose header name or value is longer than
    /// nghttp3 allows: nghttp3 fails the read, curl closes the QUIC connection, and the error its
    /// closing connection then reports is the one curl 8.24.0 prints, <c>ERR_CALLBACK_FAILURE</c>
    /// (curl 8.23.0 printed <c>ERR_CLOSING</c>; BL-6517, BL-6912, STD-501).
    /// </summary>
    internal const string Http3HeaderTooLarge = "ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE";

    /// <summary>
    /// The exit 56 message for an HTTP/3 response body that breaks its head's framing (DATA past
    /// <c>content-length</c>, a body on a 204, a 304 or a response to HEAD, or a stream that ends
    /// short of it): the same closing-connection error as <see cref="Http3HeaderTooLarge" />, since
    /// nghttp3 fails the read the same way (BL-6491, curl 8.24.0 ends it with <c>ERR_CALLBACK_FAILURE</c>).
    /// </summary>
    internal const string Http3MessageFramingBroken = Http3HeaderTooLarge;

    /// <summary>
    /// The exit 16 message for an HTTP/2 connection the peer closed before a response head
    /// arrived (measured, BL-658 Notes).
    /// </summary>
    internal const string Http2FramingError = "Error in the HTTP2 framing layer";

    /// <summary>
    /// The exit 16 message for a peer whose first bytes after the HTTP/2 preface are not a
    /// SETTINGS frame, such as an HTTP/1.1 server answering <c>--http2-prior-knowledge</c>
    /// (measured on nghttp2-built curl 8.18.0, BL-3650 Notes, ADR-0837).
    /// </summary>
    internal const string Http2SettingsExpected = "Remote peer returned unexpected data while we expected SETTINGS frame.  Perhaps, peer does not support HTTP/2 properly.";
    /// <summary>
    /// The <c>-v</c> line curl 8.24.0 writes after <c>Recv failure</c> when a socket error ends an HTTP/2 connection the
    /// server never spoke HTTP/2 on (measured, BL-7582).
    /// </summary>
    internal const string Http2SocketReceiveFailed = "Failed receiving HTTP2 data: 56(Failure when receiving data from the peer)";

    /// <summary>Gives curl's words for a read the socket failed, under TLS or not.</summary>
    /// <param name="exception">The read's failure.</param>
    /// <returns>Its <c>Recv failure: &lt;words&gt;</c>, or <see langword="null" /> for a failure the socket did not report.</returns>
    internal static string? ResetReadFailure(IOException exception) =>
        CurlSocketErrorText.ReceiveFailure(exception) is { } words && words.StartsWith(ReceiveFailurePrefix, StringComparison.Ordinal) ? words : null;

    /// <summary>
    /// Gives curl's <c>-v</c> line for the write a connection refuses after the read it failed with: the read's words,
    /// except that off Windows a connection reset by the peer refuses the write as <c>Broken pipe</c> (measured, BL-7595).
    /// </summary>
    /// <param name="receiveFailure">The read's <c>Recv failure: &lt;words&gt;</c>.</param>
    /// <returns>The line, such as <c>Send failure: Connection was reset</c>.</returns>
    internal static string SendFailureAfter(string receiveFailure)
    {
        string words = receiveFailure[ReceiveFailurePrefix.Length..];
        return "Send failure: " + (words == "Connection reset by peer" ? "Broken pipe" : words);
    }

    /// <summary>
    /// The exit 18 message for an HTTP/2 connection the peer closed part way through a
    /// response body (measured, BL-658 Notes).
    /// </summary>
    internal const string PartialFile = "Transferred a partial file";

    /// <summary>
    /// Formats the exit 92 message for an HTTP/2 stream the peer reset with an error code:
    /// <c>HTTP/2 stream 1 reset by server (error 0x2 INTERNAL_ERROR)</c>, the code in lower-case
    /// hexadecimal as curl 8.23.0's <c>http2_handle_stream_close</c> prints it (BL-6514; curl 8.18.0
    /// printed <c>was not closed cleanly: INTERNAL_ERROR (err 2)</c>, BL-658 Notes).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="errorCode">The RST_STREAM's error code, not NO_ERROR.</param>
    /// <returns>The message.</returns>
    internal static string Http2StreamResetByServer(int streamId, Curl.Http2.Http2ErrorCode errorCode) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/2 stream {streamId} reset by server (error 0x{(uint)errorCode:x} {Http2ErrorName(errorCode)})");

    /// <summary>
    /// Formats the exit 92 message for an HTTP/2 stream a GOAWAY with an error left unprocessed, which curl 8.23.0
    /// closes itself with the GOAWAY's error code (STD-419).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="errorCode">The GOAWAY's error code, not NO_ERROR.</param>
    /// <returns>The message.</returns>
    internal static string Http2StreamResetByCurl(int streamId, Curl.Http2.Http2ErrorCode errorCode) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/2 stream {streamId} reset by curl (error 0x{(uint)errorCode:x} {Http2ErrorName(errorCode)})");

    /// <summary>
    /// Formats the exit 92 message for an HTTP/2 stream the peer reset with NO_ERROR before the
    /// final response head, with the single space curl 8.23.0 prints after <c>getting</c> (8.18.0 printed two)
    /// (measured, BL-3670 Notes).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <returns>The message.</returns>
    internal static string Http2StreamClosedBeforeHead(int streamId) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/2 stream {streamId} was closed cleanly, but before getting all response header fields, treated as error");

    /// <summary>
    /// Formats the exit 16 message for an HTTP/2 connection ended by a protocol error:
    /// <c>nghttp2 shuts down connection with error 1: PROTOCOL_ERROR</c> (measured, BL-658 Notes).
    /// </summary>
    /// <param name="errorCode">The error code of the GOAWAY sent.</param>
    /// <returns>The message.</returns>
    internal static string Http2ShutsDownConnection(Curl.Http2.Http2ErrorCode errorCode) =>
        string.Create(CultureInfo.InvariantCulture, $"nghttp2 shuts down connection with error {(uint)errorCode}: {Http2ErrorName(errorCode)}");

    /// <summary>
    /// Formats the exit 92 message for a PUSH_PROMISE on a connection with push disabled:
    /// <c>[HTTP2] [1] received invalid frame: FRAME[PUSH_PROMISE, len=7, hend=1], error -505:
    /// Protocol error</c> (measured with curl 8.22.0, BL-3912 Notes).
    /// </summary>
    /// <param name="streamId">The stream the PUSH_PROMISE came on.</param>
    /// <param name="payloadLength">The frame's payload length.</param>
    /// <param name="isEndHeaders">Whether the frame carries END_HEADERS.</param>
    /// <returns>The message.</returns>
    internal static string Http2PushPromiseReceivedWithPushDisabled(int streamId, int payloadLength, bool isEndHeaders) =>
        string.Create(CultureInfo.InvariantCulture, $"[HTTP2] [{streamId}] received invalid frame: FRAME[PUSH_PROMISE, len={payloadLength}, hend={(isEndHeaders ? 1 : 0)}], error -505: Protocol error");

    /// <summary>
    /// Formats the exit 8 message for a response head with no <c>:status</c>:
    /// <c>[HTTP2] [1] received invalid frame: FRAME[HEADERS, len=4, hend=1, eos=1], error -532:
    /// Violation in HTTP messaging rule</c> (measured with curl 8.22.0, BL-3912 Notes).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="headerBlockLength">The length of the head's header block.</param>
    /// <param name="isEndStream">Whether the head ended the stream.</param>
    /// <returns>The message.</returns>
    internal static string Http2HeadWithoutStatusReceived(int streamId, int headerBlockLength, bool isEndStream) =>
        Http2MessagingViolationReceived(streamId, Http2HeadersFrame(headerBlockLength, isEndStream));

    /// <summary>
    /// Formats how curl 8.23.0 prints a HEADERS frame in its invalid-frame line:
    /// <c>FRAME[HEADERS, len=4, hend=1, eos=1]</c> (<c>Curl_nghttp2_fr_print</c> in <c>lib/http2.c</c>).
    /// </summary>
    /// <param name="headerBlockLength">The length of the frame's header block.</param>
    /// <param name="isEndStream">Whether the frame ended the stream.</param>
    /// <returns>The frame as curl prints it.</returns>
    internal static string Http2HeadersFrame(int headerBlockLength, bool isEndStream) =>
        string.Create(CultureInfo.InvariantCulture, $"FRAME[HEADERS, len={headerBlockLength}, hend=1, eos={(isEndStream ? 1 : 0)}]");

    /// <summary>
    /// Formats how curl 8.23.0 prints a DATA frame in its invalid-frame line:
    /// <c>FRAME[DATA, len=10, eos=1, padlen=0]</c> (<c>Curl_nghttp2_fr_print</c> in <c>lib/http2.c</c>).
    /// </summary>
    /// <param name="dataLength">The length of the frame's payload.</param>
    /// <param name="isEndStream">Whether the frame ended the stream.</param>
    /// <returns>The frame as curl prints it.</returns>
    internal static string Http2DataFrame(int dataLength, bool isEndStream) =>
        string.Create(CultureInfo.InvariantCulture, $"FRAME[DATA, len={dataLength}, eos={(isEndStream ? 1 : 0)}, padlen=0]");

    /// <summary>
    /// Formats the line curl 8.23.0 prints, and fails the transfer with, when nghttp2 1.71.0 finds
    /// a frame breaks HTTP's messaging rules (a body shorter than its <c>content-length</c>, a head or
    /// trailers in the wrong place): <c>[HTTP2] [1] received invalid frame: FRAME[DATA, len=10, eos=1,
    /// padlen=0], error -532: Violation in HTTP messaging rule</c> (<c>cf_h2_on_invalid_frame_recv</c>;
    /// <c>NGHTTP2_ERR_HTTP_MESSAGING</c> in <c>nghttp2_strerror</c>; BL-6493).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="frame">The frame as <see cref="Http2HeadersFrame" /> or <see cref="Http2DataFrame" /> prints it.</param>
    /// <returns>The message.</returns>
    internal static string Http2MessagingViolationReceived(int streamId, string frame) =>
        Http2InvalidFrameReceived(streamId, frame, -532, "Violation in HTTP messaging rule");

    /// <summary>
    /// Formats the same line for DATA that breaks the head's promise or comes before the head:
    /// nghttp2 1.71.0 fails those with <c>NGHTTP2_ERR_PROTO</c>, <c>error -505: Protocol error</c> (BL-6493).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="frame">The frame as <see cref="Http2DataFrame" /> prints it.</param>
    /// <returns>The message.</returns>
    internal static string Http2ProtocolErrorFrameReceived(int streamId, string frame) =>
        Http2InvalidFrameReceived(streamId, frame, -505, "Protocol error");

    /// <summary>
    /// Formats the same line for a WINDOW_UPDATE that grows a stream's send window past 2^31 - 1:
    /// <c>error -524: Flow control error</c> (STD-423).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="frame">The frame as <see cref="Http2FrameTrace.Describe" /> prints it.</param>
    /// <returns>The message.</returns>
    internal static string Http2FlowControlErrorFrameReceived(int streamId, string frame) =>
        Http2InvalidFrameReceived(streamId, frame, -524, "Flow control error");

    /// <summary>
    /// Formats the same line for a header field nghttp2 rejects, which curl prints after the
    /// field's own <c>Invalid HTTP header field was received</c> line: <c>error -531</c> (BL-6493).
    /// </summary>
    /// <param name="streamId">The stream.</param>
    /// <param name="frame">The frame as <see cref="Http2HeadersFrame" /> prints it.</param>
    /// <returns>The message.</returns>
    internal static string Http2InvalidHeaderFrameReceived(int streamId, string frame) =>
        Http2InvalidFrameReceived(streamId, frame, -531, "Invalid HTTP header field was received");

    private static string Http2InvalidFrameReceived(int streamId, string frame, int nghttp2Error, string nghttp2Text) =>
        string.Create(CultureInfo.InvariantCulture, $"[HTTP2] [{streamId}] received invalid frame: {frame}, error {nghttp2Error}: {nghttp2Text}");

    /// <summary>
    /// The exit 3 message for <c>--http3-only</c> with a URL that is not <c>https://</c>
    /// (measured, ADR-0144).
    /// </summary>
    internal const string Http3NeedsHttps = "HTTP/3 requested for non-HTTPS URL";

    /// <summary>
    /// Why <c>--http3</c> or <c>--http3-only</c> gives up HTTP/3 for an <c>https://</c> URL
    /// through a SOCKS proxy (measured on curl.se's 8.18.0 build, BL-837; unchanged in
    /// 8.21.0, ADR-0187).
    /// </summary>
    internal const string Http3NotOverSocksProxy = "HTTP/3 is not supported over a SOCKS proxy";

    /// <summary>
    /// Why <c>--http3-only</c>, or <c>--http3</c> with an <c>https://</c> URL, gives up HTTP/3
    /// over a Unix domain socket: <c>Curl_conn_may_http3</c> in <c>lib/vquic/vquic.c</c> at
    /// <c>curl-8_21_0</c> (ADR-0187, BL-867), exit 96 for <c>--http3-only</c>.
    /// </summary>
    internal const string Http3NotOverUnixSocket = "HTTP/3 cannot be used over UNIX domain sockets";

    /// <summary>
    /// Formats the message for an HTTP/3 request stream the server reset, exit 95 before any
    /// body byte arrived and exit 18 after: <c>HTTP/3 stream 0 reset by server (error 0x10c
    /// REQUEST_CANCELLED)</c> (<c>cf-ngtcp2.c</c> at <c>curl-8_21_0</c>, ADR-0187).
    /// </summary>
    /// <param name="streamId">The QUIC stream ID.</param>
    /// <param name="errorCode">The application error code the reset carried.</param>
    /// <returns>The message.</returns>
    internal static string Http3StreamReset(long streamId, long errorCode) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/3 stream {streamId} reset by server (error 0x{errorCode:x} {Http3ErrorName(errorCode)})");

    /// <summary>
    /// The exit 55 message for an HTTP/3 request stream the QUIC connection cannot open, as
    /// <c>h3_stream_open</c> in <c>cf-ngtcp2.c</c> at <c>curl-8_21_0</c> reports a failing
    /// <c>ngtcp2_conn_open_bidi_stream</c> (ADR-0187, ADR-0245).
    /// </summary>
    internal const string Http3CannotOpenBidiStreams = "cannot open bidi streams";

    /// <summary>
    /// Formats the <c>-v</c> line for an HTTP/3 request stream the server reset with
    /// <c>H3_REQUEST_REJECTED</c>: <c>HTTP/3 stream 0 refused by server, try again on a new
    /// connection</c> (<c>cf-ngtcp2.c</c> at <c>curl-8_21_0</c>, ADR-0187).
    /// </summary>
    /// <param name="streamId">The QUIC stream ID.</param>
    /// <returns>The line.</returns>
    internal static string Http3StreamRefused(long streamId) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/3 stream {streamId} refused by server, try again on a new connection");

    /// <summary>
    /// Formats the exit 56 message for a request refused once more after curl's own retries on
    /// a new connection ran out: <c>Connection died, tried 5 times before giving up</c>
    /// (<c>Curl_retry_request</c>, ADR-0187).
    /// </summary>
    /// <param name="retries">The retries run.</param>
    /// <returns>The message.</returns>
    internal static string ConnectionDiedGivingUp(int retries) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection died, tried {retries} times before giving up");

    /// <summary>
    /// The exit 65 message for a <c>-T</c> upload that must be sent again but cannot seek back to
    /// its start, such as stdin: curl 8.21.0's <c>cr_in_rewind</c> (<c>lib/sendf.c</c>) fails with
    /// it when the tool's seek callback answers <c>CURL_SEEKFUNC_CANTSEEK</c>, which is 2 (ADR-0279).
    /// </summary>
    internal const string UploadSeekFailed = IRewindableUpload.SeekFailedMessage;

    /// <summary>
    /// The <c>-v</c> line curl 8.21.0's <c>Curl_client_start</c> (<c>lib/sendf.c</c>) writes after
    /// <see cref="UploadSeekFailed" />, naming its file reader and exit 65 (ADR-0279).
    /// </summary>
    internal const string UploadReaderRewindFailed = IUploadRewinder.ReaderRewindFailedLine;

    /// <summary>
    /// Gives an HTTP/3 error code's name as <c>vquic_h3_err_str</c> gives it at
    /// <c>curl-8_21_0</c>: the RFC 9114 name without its <c>H3_</c> prefix, <c>NO_ERROR</c> for
    /// a reserved greasing code (<c>0x21 + 0x1f * N</c>) and <c>unknown</c> for any other.
    /// </summary>
    private static string Http3ErrorName(long errorCode) =>
        errorCode switch
        {
            >= 0x100 and <= 0x110 => Http3ErrorNames[errorCode - 0x100],
            >= 0x21 when (errorCode - 0x21) % 0x1f == 0 => Http3ErrorNames[0],
            _ => "unknown",
        };

    private static readonly string[] Http3ErrorNames =
    [
        "NO_ERROR", "GENERAL_PROTOCOL_ERROR", "INTERNAL_ERROR", "STREAM_CREATION_ERROR", "CLOSED_CRITICAL_STREAM",
        "FRAME_UNEXPECTED", "FRAME_ERROR", "EXCESSIVE_LOAD", "ID_ERROR", "SETTINGS_ERROR", "MISSING_SETTINGS",
        "REQUEST_REJECTED", "REQUEST_CANCELLED", "REQUEST_INCOMPLETE", "MESSAGE_ERROR", "CONNECT_ERROR",
        "VERSION_FALLBACK",
    ];

    /// <summary>
    /// Formats the exit 95 message for an HTTP/3 request stream that ended before the final
    /// response head (<c>curl_ngtcp2.c</c>, ADR-0144 section 7).
    /// </summary>
    /// <param name="streamId">The QUIC stream ID.</param>
    /// <returns>The message.</returns>
    internal static string Http3StreamClosedBeforeHead(long streamId) =>
        string.Create(CultureInfo.InvariantCulture, $"HTTP/3 stream {streamId} was closed cleanly, but before getting all response header fields, treated as error");

    /// <summary>
    /// Formats the exit 56 message for HTTP/3 or QPACK bytes the server sent that break RFC 9114
    /// or RFC 9204, as curl reports nghttp3's refusal: <c>nghttp3_conn_read_stream returned
    /// error: ERR_H3_FRAME_UNEXPECTED</c> (<c>curl_ngtcp2.c</c>, ADR-0172).
    /// </summary>
    /// <param name="errorName">nghttp3's name for the error, such as <c>ERR_H3_FRAME_ERROR</c>.</param>
    /// <returns>The message.</returns>
    internal static string Http3ReadStreamFailed(string errorName) =>
        $"nghttp3_conn_read_stream returned error: {errorName}";

    /// <summary>Gives an HTTP/2 error code's name as curl prints it (<see cref="Curl.Http2.Http2ErrorCodeName.Of" />).</summary>
    internal static string Http2ErrorName(Curl.Http2.Http2ErrorCode errorCode) => Curl.Http2.Http2ErrorCodeName.Of(errorCode);

    /// <summary>
    /// The exit 100 message for one head line, or one header with its continuation lines
    /// folded in, of <see cref="HttpLineReader.MaximumLineLength" /> bytes or more.
    /// </summary>
    internal const string LineTooLarge = "A value or data field grew larger than allowed";

    /// <summary>
    /// The exit 56 message for an HTTP/2 response head field whose written line reaches
    /// <see cref="HttpLineReader.MaximumLineLength" /> bytes: curl 8.23.0 refuses it as nghttp2 hands it on,
    /// with the exit 100 text inside (STD-427, BL-6651).
    /// </summary>
    internal const string Http2HeaderLineTooLarge = "Error receiving HTTP2 header: 100(" + LineTooLarge + ")";

    /// <summary>
    /// The exit 100 message, also written as an info line, for a request head of
    /// <see cref="HttpRequestHeadFormatter.MaximumRequestHeadLength" /> bytes or more, which
    /// curl 8.22.0 refuses before sending a byte (measured, BL-2167).
    /// </summary>
    internal const string RequestTooLarge = "HTTP request too large";

    /// <summary>
    /// The exit 100 message for a response header past
    /// <see cref="HttpResponseHeadReader.MaximumHeaderCount" />.
    /// </summary>
    internal const string TooManyResponseHeaders = "Too many response headers, 5000 is max";

    /// <summary>
    /// The exit 56 message for a chunk size of more than
    /// <see cref="HttpChunkedDecoder.MaximumSizeDigits" /> hexadecimal digits.
    /// </summary>
    internal const string ChunkSizeTooLong = "chunk hex-length longer than 17";

    /// <summary>
    /// The exit 56 message for a byte other than a carriage return or line feed after a
    /// chunk's data, or a carriage return inside a trailer line rather than before its line
    /// feed.
    /// </summary>
    internal const string MalformedChunkedEncoding = "Malformed encoding found in chunked-encoding";

    /// <summary>
    /// The <c>-v</c> line curl 8.22.0 writes after <see cref="ChunkSizeTooLong" /> (measured, BL-3952).
    /// </summary>
    internal const string TooLongHexadecimalNumberInChunkedEncoding = "Too long hexadecimal number in chunked-encoding";

    /// <summary>
    /// The <c>-v</c> line curl 8.22.0 writes after a chunk size that is not hexadecimal or does not
    /// fit 63 bits (measured, BL-3952).
    /// </summary>
    internal const string IllegalHexadecimalSequenceInChunkedEncoding = "Illegal or missing hexadecimal sequence in chunked-encoding";

    /// <summary>
    /// Whether <paramref name="message" /> is the exit 18 text of a Content-Length body the peer left short.
    /// </summary>
    internal static bool IsBodyBytesMissing(string message) =>
        message.StartsWith("end of response with ", StringComparison.Ordinal);

    /// <summary>
    /// Whether <paramref name="message" /> is a content-decoding failure curl's zlib wrapper words
    /// (<c>Error while processing content unencoding: ...</c>).
    /// </summary>
    internal static bool IsContentUnencodingError(string message) =>
        message.StartsWith("Error while processing content unencoding", StringComparison.Ordinal);

    /// <summary>
    /// The <c>-v</c> line curl 8.22.0 writes after the failf line of a chunk size that is not
    /// hexadecimal, does not fit, or is too long; <see langword="null" /> for any other message.
    /// </summary>
    internal static string? ChunkSizeFollowUpLine(string message) =>
        message == ChunkSizeTooLong
            ? TooLongHexadecimalNumberInChunkedEncoding
            : message.StartsWith("chunk hex-length char not a hex digit", StringComparison.Ordinal)
                || message.StartsWith("invalid chunk size", StringComparison.Ordinal)
                ? IllegalHexadecimalSequenceInChunkedEncoding
                : null;

    /// <summary>
    /// The exit 100 message for a trailer line of
    /// <see cref="HttpChunkedDecoder.MaximumTrailerLineLength" /> bytes or more once its
    /// carriage return and line feed are added.
    /// </summary>
    internal const string TrailerTooLarge = "Out of memory in chunked-encoding";

    /// <summary>
    /// The exit 18 message for a peer that closed before a chunked body's last chunk and
    /// trailers were whole.
    /// </summary>
    internal const string ChunkedBodyIncomplete = "transfer closed with outstanding read data remaining";

    /// <summary>
    /// The exit 61 message for a Content-Encoding coding <c>--compressed</c> does not decode.
    /// </summary>
    internal const string UnrecognizedContentEncoding = "Unrecognized content encoding type";

    /// <summary>
    /// The exit 61 message for a <c>gzip</c> body whose first two bytes are neither a gzip
    /// nor a zlib header.
    /// </summary>
    internal const string IncorrectHeaderCheck = "Error while processing content unencoding: incorrect header check";

    /// <summary>
    /// The exit 61 message for a gzip or zlib header that names a compression method other
    /// than deflate.
    /// </summary>
    internal const string UnknownCompressionMethod = "Error while processing content unencoding: unknown compression method";

    /// <summary>
    /// The exit 61 message for a <c>deflate</c> body without a zlib header whose first raw
    /// block has the reserved block type: zlib's text (BL-1810).
    /// </summary>
    internal const string InvalidBlockType = "Error while processing content unencoding: invalid block type";

    /// <summary>
    /// The exit 61 message for a <c>deflate</c> body without a zlib header whose first raw
    /// block is a stored block whose length and its complement disagree: zlib's text, what
    /// curl 8.21.0 says for upstream test223's broken deflate header (BL-1810).
    /// </summary>
    internal const string InvalidStoredBlockLengths = "Error while processing content unencoding: invalid stored block lengths";

    /// <summary>
    /// The exit 61 message for a <c>deflate</c> body without a zlib header whose first block is dynamic
    /// and declares more than 286 length or 30 distance symbols: zlib's text (CGR-200, BL-3729).
    /// </summary>
    internal const string TooManyLengthOrDistanceSymbols = "Error while processing content unencoding: too many length or distance symbols";

    /// <summary>
    /// The exit 61 message for a <c>deflate</c> body without a zlib header whose first block is dynamic
    /// and whose code of code lengths is over-subscribed or incomplete: zlib's text, what curl 8.22.0
    /// says for text sent as <c>deflate</c> (CGR-200, BL-3729).
    /// </summary>
    internal const string InvalidCodeLengthsSet = "Error while processing content unencoding: invalid code lengths set";

    /// <summary>
    /// The exit 61 message for a dynamic block whose code lengths repeat a length before the
    /// first, or run past the symbol counts: zlib's text (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidBitLengthRepeat = "Error while processing content unencoding: invalid bit length repeat";

    /// <summary>
    /// The exit 61 message for a dynamic block that gives the end-of-block symbol no code: zlib's
    /// text (STD-208, BL-6018).
    /// </summary>
    internal const string MissingEndOfBlock = "Error while processing content unencoding: invalid code -- missing end-of-block";

    /// <summary>
    /// The exit 61 message for a dynamic block whose literal/length code is over-subscribed or
    /// incomplete: zlib's text (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidLiteralLengthsSet = "Error while processing content unencoding: invalid literal/lengths set";

    /// <summary>
    /// The exit 61 message for a dynamic block whose distance code is over-subscribed or
    /// incomplete: zlib's text (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidDistancesSet = "Error while processing content unencoding: invalid distances set";

    /// <summary>
    /// The exit 61 message for compressed data that reads a literal/length code no symbol has:
    /// zlib's text (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidLiteralLengthCode = "Error while processing content unencoding: invalid literal/length code";

    /// <summary>
    /// The exit 61 message for compressed data that reads a distance code no symbol has: zlib's
    /// text (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidDistanceCode = "Error while processing content unencoding: invalid distance code";

    /// <summary>
    /// The exit 61 message for compressed data that copies from further back than it has
    /// decoded: zlib's text, what curl 8.22.0 and 8.18.0 say for a corrupt raw deflate body
    /// (STD-208, BL-6018).
    /// </summary>
    internal const string InvalidDistanceTooFarBack = "Error while processing content unencoding: invalid distance too far back";

    /// <summary>
    /// The exit 61 message for a gzip member whose CRC-32, or a zlib stream whose Adler-32,
    /// does not match the bytes it decoded to: zlib's text (CGR-071, BL-3600).
    /// </summary>
    internal const string IncorrectDataCheck = "Error while processing content unencoding: incorrect data check";

    /// <summary>
    /// The exit 61 message for a gzip member whose CRC-32 matches but whose size does not:
    /// zlib's text (CGR-071, BL-3600).
    /// </summary>
    internal const string IncorrectLengthCheck = "Error while processing content unencoding: incorrect length check";

    /// <summary>
    /// The exit 61 message for any other corrupt encoded body: measured for <c>br</c>, and
    /// the text <c>curl_easy_strerror</c> gives exit 61, used for corrupt <c>gzip</c> and
    /// <c>deflate</c> data too because the BCL does not report zlib's own text (ADR-0031).
    /// </summary>
    internal const string BadContentEncoding = "Unrecognized or bad HTTP Content or Transfer-Encoding";

    /// <summary>The exit 61 message for a gzip body that ends before its stream does (curl 8.24.0, BL-6838).</summary>
    internal const string GzipStreamEndedBeforeCompletion = "Gzip stream ended before completion";

    /// <summary>The exit 61 message for a deflate body that ends before its stream does (curl 8.24.0, BL-6838).</summary>
    internal const string DeflateStreamEndedBeforeCompletion = "Deflate stream ended before completion";

    /// <summary>The exit 61 message for a Brotli body that ends before its stream does (curl 8.24.0, BL-6838).</summary>
    internal const string BrotliStreamEndedBeforeCompletion = "Brotli stream ended before completion";

    /// <summary>The exit 61 message for a Zstandard body that ends before its frame does (curl 8.24.0, BL-6838).</summary>
    internal const string ZstdStreamEndedBeforeCompletion = "Zstd stream ended before completion";

    /// <summary>
    /// The exit 23 message for a <c>--compressed</c> body with bytes after the end of its
    /// gzip, zlib or Brotli stream (measured, BL-281 Notes).
    /// </summary>
    internal const string ReceivedDataWriteFailed = "Failed writing received data to disk/application";

    /// <summary>
    /// The exit 23 message for a <c>--compressed</c> gzip body whose first member is followed,
    /// in the same read, by the two bytes that start another gzip member, <c>1F 8B</c>
    /// (measured with curl 8.22.0, upstream test2305, BL-2169 Notes).
    /// </summary>
    internal const string MultiMemberGzipNotSupported = "Multi-member gzip response not supported";

    /// <summary>
    /// The message for a decoded chunked body whose decoding failure has none of its own: exit
    /// 23 for bytes after the end of its gzip, zlib or Brotli stream (measured, BL-365 Notes),
    /// exit 61 where the body would otherwise fail with <see cref="BadContentEncoding" />
    /// (measured, BL-6114 Notes). Also a <c>-v</c> line after
    /// <see cref="TooManyResponseHeaders" /> among a chunked body's trailers (BL-1448).
    /// </summary>
    internal const string ChunkedStreamReadFailed = "Failed reading the chunked-encoded stream";

    /// <summary>
    /// The exit 33 message for a <c>-C</c> resume the response does not honour.
    /// </summary>
    internal const string ResumeNotSupported = "HTTP server does not seem to support byte ranges. Cannot resume.";

    /// <summary>
    /// The exit 33 message for a <c>-C</c> resume a 416 refuses while its <c>Content-Range</c> gives another size than
    /// the offset (curl 8.24.0, STD-607).
    /// </summary>
    internal const string RemoteSizeDiffersFromOffset = "Cannot resume: remote file size differs from offset";

    /// <summary>
    /// The exit 63 message for a Content-Length over the <c>--max-filesize</c> limit.
    /// </summary>
    internal const string MaximumFileSizeExceeded = "Maximum file size exceeded";

    /// <summary>
    /// The exit 25 message for an HTTP/1.0 request (<c>-0</c>) whose body length is unknown
    /// and that no <c>-H</c> value asks to send chunked (measured, BL-180 Notes).
    /// </summary>
    internal const string ChunkedUploadNeedsHttp11 = "Chunky upload is not supported by HTTP 1.0";

    /// <summary>
    /// The exit 43 message for a <c>-T</c> upload asked to resume with <c>-C</c> (curl 8.23.0, upstream test33).
    /// </summary>
    internal const string UploadCannotBeResumed = "HTTP upload cannot be resumed";

    /// <summary>
    /// Formats the exit 63 message for a body that grew past the <c>--max-filesize</c> limit,
    /// after as many bytes as the limit allows were written.
    /// </summary>
    /// <param name="maxFileSize">The limit.</param>
    /// <param name="received">The body bytes written.</param>
    /// <returns>
    /// The message, such as <c>Exceeded the maximum allowed file size (10) with 10 bytes</c>.
    /// </returns>
    internal static string FileSizeLimitExceeded(long maxFileSize, long received) =>
        string.Create(CultureInfo.InvariantCulture, $"Exceeded the maximum allowed file size ({maxFileSize}) with {received} bytes");

    /// <summary>
    /// The exit 63 message for a <c>--compressed</c> body whose next decoded piece would take
    /// the output past the <c>--max-filesize</c> limit, which curl 8.21.0 prints without
    /// writing that piece (measured, BL-2007).
    /// </summary>
    internal const string DecodedFileSizeLimitExceeded = "Would have exceeded max file size";

    /// <summary>
    /// The generic text of exit 22, which <c>%{errormsg}</c> prints after <c>--fail-with-body</c>
    /// (measured, CGR-214).
    /// </summary>
    internal const string HttpResponseCodeSaidError = "HTTP response code said error";

    /// <summary>
    /// Formats the exit 22 message for a final status of 400 or above under <c>-f</c> or
    /// <c>--fail-with-body</c>.
    /// </summary>
    /// <param name="statusCode">The final status code.</param>
    /// <returns>The message, such as <c>The requested URL returned error: 404</c>.</returns>
    internal static string RequestedUrlReturnedError(int statusCode) =>
        string.Create(CultureInfo.InvariantCulture, $"The requested URL returned error: {statusCode}");

    /// <summary>
    /// Formats the exit 47 message for a <c>417</c> resend that would pass the
    /// <c>--max-redirs</c> limit (measured, BL-396 Notes).
    /// </summary>
    /// <param name="maxRedirects">The limit.</param>
    /// <returns>The message, such as <c>Maximum (50) redirects followed</c>.</returns>
    internal static string MaximumRedirectsFollowed(int maxRedirects) =>
        string.Create(CultureInfo.InvariantCulture, $"Maximum ({maxRedirects}) redirects followed");

    /// <summary>
    /// Formats the exit 56 message for a chunk size line that does not start with a
    /// hexadecimal digit.
    /// </summary>
    /// <param name="value">The offending byte.</param>
    /// <returns>The message, such as <c>chunk hex-length char not a hex digit: 0x7a</c>.</returns>
    internal static string ChunkSizeNotHex(byte value) =>
        string.Create(CultureInfo.InvariantCulture, $"chunk hex-length char not a hex digit: 0x{value:x}");

    /// <summary>
    /// Formats the exit 56 message for a chunk size too large for a signed 64-bit integer.
    /// </summary>
    /// <param name="digits">The chunk size's hexadecimal digits, as received.</param>
    /// <returns>The message, such as <c>invalid chunk size: 'FFFFFFFFFFFFFFFF'</c>.</returns>
    internal static string InvalidChunkSize(string digits) => $"invalid chunk size: '{digits}'";

    /// <summary>
    /// Formats the exit 61 message for a Transfer-Encoding header that lists a coding after
    /// <c>chunked</c>.
    /// </summary>
    /// <param name="coding">The coding listed after <c>chunked</c>, as received.</param>
    /// <returns>The message, such as <c>A Transfer-Encoding (gzip) was listed after chunked</c>.</returns>
    internal static string CodingListedAfterChunked(string coding) =>
        $"A Transfer-Encoding ({coding}) was listed after chunked";

    /// <summary>
    /// Formats the exit 61 message for a transfer coding curl was not asked to decode.
    /// </summary>
    /// <param name="coding">The coding, as received.</param>
    /// <returns>The message, such as <c>Unsolicited Transfer-Encoding (gzip) found</c>.</returns>
    internal static string UnsolicitedTransferCoding(string coding) =>
        $"Unsolicited Transfer-Encoding ({coding}) found";

    /// <summary>
    /// The exit 61 message, under <c>--tr-encoding</c>, for a Transfer-Encoding that lists a
    /// coding after <c>chunked</c>, in the same header or a later one (measured, BL-315 Notes).
    /// </summary>
    internal const string ChunkedNotLast = "Reject response due to 'chunked' not being the last Transfer-Encoding";

    /// <summary>
    /// The exit 61 message, under <c>--tr-encoding</c>, for a Transfer-Encoding that lists more
    /// than five codings across its headers (measured, BL-315 Notes).
    /// </summary>
    internal const string TooManyTransferCodings = "Reject response exceeding limit of 5 transfer encodings";

    /// <summary>
    /// The exit 61 message, under <c>--compressed</c>, for a response whose Content-Encoding
    /// headers list more than five codings (measured, BL-364 Notes).
    /// </summary>
    internal const string TooManyContentCodings = "Reject response exceeding limit of 5 content encodings";

    /// <summary>
    /// Formats the exit 56 message for heads whose combined size passed
    /// <see cref="HttpResponseHeadBuilder.MaximumHeadSize" />.
    /// </summary>
    /// <param name="headSize">The combined size of every head line so far.</param>
    /// <returns>The message, such as <c>Too large response headers: 307201 &gt; 307200</c>.</returns>
    internal static string HeadTooLarge(int headSize) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Too large response headers: {headSize} > {HttpResponseHeadBuilder.MaximumHeadSize}");

    /// <summary>
    /// Chooses the exit 56 message for a failed read: the TLS build's own text when the
    /// connection ended without <c>close_notify</c> (ADR-0221),
    /// <c>Recv failure: &lt;words&gt;</c> from <see cref="CurlSocketErrorText" /> when a socket
    /// error failed it (curl 8.21.0, <c>lib/cf-socket.c</c> line 1618), and
    /// <see cref="ReceiveFailed" /> for anything else.
    /// </summary>
    /// <param name="exception">The failure the read threw.</param>
    /// <returns>The message.</returns>
    internal static string ReceiveFailure(IOException exception) =>
        exception is MissingCloseNotifyException
            ? exception.Message
            : CurlSocketErrorText.ReceiveFailure(exception) ?? ReceiveFailed;

    /// <summary>
    /// The exit 55 message curl falls back to for any other failed write: the text
    /// <c>curl_easy_strerror</c> gives exit 55.
    /// </summary>
    internal const string SendFailed = "Failed sending data to the peer";

    /// <summary>
    /// Formats the exit 28 message for a connect that the connect timeout or <c>-m</c> ended
    /// (measured, BL-174 Notes).
    /// </summary>
    /// <param name="elapsedMilliseconds">Milliseconds since this request started.</param>
    /// <returns>The message, such as <c>Connection timed out after 1015 milliseconds</c>.</returns>
    internal static string ConnectionTimedOut(long elapsedMilliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection timed out after {elapsedMilliseconds} milliseconds");

    /// <summary>
    /// Formats the exit 28 message for a connect that <c>--connect-timeout</c> ended, as curl 8.24.0 prints it
    /// (<c>lib/cf-ip-happy.c</c>, BL-6808): not <see cref="ConnectionTimedOut" />, which is what <c>-m</c> ending a connect prints.
    /// </summary>
    /// <param name="elapsedMilliseconds">Milliseconds since this request started.</param>
    /// <returns>The message, such as <c>Connection timeout after 1020 ms</c>.</returns>
    internal static string ConnectionTimeout(long elapsedMilliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection timeout after {elapsedMilliseconds} ms");

    /// <summary>
    /// The exit 28 message for a connect <c>--connect-timeout</c> ended while a proxy's reply to its <c>CONNECT</c> was
    /// awaited (measured with curl 8.24.0, STD-558).
    /// </summary>
    internal const string ProxyConnectTimedOut = "Proxy CONNECT aborted due to timeout";

    /// <summary>
    /// Formats the exit 28 message for a name resolve that a time limit ended (measured, BL-6074).
    /// </summary>
    /// <param name="elapsedMilliseconds">Milliseconds since this request started.</param>
    /// <returns>The message, such as <c>Resolving timed out after 426 milliseconds</c>.</returns>
    internal static string ResolvingTimedOut(long elapsedMilliseconds) =>
        string.Create(CultureInfo.InvariantCulture, $"Resolving timed out after {elapsedMilliseconds} milliseconds");

    /// <summary>The exit 28 text of an upload whose read of standard input gave up when <c>-m</c> passed (measured, curl 8.24.0 on Linux, BL-7549).</summary>
    internal const string TimeoutWasReached = "Timeout was reached";

    /// <summary>The <c>-v</c> line of an upload whose read gave up (measured, curl 8.24.0 on Linux, BL-7549).</summary>
    internal const string OperationAbortedByCallback = "operation aborted by callback";

    /// <summary>
    /// Formats the exit 28 message for a transfer <c>-m</c> ended after it connected
    /// (measured, BL-174 Notes).
    /// </summary>
    /// <param name="elapsedMilliseconds">
    /// Milliseconds since the operation started: the first request of a redirect chain.
    /// </param>
    /// <param name="received">The body bytes received so far.</param>
    /// <param name="expected">
    /// The body's Content-Length when the body being read has one, or <see langword="null" />.
    /// </param>
    /// <returns>
    /// The message, such as <c>Operation timed out after 1008 milliseconds with 5 out of 100
    /// bytes received</c>, or <c>... with 5 bytes received</c> when the size is not known.
    /// </returns>
    internal static string OperationTimedOut(long elapsedMilliseconds, long received, long? expected) =>
        expected is { } size
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Operation timed out after {elapsedMilliseconds} milliseconds with {received} out of {size} bytes received")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Operation timed out after {elapsedMilliseconds} milliseconds with {received} bytes received");

    /// <summary>
    /// Formats the exit 18 message for a peer that closed before the Content-Length body
    /// was whole.
    /// </summary>
    /// <param name="missing">How many body bytes never arrived.</param>
    /// <returns>The message, such as <c>end of response with 7 bytes missing</c>.</returns>
    internal static string BodyBytesMissing(long missing) =>
        string.Create(CultureInfo.InvariantCulture, $"end of response with {missing} bytes missing");

    /// <summary>
    /// Formats the exit 18 message, also its <c>-v</c> line, for a peer that closed among the
    /// final head's headers after a Content-Length curl 8.21.0 acted on (measured, BL-485 Notes).
    /// </summary>
    /// <param name="remaining">How many body bytes the Content-Length still promised.</param>
    /// <returns>The message, such as <c>transfer closed with 5 bytes remaining to read</c>.</returns>
    internal static string TransferClosedWithBytesRemaining(long remaining) =>
        string.Create(CultureInfo.InvariantCulture, $"transfer closed with {remaining} bytes remaining to read");

    /// <summary>
    /// Formats the exit 23 message for an output that stopped accepting body bytes.
    /// </summary>
    /// <param name="passed">The size of the write offered to the output.</param>
    /// <param name="returned">How many bytes of that write the output accepted.</param>
    /// <returns>
    /// The message, such as <c>Failure writing output to destination, passed 16384 returned 0</c>.
    /// </returns>
    internal static string OutputWriteFailed(int passed, int returned) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"Failure writing output to destination, passed {passed} returned {returned}");

    /// <summary>
    /// Formats the exit 23 message for a header write the header output failed.
    /// </summary>
    /// <param name="passed">The size of the header line offered to the output.</param>
    /// <returns>The message, such as <c>client returned ERROR on write of 20 bytes</c>.</returns>
    internal static string ClientReturnedWriteError(int passed) =>
        string.Create(CultureInfo.InvariantCulture, $"client returned ERROR on write of {passed} bytes");

    /// <summary>
    /// Formats the exit 26 message for a request body stream that failed a read, or ended,
    /// before its known length was sent. curl cannot tell the two apart: a failed read ends
    /// its body reader as the end of the stream does.
    /// </summary>
    /// <param name="read">How many body bytes were read before the stream stopped.</param>
    /// <param name="needed">The body's known length.</param>
    /// <returns>
    /// The message, such as <c>client mime read EOF fail, only 207/100207 of needed bytes read</c>.
    /// </returns>
    internal static string BodyStreamEndedEarly(long read, long needed) =>
        string.Create(CultureInfo.InvariantCulture, $"client mime read EOF fail, only {read}/{needed} of needed bytes read");

    /// <summary>
    /// Formats the exit 26 message for a <c>-T</c> upload source that failed a read, or ended,
    /// before its known length was sent (measured, BL-184 Notes).
    /// </summary>
    /// <param name="read">How many upload bytes were read before the source stopped.</param>
    /// <param name="needed">The upload's known length.</param>
    /// <returns>
    /// The message, such as <c>client read function EOF fail, only 65432/100000 of needed bytes read</c>.
    /// </returns>
    internal static string UploadEndedEarly(long read, long needed) =>
        string.Create(CultureInfo.InvariantCulture, $"client read function EOF fail, only {read}/{needed} of needed bytes read");
}
