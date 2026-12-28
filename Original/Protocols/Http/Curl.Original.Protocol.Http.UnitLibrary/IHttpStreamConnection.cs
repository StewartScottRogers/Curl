using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// One HTTP/2 or HTTP/3 request stream presented as the connection an HTTP/1.1 exchange runs
/// on (<see cref="Http2StreamConnection" />, <see cref="Http3StreamConnection" />): the first
/// write is the request head, later writes the body; reads give each response head as curl's
/// own HTTP/2 and HTTP/3 layers write it, then the body, then zero once the stream has ended.
/// </summary>
internal interface IHttpStreamConnection : IConnection
{
    /// <summary>
    /// Gets the response's trailers as header lines with no empty line after them, empty
    /// until the trailing field section has been read.
    /// </summary>
    ReadOnlyMemory<byte> TrailerBytes { get; }

    /// <summary>
    /// Ends the request stream once its body has been written, unless it has ended already or
    /// the response has ended.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the stream's end is sent.</returns>
    ValueTask EndRequestAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Reads the rest of the stream, dropping any body bytes past the body, so trailers that
    /// follow a body framed by its Content-Length are read.
    /// </summary>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <returns>A task that completes when the stream has ended.</returns>
    ValueTask ReadToEndAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Takes the count of body bytes the last write did not send because the server ended the upload (HTTP/3 STOP_SENDING,
    /// an HTTP/2 response that ended the stream), so the body writer does not count them as sent.
    /// </summary>
    /// <returns>The bytes not sent, 0 when the write went out whole.</returns>
    long TakeBodyBytesNotSent();

    /// <summary>Gets a value indicating whether the stream failed while the body was sent, which a read of the response tells once what came before is read.</summary>
    bool IsFailureWaiting { get; }

    /// <summary>Gets how many 1xx heads have been received.</summary>
    int InterimHeadsReceived { get; }

    /// <summary>
    /// Gets or sets what is called while the body is sent, before each wait for the peer, whichever read took the frames that
    /// have arrived by then; it may read this stream as far as they go. By default nothing.
    /// </summary>
    Func<CancellationToken, ValueTask> FrameTakenWhileSending { get; set; }

    /// <summary>
    /// Gets or sets the turns the upload and the response's reading take once a final status under 300 arrived while the
    /// upload is held up, which hands the response to its reader (<see cref="HttpUploadTurns.HandOver" />), as curl 8.24.0
    /// writes it when it arrives (measured, BL-7428 Notes); <see langword="null" />, the default, leaves it until the upload ends.
    /// </summary>
    HttpUploadTurns? Turns { get; set; }

    /// <summary>
    /// Takes the frames that arrive while <c>--limit-rate</c> or a read of the body's source, <paramref name="held" />, keeps
    /// the upload waiting, until that is over, something stops the upload, or a final status under 300 hands the response to
    /// its reader (<see cref="Turns" />), as curl 8.24.0 reads the response meanwhile (measured, BL-7441 Notes).
    /// </summary>
    /// <param name="held">What keeps the upload waiting; it is not awaited to its end when something stops the upload.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns><see langword="true" /> when nothing more of the body is sent.</returns>
    /// <exception cref="HttpTransferException">The stream failed before any response head (exit 16, 18, 56 or 92).</exception>
    ValueTask<bool> IsStoppedWhileWaitingAsync(Task held, CancellationToken cancellationToken);

    /// <summary>
    /// Fails, once the upload beside the response has ended, with a failure the upload met after the response had ended,
    /// which no read of the response reports.
    /// </summary>
    /// <exception cref="HttpTransferException">The stream failed (exit 18, 56 or 92).</exception>
    void ThrowFailureAfterUpload();
}
