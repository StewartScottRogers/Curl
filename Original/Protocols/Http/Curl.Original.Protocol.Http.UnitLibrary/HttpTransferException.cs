using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Ends an HTTP transfer early with the curl exit code and message the transfer reports.
/// Thrown while a response is read and caught by the handler that turns it into a
/// <see cref="TransferResult" />; it never leaves this library.
/// </summary>
/// <param name="exitCode">The curl exit code the transfer reports.</param>
/// <param name="message">The message curl prints for the failure.</param>
internal sealed class HttpTransferException(CurlExitCode exitCode, string message)
    : Exception(message)
{
    /// <summary>
    /// Gets the curl exit code the transfer reports.
    /// </summary>
    internal CurlExitCode ExitCode { get; } = exitCode;

    /// <summary>
    /// Gets a value indicating whether the server refused the request's stream, so the handler
    /// may send it again on a new connection: an HTTP/3 stream reset with
    /// <c>H3_REQUEST_REJECTED</c> (ADR-0187), or an HTTP/2 stream reset with
    /// <c>REFUSED_STREAM</c> or left unprocessed by a GOAWAY (BL-3560). Any <c>-v</c> line that
    /// reports the refusal is among <see cref="InfoLines" />.
    /// </summary>
    internal bool IsStreamRefused { get; init; }

    /// <summary>
    /// Gets a value indicating whether the server reset the request's HTTP/2 stream with
    /// <c>HTTP_1_1_REQUIRED</c>, so the handler sends it again over HTTP/1.1 on a new
    /// connection, as curl 8.18.0 with nghttp2 does (CGR-032).
    /// </summary>
    internal bool RequiresHttp11 { get; init; }

    /// <summary>
    /// Gets a value indicating whether the failure ended only the request's HTTP/2 or HTTP/3
    /// stream - the server reset it (CGR-140, BL-5997) - so its connection stays open for the
    /// next transfer, as curl 8.18.0 with nghttp2 and ngtcp2 leaves a multiplexed connection
    /// intact after one stream fails, or a held HTTP/2 body sent after the response had ended
    /// the stream (BL-5972), or SSPI refused a Digest challenge before the retry was sent (BL-7147).
    /// </summary>
    internal bool LeavesConnectionIntact { get; init; }

    /// <summary>
    /// Gets the <c>-v</c> lines the handler reports for the failure, in order, once the head
    /// lines it holds are reported; none by default. Too many response headers reports its
    /// message, and among a chunked body's trailers also
    /// <see cref="HttpTransferMessages.ChunkedStreamReadFailed" /> after it (measured, BL-1448 Notes).
    /// </summary>
    internal IReadOnlyList<string> InfoLines { get; init; } = [];

    /// <summary>
    /// Gets the header of the TLS record curl's build makes for the write the ended connection refuses, reported after
    /// <see cref="InfoLines" />, or <see langword="null" /> for none (BL-7604).
    /// </summary>
    internal TlsMessageEvent? RefusedSendRecordHeader { get; init; }

    /// <summary>Gets the <c>-v</c> lines of the write the ended connection refuses, reported after its record's header.</summary>
    internal IReadOnlyList<string> RefusedSendLines { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the failure was found only after every byte the response's framing declared
    /// had arrived, so curl keeps the connection as after a success (measured with curl 8.24.0, STD-564).
    /// </summary>
    internal bool BodyReceivedWhole { get; init; }

    /// <summary>
    /// Gets the head bytes accepted before the failure, which the handler writes to the header
    /// output before it fails, as libcurl 8.22.0 writes each header line once it accepts it
    /// (upstream test580, BL-2587); none by default. The head reader sets it on a failure among
    /// the header lines or after a 1xx head (upstream tests 158 and 415, BL-2867).
    /// </summary>
    internal byte[] HeadBytesBeforeFailure { get; set; } = [];

    /// <summary>
    /// Gets or sets how many bytes of the heads the header output took before the line whose write failed (exit 23);
    /// zero by default.
    /// </summary>
    internal int HeadBytesWrittenBeforeFailure { get; set; }

    /// <summary>
    /// Gets or sets how many headers of a 1xx head were written before the line whose write failed, which are the ones
    /// curl 8.24.0 counts (BL-7419); <see langword="null" />, the default, for any other failure.
    /// </summary>
    internal int? InformationalHeadersWritten { get; set; }

    /// <summary>
    /// Gets or sets the status line of the head the failure cut short, or <see langword="null" /> when it came
    /// before one: libcurl 8.22.0 still reports that response's code and version, and the bytes of
    /// <see cref="HeadBytesBeforeFailure" /> as its header size, after a failure among its header lines (BL-3195).
    /// </summary>
    internal HttpStatusLine? StatusLineBeforeFailure { get; set; }

    /// <summary>
    /// Gets or sets how many response headers the transfer had stored when the failure cut the head short, counting the
    /// whole header lines of the failed head, which curl 8.18.0 has already stored and so counts in <c>%{num_headers}</c>
    /// (BL-3979); zero by default.
    /// </summary>
    internal int HeadersStoredBeforeFailure { get; set; }

    /// <summary>
    /// Gets or sets the header lines of the complete 401 or 407 head whose challenge the authenticator could not answer, which
    /// curl keeps and <c>%{num_headers}</c> counts after exit 94 (BL-5331); <see langword="null" /> by default.
    /// </summary>
    internal IReadOnlyList<KeyValuePair<string, string>>? AnsweredHeadersBeforeFailure { get; set; }

    /// <summary>
    /// Gets or sets the <c>Content-Type</c> of the 1xx head a failure came after, which libcurl 8.22.0 still reports as
    /// <c>CURLINFO_CONTENT_TYPE</c> (BL-3301); <see langword="null" /> by default.
    /// </summary>
    internal string? ContentTypeBeforeFailure { get; set; }

    /// <summary>
    /// Gets the operating system's error number of the socket error that failed a receive, the
    /// transfer's <c>CURLINFO_OS_ERRNO</c> as libcurl 8.22.0 sets it after a failed receive on a kept
    /// connection (BL-3329): the Winsock code on Windows (10054 or 10053), <c>errno</c> elsewhere;
    /// <c>0</c> when no socket error failed it.
    /// </summary>
    internal long OsErrno { get; init; }

    /// <summary>
    /// Gets or sets the <c>-v</c> lines curl writes after the line of a body's failure: the chunked decoder's own
    /// for anything that failed beneath it (BL-7668) and zlib's end of stream (BL-7676); empty by default.
    /// </summary>
    internal IReadOnlyList<string> LinesAfterBodyFailure { get; set; } = [];

    /// <summary>
    /// Builds a failure whose <paramref name="message" /> curl's <c>failf</c> also writes as a <c>-v</c> line (STD-453).
    /// </summary>
    /// <param name="exitCode">The curl exit code the transfer reports.</param>
    /// <param name="message">The message curl prints for the failure, and as the <c>-v</c> line.</param>
    /// <returns>The failure.</returns>
    internal static HttpTransferException Failf(CurlExitCode exitCode, string message) =>
        new(exitCode, message) { InfoLines = [message] };

    /// <summary>
    /// Builds the failure of a receive that threw <paramref name="exception" />, exit 56 unless a
    /// <see cref="MissingCloseNotifyException" /> names another code, carrying
    /// the message <see cref="HttpTransferMessages.ReceiveFailure" /> words and the socket error's
    /// operating system error number. The message of an HTTP/2 proxy tunnel's end is a <c>-v</c> line too (STD-523).
    /// </summary>
    /// <param name="exception">The failure the receive threw.</param>
    /// <returns>The failure.</returns>
    internal static HttpTransferException OfReceiveFailure(IOException exception)
    {
        Exception? current = exception;
        while (current is not null and not SocketException)
        {
            current = current.InnerException;
        }

        return new HttpTransferException(ReceiveExitCode(exception), HttpTransferMessages.ReceiveFailure(exception))
        {
            OsErrno = (current as SocketException)?.NativeErrorCode ?? 0,
            InfoLines = ReceiveInfoLines(exception),
        };
    }

    private static IReadOnlyList<string> ReceiveInfoLines(IOException exception) => exception switch
    {
        HttpProxyTunnelEndedException { CurlMessage: { } tunnelEnd } => [tunnelEnd],
        IReceiveFailureVerboseLines failure => failure.VerboseLines,
        _ => [],
    };

    private static CurlExitCode ReceiveExitCode(IOException exception) =>
        exception is MissingCloseNotifyException tlsFailure ? tlsFailure.ExitCode : CurlExitCode.RecvError;
}
