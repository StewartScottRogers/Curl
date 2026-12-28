using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// One HTTP/2 stream presented as the connection an HTTP/1.1 exchange runs on, as curl
/// 8.21.0's HTTP/2 layer presents it to its HTTP/1 code (BL-658). The first write is the
/// request head <see cref="HttpRequestHeadFormatter" /> formats, sent as a HEADERS block
/// (<see cref="Http2RequestHeaders" />); later writes are the body, sent as DATA within the
/// flow-control windows, the last one ending the stream when the body's length is known.
/// Reads give each response head as <see cref="Http2ResponseHead" /> formats it, then the
/// body's DATA, then zero once the stream has ended; trailers are kept in
/// <see cref="TrailerBytes" />.
/// </summary>
/// <remarks>
/// A 204's <c>content-length</c> other than <c>0</c> is an invalid header field, exit 92, and its
/// <c>content-length: 0</c> is left out of the head (BL-7111).
/// /// Failures are the ones curl reports (measured, BL-658 Notes): a stream the peer resets,
/// or a response with no valid <c>:status</c> or with DATA after an informational head and before its final one, which this client
/// resets with PROTOCOL_ERROR, is exit 92 (DATA before any head at all shuts the connection down, GOAWAY PROTOCOL_ERROR, exit 16, STD-481); a protocol error or an undecodable header block is
/// exit 16; a GOAWAY with an error that leaves the stream unprocessed is exit 92, and one that covers it fails
/// nothing by itself (STD-536): the stream is read on, so only a close then fails it. A connection the peer closes before the final
/// head is exit 16, and part way through the body exit 18. A response whose length does not add
/// up (RFC 9113 section 8.1.1: DATA past or short of its <c>content-length</c>, a body on HEAD, 204
/// or 304, a 1xx head ending the stream, an invalid or second <c>content-length</c>) makes this
/// client send GOAWAY PROTOCOL_ERROR, and is exit 16 (ADR-0847), except on a body that is not
/// wanted (<see cref="EndsAtFinalHead" />): DATA past it (BL-5938), or a trailer or DATA that
/// ends the stream short of it (BL-5959), sends the GOAWAY and succeeds. A head that ends the
/// stream is refused with exit 16 when its length is short, whether or not the body is wanted
/// (BL-5947).
/// Failed reads and writes of the connection itself pass through as <see cref="IOException" />.
/// </remarks>
/// <param name="session">The connection's HTTP/2 session.</param>
/// <param name="scheme">The URL's scheme, sent as <c>:scheme</c>.</param>
/// <param name="bodyLength">The request body's length, 0 when there is none, or <see langword="null" /> when unknown.</param>
/// <param name="openedLines">Reports curl's <c>-v</c> lines for the stream once its HEADERS are sent, or <see langword="null" /> for none.</param>
/// <param name="frameLog">Where the stream's frames are logged (BL-1073), or <see langword="null" /> for nowhere.</param>
/// <param name="frameTrace">Writes the session's <c>--trace-config http/2</c> lines while this stream is the latest opened (BL-1167), or <see langword="null" /> for none.</param>
internal sealed class Http2StreamConnection(Http2Session session, string scheme, long? bodyLength, HttpStreamOpenedLines? openedLines = null, HttpFrameLog? frameLog = null, Http2FrameTrace? frameTrace = null) : IHttpStreamConnection
{
    /// <summary>The length of an RST_STREAM frame's payload: its error code.</summary>
    internal const int ResetPayloadLength = 4;

    private readonly ConcurrentQueue<ReadOnlyMemory<byte>> received = new();

    /// <summary>Held by whichever of the response read and the body write is taking a frame.</summary>
    private readonly SemaphoreSlim receiving = new(1, 1);

    /// <summary>How many times a frame has been taken (<see cref="ReceiveFrameAsync" />).</summary>
    private volatile int framesTaken;

    private ReadOnlyMemory<byte> withheldData;

    private bool isErrorStatusReceived;

    private readonly MemoryStream trailers = new();

    /// <summary>The frames and resets the session has handed this stream and it has not yet taken.</summary>
    private readonly ConcurrentQueue<ReceivedFrame> inbox = new();

    // What TakeConnectionFailure handed this stream, so that a write refused on the failed connection gives it too.
    private HttpTransferException? handedConnectionFailure;

    private ReadOnlyMemory<byte> unread;

    private int streamId;

    private long bodyBytesSent;

    private bool isRequestEnded;

    /// <summary>Whether DATA still goes out once the response has ended (<see cref="SendBodyAfterResponseEnd" />).</summary>
    private bool sendsAfterResponseEnd;

    private bool isReceiveWindowGrown;

    /// <summary>Whether this is the stream an h2c upgrade continues on (<see cref="StartUpgradedAsync" />).</summary>
    private bool isUpgraded;

    private bool isResponseEnded;

    /// <summary>
    /// Whether the server ended the response with a status under 300 and has not reset the stream: the request's DATA still
    /// goes out then, as curl 8.24.0 sends it on, since the server may be reading it yet (BL-7417, ADR-1950).
    /// </summary>
    private bool isAnsweredInSuccess;

    private bool isResetByPeer;

    /// <summary>Whether taking a frame failed: the failure is that caller's, and nothing more can arrive (BL-7362).</summary>
    private bool isReceiveFailed;

    /// <summary>Whether the response is being given up (<see cref="AbandonResponseAsync" />), whose body curl reports no data of.</summary>
    private bool isBodyAbandoned;

    /// <summary>Whether a response head, informational or final, has been taken: DATA before one is a connection error, after an informational one a stream error (STD-481).</summary>
    private bool isAnyHeadReceived;

    private bool isFinalHeadReceived;

    private bool isHeadRequest;

    /// <summary>Whether the trailers may carry no <c>content-length</c>: the last head had one, or was a 204 (STD-569).</summary>
    private bool forbidsTrailerContentLength;

    /// <summary>Gets or sets whether the body is not wanted, as with <c>-I</c>: the response then ends at the first DATA frame after the final head, while a trailer HEADERS right after the head is still read (BL-5391, BL-5468).</summary>
    internal bool EndsAtFinalHead { get; init; }

    /// <summary>
    /// Gets whether the response ended in a way curl reports empty data for: END_STREAM came on a
    /// HEADERS frame, the final head or a trailer, or on a DATA frame of a response with no body
    /// bytes (measured, curl 8.18.0, BL-5946 Notes). Not so for one <c>-I</c> ends at a DATA
    /// frame, which is reported there (<see cref="HttpStreamOpenedLines.UnwantedDataReceived" />).
    /// </summary>
    internal bool EndedWithEmptyData { get; private set; }

    /// <summary>Gets or sets whether curl reports no data of this end, although <see cref="EndedWithEmptyData" />.</summary>
    internal bool LeavesEmptyDataUnreported { get; set; }

    /// <summary>
    /// Gets or sets whether a final status of 300 or above stops the request's body being sent, as
    /// it does once the wait for <c>100 Continue</c> has run out.
    /// </summary>
    internal bool StopsUploadAtErrorStatus { get; set; }

    /// <summary>
    /// Gets whether such a status has arrived under <see cref="StopsUploadAtErrorStatus" />: a
    /// body write then no longer waits for window, keeping what it could not send for when window
    /// opens, and the request is not ended.
    /// </summary>
    internal bool IsUploadStopped => StopsUploadAtErrorStatus && isErrorStatusReceived;

    /// <summary>Gets a value indicating whether a final 2xx head has been received.</summary>
    internal bool HasReceivedFinal2xx => isFinalHeadReceived && !isErrorStatusReceived;

    /// <summary>The body length the final head promises (RFC 9113 section 8.1.1), or <see langword="null" /> when it promises none.</summary>
    private long? promisedBodyLength;

    private long bodyBytesReceived;

    /// <summary>Whether the body's DATA so far is less than the length the head promises.</summary>
    private bool IsShortOfPromisedLength => bodyBytesReceived < promisedBodyLength;

    /// <summary>The failure the next read reports once the bytes received before it are read: a malformed response's, or one an upload came across after a response head (BL-7235).</summary>
    private HttpTransferException? failureAfterReceivedBytes;

    /// <summary>The failure of a RST_STREAM with an error that arrived after the response ended and before the request did, thrown once the response is read (STD-459).</summary>
    private HttpTransferException? resetAfterResponseEndFailure;

    /// <summary>Body bytes the response's end kept from going out, taken by <see cref="TakeBodyBytesNotSent" />.</summary>
    private long bodyBytesNotSent;

    /// <inheritdoc />
    public long TakeBodyBytesNotSent()
    {
        long notSent = bodyBytesNotSent;
        bodyBytesNotSent = 0;
        return notSent;
    }

    /// <inheritdoc />
    public bool IsSecure => session.Connection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => session.Connection.RemoteEndPoint;

    /// <summary>
    /// Gets the response's trailers as <see cref="Http2ResponseHead.FormatTrailers" /> gives
    /// them, empty until the trailing header block has been read.
    /// </summary>
    public ReadOnlyMemory<byte> TrailerBytes => trailers.ToArray();

    /// <summary>
    /// Gets a value indicating whether the session has handed this stream a frame or a reset
    /// it has not yet taken.
    /// </summary>
    internal bool HasReceived => !inbox.IsEmpty;

    /// <summary>
    /// Gets or sets how many frames the session had read when the windows last cut this stream's
    /// DATA short, or <see langword="null" /> when no DATA waits for window
    /// (<see cref="Http2Session.QueueDataAsync" />).
    /// </summary>
    internal long? DataRefusedAtFrame { get; private set; }

    /// <summary>Gets or sets a value indicating whether the session has read the frame that ends the response, whether or not this stream has taken it.</summary>
    internal bool IsLastFrameRead { get; set; }

    /// <summary>
    /// Gets a value indicating whether the stream is done with its response: it has read the end,
    /// or ended it here as <c>-I</c> does at the first DATA frame (<see cref="EndsAtFinalHead" />).
    /// </summary>
    internal bool IsResponseEnded => isResponseEnded;

    /// <summary>Gets the stream's identifier, 0 until its head is written.</summary>
    internal int StreamId => streamId;

    /// <summary>Gets where the stream's frames are logged: its transfer's diagnostic log.</summary>
    internal HttpFrameLog FrameLog { get; } = frameLog ?? HttpFrameLog.Silent;

    /// <summary>Gets what writes the <c>--trace-config http/2</c> lines for this stream's transfer, or <see langword="null" /> for none.</summary>
    internal Http2FrameTrace? FrameTrace => frameTrace;

    /// <summary>Gets what reports this stream's transfer's <c>-v</c> lines, or <see langword="null" /> for none.</summary>
    internal HttpStreamOpenedLines? OpenedLines => openedLines;

    /// <summary>
    /// Gets or sets who is offered the pushes the server promises on this stream (BL-2516), or
    /// <see langword="null" /> when its transfer takes none, so each is refused.
    /// </summary>
    internal IHttp2PushSink? PushSink { get; set; }

    /// <summary>
    /// Gets or sets the rate (<c>--limit-rate</c>) the transfer receives at, or <see langword="null" /> for none: it
    /// shrinks the receive window the stream is grown to (CGR-281, <see cref="Http2Session.StreamReceiveWindowSizeFor" />).
    /// </summary>
    internal long? ReceiveBytesPerSecond { get; set; }

    /// <summary>
    /// Makes this the stream a server's PUSH_PROMISE reserved: it sends nothing, as the client's
    /// side of a promised stream is closed, and reads the pushed response from it.
    /// </summary>
    /// <param name="promisedStreamId">The promised stream's identifier.</param>
    internal void AdoptPromised(int promisedStreamId)
    {
        streamId = promisedStreamId;
        isRequestEnded = true;
        isReceiveWindowGrown = true;
    }

    /// <summary>
    /// Echoes a line of this stream's response head, just reported as a <c>&lt;</c> line, as a
    /// <c>--trace-config http/2</c> <c>status:</c> or <c>header:</c> line (BL-1205); nothing when the
    /// transfer traces nothing.
    /// </summary>
    /// <param name="line">The line as reported, its line end included.</param>
    internal void EchoResponseLine(byte[] line) => frameTrace?.ResponseLineReported(streamId, line);

    /// <summary>
    /// Reports curl's <c>OPENED stream</c> lines for this stream, once it has its identifier and
    /// before its HEADERS go out, as curl writes them before nghttp2 submits the frame.
    /// </summary>
    /// <param name="id">The stream's identifier.</param>
    /// <param name="fields">The header list the stream sends.</param>
    internal void ReportOpened(int id, IReadOnlyList<HeaderField> fields) => openedLines?.Report(session.VersionName, id, fields);

    /// <inheritdoc />
    /// <exception cref="HttpTransferException">The stream failed (exit 16, 18, 56 or 92).</exception>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (unread.IsEmpty)
        {
            int framesSeen = framesTaken;
            if (received.TryDequeue(out unread))
            {
                continue;
            }

            if (isResponseEnded)
            {
                ThrowResetAfterResponseEnd();
                return 0;
            }

            await ReceiveForReadAsync(framesSeen, cancellationToken).ConfigureAwait(false);
        }

        int count = Math.Min(unread.Length, buffer.Length);
        unread[..count].CopyTo(buffer);
        unread = unread[count..];
        return count;
    }

    /// <inheritdoc />
    /// <exception cref="HttpTransferException">The stream failed while DATA waited for window (exit 16, 18, 56 or 92).</exception>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (streamId == 0)
        {
            await StartAsync(buffer, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendDataAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => session.Connection.FlushAsync(cancellationToken);

    /// <summary>
    /// Ends the request with an empty DATA frame carrying END_STREAM, then grows the stream's
    /// receive window, unless it has ended already - it had no body, or the last body write
    /// ended it - or its upload is stopped (<see cref="IsUploadStopped" />), or an error response
    /// has ended or the stream was reset, after which nothing more is sent unless
    /// <see cref="SendBodyAfterResponseEnd" /> asked for it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the frame is written.</returns>
    public async ValueTask EndRequestAsync(CancellationToken cancellationToken)
    {
        if (isRequestEnded || IsUploadStopped || StopsSendingData)
        {
            return;
        }

        Task goneOut = await QueueRequestEndAsync(cancellationToken).ConfigureAwait(false);
        await ReceiveUntilGoneOutAsync(goneOut, cancellationToken).ConfigureAwait(false);
        await GrowReceiveWindowOnceAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Puts the empty DATA frame that ends the request in line, and gives the task that completes once it is out.</summary>
    private async ValueTask<Task> QueueRequestEndAsync(CancellationToken cancellationToken)
    {
        Task<Http2QueuedData> queue = session.QueueDataAsync(streamId, ReadOnlyMemory<byte>.Empty, isEndStream: true, cancellationToken).AsTask();
        bool isQueued = await IsWrittenBeforeResetAsync(queue).ConfigureAwait(false);
        isRequestEnded = true;
        if (!isQueued)
        {
            return Task.CompletedTask;
        }

        FrameLog.FrameSent("DATA", streamId, 0);
        return (await queue.ConfigureAwait(false)).GoneOut;
    }

    /// <summary>
    /// Reads the rest of the stream, dropping any DATA past the body, so trailers that follow
    /// a body framed by its Content-Length are read.
    /// </summary>
    /// <param name="cancellationToken">Cancels the reads.</param>
    /// <returns>A task that completes when the stream has ended.</returns>
    /// <exception cref="HttpTransferException">The stream failed (exit 16, 18, 56 or 92).</exception>
    public async ValueTask ReadToEndAsync(CancellationToken cancellationToken)
    {
        while (!isResponseEnded)
        {
            received.Clear();
            await ReceiveFrameAsync(framesTaken, cancellationToken, cancellationToken).ConfigureAwait(false);
        }

        ThrowResetAfterResponseEnd();
        received.Clear();
        unread = ReadOnlyMemory<byte>.Empty;
    }

    private void ThrowResetAfterResponseEnd()
    {
        if (resetAfterResponseEndFailure is not null)
        {
            throw resetAfterResponseEndFailure;
        }
    }

    /// <summary>
    /// Makes this the stream an HTTP/1.1 request upgraded to h2c continues on: sends the client
    /// preface and takes stream 1, whose request went out as HTTP/1.1 and so has ended, and
    /// whose response is read from it (<see cref="Http2Session.StartUpgradedStreamAsync" />).
    /// Nothing may be written to it afterwards.
    /// </summary>
    /// <param name="isHead">Whether the upgraded request is a HEAD, whose response has no body (BL-3667).</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the preface is written.</returns>
    public async ValueTask StartUpgradedAsync(bool isHead, CancellationToken cancellationToken)
    {
        isHeadRequest = isHead;
        streamId = await session.StartUpgradedStreamAsync(this, cancellationToken).ConfigureAwait(false);
        isUpgraded = true;
        isRequestEnded = true;
        isReceiveWindowGrown = true;
    }

    /// <summary>
    /// Gives up a response body curl ignores before a retry or a followed redirect. A stream
    /// whose request has ended is read to its end, its DATA dropped, and is not reset, as curl
    /// does (measured, BL-5906 Notes). A stream whose request has not ended is instead reset
    /// with STREAM_CLOSED, whether or not its response has ended (measured, BL-5972 Notes), and
    /// so is the stream an h2c upgrade continues on unless its response has ended,
    /// <c>000004 03 00 00000001 00000005</c> on stream 1 (measured, BL-970 Notes); the frames
    /// the peer still sends on a reset stream are dropped. No data is reported for a body read
    /// here (measured, BL-5941 Notes).
    /// </summary>
    /// <param name="cancellationToken">Cancels the reads or the write.</param>
    /// <returns>A task that completes when the stream has ended or the reset is written.</returns>
    /// <exception cref="HttpTransferException">The stream failed while it was read (exit 16, 18, 56 or 92).</exception>
    public async ValueTask AbandonResponseAsync(CancellationToken cancellationToken)
    {
        if (isRequestEnded && !isUpgraded)
        {
            isBodyAbandoned = true;
            await ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }
        else if (!isRequestEnded || !isResponseEnded)
        {
            await ResetAsClosedAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Resets a stream whose request has not ended, as one a status of 300 or above stopped the
    /// upload of, with STREAM_CLOSED, whether or not its response has ended, as curl does once
    /// that response is read (measured, BL-5972 Notes); nothing once the request has ended or
    /// the stream is reset.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when any reset is written.</returns>
    internal async ValueTask ResetUnendedRequestAsync(CancellationToken cancellationToken)
    {
        if (isRequestEnded)
        {
            return;
        }

        try
        {
            await ResetAsClosedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // A server that answered and closed takes no RST_STREAM; the answer stands (BL-7469).
        }
    }

    /// <summary>
    /// Resets a failed transfer's stream with STREAM_CLOSED when its response has ended and its
    /// request has not, as curl does when <c>-f</c> fails the status that ended the stream during
    /// the wait for <c>100 Continue</c> (measured, BL-5975 Notes); nothing otherwise, as
    /// <see cref="Http2Session.ShutDownAsync" /> resets a stream whose response is unfinished. A
    /// connection that fails the write leaves the transfer's own failure to be reported.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when any reset is written.</returns>
    internal ValueTask ResetUnendedRequestOfEndedResponseAsync(CancellationToken cancellationToken) =>
        isResponseEnded ? ResetUnendedRequestAsync(cancellationToken) : ValueTask.CompletedTask;

    /// <summary>
    /// Resets the stream of a transfer that timed out, or that <c>-f</c> failed, with
    /// STREAM_CLOSED, unless it has ended both ways, as curl does before it sends the next
    /// transfer on the connection (measured, BL-5976 and BL-5977 Notes). Nothing is sent before
    /// the stream is open, or on a connection a GOAWAY or its peer has ended
    /// (<see cref="Http2Session.TakesResets" />), whose closing resets it
    /// (<see cref="Http2Session.ShutDownAsync" />); a connection that fails the write takes none
    /// from then on.
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when any reset is sent.</returns>
    internal async ValueTask ResetUnlessEndedBothWaysAsync(CancellationToken cancellationToken)
    {
        if (streamId == 0 || (isRequestEnded && isResponseEnded) || !session.TakesResets)
        {
            return;
        }

        try
        {
            await ResetAsClosedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            session.MarkPeerGone();
        }
    }

    /// <summary>
    /// Lets the request's remaining DATA go out although the response has ended, as curl sends a
    /// body it held for <c>100 Continue</c> (measured, BL-5972 Notes).
    /// </summary>
    internal void SendBodyAfterResponseEnd() => sendsAfterResponseEnd = true;

    /// <summary>
    /// Does nothing: the stream's connection is disposed by the handler that opened it.
    /// </summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// Hands the stream a frame the session read for it, with the header block's fields when it
    /// is HEADERS; the stream takes it on its next read.
    /// </summary>
    /// <param name="frame">The DATA frame or completed header block.</param>
    /// <param name="fields">The decoded header block, or <see langword="null" /> for DATA.</param>
    internal void Take(Http2StreamFrame frame, IReadOnlyList<HeaderField>? fields) => inbox.Enqueue(new ReceivedFrame(frame, fields, null, null));

    /// <summary>
    /// Hands the stream the peer's reset of it, read while another stream was reading; the
    /// stream's next read fails with it (exit 92).
    /// </summary>
    /// <param name="reset">The reset.</param>
    internal void TakeReset(Http2StreamResetException reset) => inbox.Enqueue(new ReceivedFrame(null, null, reset, null));

    /// <summary>
    /// Hands the stream a GOAWAY that leaves it unprocessed; once the stream has taken the frames it already holds, its
    /// next read fails with it (STD-522).
    /// </summary>
    /// <param name="goAway">The GOAWAY.</param>
    internal void TakeGoAway(Http2GoAwayException goAway) => inbox.Enqueue(new ReceivedFrame(null, null, null, goAway));

    /// <summary>
    /// Hands the stream what its transfer fails with for a connection that failed while another stream was reading
    /// (<see cref="Http2Session" /> picks which streams curl gives more than the framing layer's message, BL-7236).
    /// </summary>
    /// <param name="failure">The transfer's failure.</param>
    internal void TakeConnectionFailure(HttpTransferException failure)
    {
        handedConnectionFailure = failure;
        inbox.Enqueue(new ReceivedFrame(null, null, null, null, failure));
    }

    /// <summary>
    /// Hands the stream the fields of a response head the connection failed in the middle of: curl has
    /// written the status line and the fields before the failure, not the empty line, and then reports
    /// <paramref name="error" /> (BL-6517, nghttp2's <c>-905</c>).
    /// </summary>
    /// <param name="error">The connection's failure.</param>
    /// <param name="fieldsBeforeFailure">The whole fields decoded from the unfinished head.</param>
    internal void TakeUnfinishedHead(Http2ProtocolException error, IReadOnlyList<HeaderField> fieldsBeforeFailure)
    {
        TakeHeadBeforeFailure(ConnectionErrorOf(error), fieldsBeforeFailure);
    }

    /// <summary>
    /// Hands the stream the whole fields of a response head that failed to decode and the failure to report
    /// after them: curl has written the status line and those fields, not the empty line (BL-6577).
    /// </summary>
    /// <param name="failure">The failure the next read reports.</param>
    /// <param name="fieldsBeforeFailure">The whole fields decoded before the failure.</param>
    internal void TakeHeadBeforeFailure(HttpTransferException failure, IReadOnlyList<HeaderField> fieldsBeforeFailure)
    {
        if (!isFinalHeadReceived && Http2ResponseHead.StatusOf(fieldsBeforeFailure) is { } statusCode)
        {
            received.Enqueue(HeadWithoutEmptyLine(statusCode, fieldsBeforeFailure));
        }

        failureAfterReceivedBytes = failure;
    }

    private async ValueTask StartAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
    {
        try
        {
            List<HeaderField> fields = Http2RequestHeaders.Of(head.Span, scheme);

            // An empty body the request declares (-d '' sends Content-Length: 0) still goes out as
            // an empty DATA frame ending the stream, as curl does (CGR-276); only a request that
            // declares none ends on its HEADERS.
            isRequestEnded = bodyLength == 0 && !fields.Exists(field => field.Name == "content-length");
            isHeadRequest = fields.Contains(new HeaderField(":method", "HEAD"));
            streamId = await session.StartStreamAsync(this, fields, isRequestEnded, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException) when (session.Frames.PeerGoAway is not null)
        {
            // The GOAWAY came between the pool sharing the connection and this stream's start: nothing was sent (STD-522).
            throw new HttpTransferException(CurlExitCode.RecvError, HttpTransferMessages.ReceiveFailed) { IsStreamRefused = true };
        }
        catch (InvalidOperationException)
        {
            throw new HttpTransferException(CurlExitCode.Http2, HttpTransferMessages.Http2FramingError);
        }
        catch (Exception exception) when (FailureOf(exception) is { } failure)
        {
            throw failure;
        }

        if (isRequestEnded)
        {
            await GrowReceiveWindowOnceAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask SendDataAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        try
        {
            await SendDataWithinWindowsAsync(data, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A write that gave up leaves no DATA waiting for window; withheld DATA still does.
            if (withheldData.IsEmpty)
            {
                DataRefusedAtFrame = null;
            }
        }

        if (isRequestEnded)
        {
            await GrowReceiveWindowOnceAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Gets how many 1xx heads have been received.</summary>
    public int InterimHeadsReceived { get; private set; }

    /// <summary>
    /// Gets or sets what is called while the body is sent, before each wait for the peer, whichever read took the frames that
    /// have arrived by then; it may read this stream as far as they go. By default nothing.
    /// </summary>
    public Func<CancellationToken, ValueTask> FrameTakenWhileSending { get; set; } = static _ => ValueTask.CompletedTask;

    /// <summary>
    /// Sends <paramref name="data" />, taking a frame whenever the windows are used up, until it
    /// has gone, the response's end stops it, or a stopped upload withholds the rest. What the response's end
    /// kept from going out is counted as not sent (<see cref="TakeBodyBytesNotSent" />, STD-460), except what
    /// curl had already read from its source into the chunk it was sending (<see cref="ReadChunkLength" />,
    /// measured, BL-5973 Notes).
    /// </summary>
    private async ValueTask SendDataWithinWindowsAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        int offered = data.Length;
        while (HasMoreToSend(data))
        {
            int framesSeen = framesTaken;
            await FrameTakenWhileSending(cancellationToken).ConfigureAwait(false);
            Http2QueuedData queued = await QueueBodyDataAsync(data[..Math.Min(data.Length, ReadChunkLength)], cancellationToken).ConfigureAwait(false);
            data = data[queued.Length..];
            await ReceiveUntilGoneOutAsync(queued.GoneOut, cancellationToken).ConfigureAwait(false);
            if (queued.Length == 0 && HasMoreToSend(data) && await WithholdOrWaitForWindowAsync(data, framesSeen, cancellationToken).ConfigureAwait(false))
            {
                return;
            }
        }

        CountBodyBytesNotSent(offered, data.Length);
    }

    private bool HasMoreToSend(ReadOnlyMemory<byte> data) => !data.IsEmpty && !StopsSendingData && !IsUploadStoppedForGood;

    /// <summary>
    /// Keeps <paramref name="data" /> back when an error status has stopped the upload, and else takes a frame while it waits
    /// for window: the upload is then held up, so a response already received is first handed to its reader
    /// (<see cref="Turns" />).
    /// </summary>
    /// <returns><see langword="true" /> when <paramref name="data" /> is kept back.</returns>
    private async ValueTask<bool> WithholdOrWaitForWindowAsync(ReadOnlyMemory<byte> data, int framesSeen, CancellationToken cancellationToken)
    {
        if (IsUploadStopped)
        {
            withheldData = data.ToArray();
            return true;
        }

        HandOverIfAnswered();
        await AwaitOutOfTurnAsync(ReceiveWhileSendingAsync(framesSeen, cancellationToken, cancellationToken).AsTask()).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the rest of a body an error status stopped is kept, to be sent if the response
    /// does not end, as it is for a request that waited for <c>100 Continue</c>; otherwise it is counted as not sent.
    /// </summary>
    internal bool WithholdsStoppedData { get; set; }

    /// <summary>Whether an error status stopped the upload and nothing of the body is kept to be sent after all.</summary>
    private bool IsUploadStoppedForGood => IsUploadStopped && !WithholdsStoppedData;

    /// <inheritdoc />
    public HttpUploadTurns? Turns { get; set; }

    /// <inheritdoc />
    public void ThrowFailureAfterUpload() => ThrowResetAfterResponseEnd();

    /// <inheritdoc />
    public async ValueTask<bool> IsStoppedWhileWaitingAsync(Task held, CancellationToken cancellationToken)
    {
        while (!held.IsCompleted)
        {
            // Read before the state: a frame another stream takes in between then ends the wait for one (BL-7469).
            int framesSeen = framesTaken;
            if (IsStopped)
            {
                return true;
            }

            cancellationToken.ThrowIfCancellationRequested();
            await FrameTakenWhileSending(cancellationToken).ConfigureAwait(false);
            HandOverIfAnswered();
            await ReceiveUnlessGoneOutAsync(held, framesSeen, cancellationToken).ConfigureAwait(false);
        }

        return IsStopped;
    }

    /// <summary>Whether the response, its end or the stream's failure has stopped the upload.</summary>
    private bool IsStopped => StopsSendingData || IsUploadStopped;

    private void HandOverIfAnswered()
    {
        if (Turns is { AreTaken: false } turns && HasReceivedFinal2xx)
        {
            turns.HandOver();
        }
    }

    private ValueTask AwaitOutOfTurnAsync(Task task) => Turns?.AwaitOutOfTurnAsync(task) ?? new ValueTask(task);

    /// <summary>
    /// Takes a frame for a read of the response, letting the upload beside it go on meanwhile. While DATA waits for window
    /// (<see cref="DataRefusedAtFrame" />) a frame read since ends the wait at once, until the upload has tried again.
    /// </summary>
    private ValueTask ReceiveForReadAsync(int framesSeen, CancellationToken cancellationToken)
    {
        ValueTask receive = ReceiveFrameAsync(framesSeen, cancellationToken, cancellationToken);
        return Turns is { AreTaken: true } turns ? turns.AwaitResponseAsync(receive.AsTask(), DataRefusedAtFrame is not null) : receive;
    }

    /// <summary>The size of the chunks curl reads its upload in, whose first one it counts as uploaded even when the response ends before all of it goes out.</summary>
    private const int ReadChunkLength = 65536;

    /// <summary>
    /// Counts what of <paramref name="offered" /> bytes the response's end left unsent (<paramref name="remaining" />), less the
    /// rest of the <see cref="ReadChunkLength" /> chunk curl had begun sending.
    /// </summary>
    private void CountBodyBytesNotSent(int offered, int remaining)
    {
        int sent = offered - remaining;
        int restOfChunk = (ReadChunkLength - (sent % ReadChunkLength)) % ReadChunkLength;
        bodyBytesNotSent += Math.Max(0, remaining - restOfChunk);
    }

    /// <summary>
    /// Waits until DATA put in line is out, taking the frames that arrive meanwhile, and gives the wait up once the response, its end or
    /// the stream's failure stops the upload: a peer may take nothing more and answer all the same (BL-7362, ADR-1950).
    /// DATA the connection fails to send is no failure by itself. The frames are then read to where the connection ends, as
    /// curl reads before it writes, so an answer sent before the reset is given and the reset is reported as a receive's.
    /// </summary>
    private async ValueTask ReceiveUntilGoneOutAsync(Task goneOut, CancellationToken cancellationToken)
    {
        // Only a send the connection refused outright is the transfer's failure over a failed receive (BL-7469).
        bool isRefusedAtOnce = goneOut.IsFaulted;
        while (!goneOut.IsCompletedSuccessfully)
        {
            int framesSeen = framesTaken;
            if (IsStopped)
            {
                session.LeaveUploadUnfinished();
                return;
            }

            await FrameTakenWhileSending(cancellationToken).ConfigureAwait(false);

            // The next piece finds out itself whether the window is still short; until then a frame is waited for as ever.
            DataRefusedAtFrame = null;
            await ReceiveBesideSendAsync(goneOut, isRefusedAtOnce, framesSeen, cancellationToken).ConfigureAwait(false);
            bool isGivenUp = cancellationToken.IsCancellationRequested || goneOut.IsCanceled;
            await AwaitOutOfTurnAsync(isGivenUp ? session.WaitForWriteAsync(goneOut, cancellationToken) : Task.CompletedTask).ConfigureAwait(false);
        }
    }

    /// <summary>Takes a frame, ending the wait for one when DATA in line has gone out or failed; once it has failed the frame is waited for alone.</summary>
    private async ValueTask ReceiveBesideSendAsync(Task goneOut, bool isRefusedAtOnce, int framesSeen, CancellationToken cancellationToken)
    {
        // A send that failed after the whole response is the transfer's failure: nothing is left to read.
        if (goneOut.IsFaulted && isResponseEnded)
        {
            throw goneOut.Exception!.GetBaseException();
        }

        try
        {
            await ReceiveUnlessGoneOutAsync(goneOut, framesSeen, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception failure) when (failure is IOException or HttpTransferException && isRefusedAtOnce && !isAnyHeadReceived)
        {
            throw goneOut.Exception!.GetBaseException();
        }
    }

    private async ValueTask ReceiveUnlessGoneOutAsync(Task goneOut, int framesSeen, CancellationToken cancellationToken)
    {
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task receive = ReceiveWhileSendingAsync(framesSeen, waiting.Token, cancellationToken).AsTask();
        await AwaitOutOfTurnAsync(Task.WhenAny(goneOut.IsFaulted ? receive : goneOut, receive)).ConfigureAwait(false);
        await waiting.CancelAsync().ConfigureAwait(false);
        try
        {
            await receive.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested || !goneOut.IsFaulted)
        {
            // No frame had arrived, and none is lost: the next wait takes it.
        }
    }

    /// <summary>
    /// Takes a frame for an upload that waits for window or for the peer to take what was sent. A failure it brings after a response head, informational or
    /// final, is left for the read that follows that head, since curl writes the head and reports its status in
    /// <c>%{http_code}</c> (measured with curl 8.24.0, BL-7235 Notes); one before any head fails the write. A connection
    /// that fails the read is a failed receive, exit 56 (measured with curl 8.24.0, BL-7362 Notes).
    /// </summary>
    private async ValueTask ReceiveWhileSendingAsync(int framesSeen, CancellationToken waitToken, CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveFrameAsync(framesSeen, waitToken, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure) when (isAnyHeadReceived)
        {
            KeepForTheRead(failure);
        }
        catch (IOException exception)
        {
            HttpTransferException failure = HttpTransferException.OfReceiveFailure(exception);
            KeepForTheRead(isAnyHeadReceived ? failure : throw failure);
        }
    }

    /// <summary>
    /// Keeps <paramref name="failure" /> for the read that follows what has been received. A response already ended is read
    /// whole and then fails too: curl gives a close or a reset during the rest of the upload after a 200 that ended the
    /// response exit 18, 56 or 92 (measured with curl 8.24.0, BL-7417 Notes).
    /// </summary>
    private void KeepForTheRead(HttpTransferException failure)
    {
        failureAfterReceivedBytes = failure;
        if (isResponseEnded)
        {
            resetAfterResponseEndFailure = failure;
        }
    }

    /// <summary>Gets whether a failure waits for the next read (<see cref="HttpRequestBodyWriter.IsStoppedByStreamFailure" />).</summary>
    public bool IsFailureWaiting => failureAfterReceivedBytes is not null;

    /// <summary>
    /// Whether the end of an error response or of one the stream was reset after, the peer's RST_STREAM a write came across,
    /// or a failure waiting to be read has stopped the request's DATA.
    /// </summary>
    private bool StopsSendingData => isResetByPeer || isReceiveFailed || failureAfterReceivedBytes is not null
        || (isResponseEnded && !sendsAfterResponseEnd && !isAnsweredInSuccess);

    /// <summary>Resets the stream with STREAM_CLOSED, which ends it both ways.</summary>
    private async ValueTask ResetAsClosedAsync(CancellationToken cancellationToken)
    {
        await ResetAsync(Http2ErrorCode.StreamClosed, cancellationToken).ConfigureAwait(false);
        isRequestEnded = true;
        isResponseEnded = true;
    }

    /// <summary>
    /// Sends curl's WINDOW_UPDATEs for this stream (<see cref="Http2Session.GrowStreamReceiveWindowAsync" />)
    /// the first time it is called: curl 8.18.0 sends them right after the frame that ends the
    /// request - HEADERS for a request with no body, else its last DATA (measured, BL-817
    /// Notes) - and this is also called before the first frame is read, for a body still
    /// waiting for window.
    /// </summary>
    private async ValueTask GrowReceiveWindowOnceAsync(CancellationToken cancellationToken)
    {
        if (isReceiveWindowGrown || StopsSendingData)
        {
            return;
        }

        isReceiveWindowGrown = true;
        _ = await IsWrittenBeforeResetAsync(session.GrowStreamReceiveWindowAsync(this, cancellationToken).AsTask()).ConfigureAwait(false);
    }

    /// <summary>
    /// Awaits a write on the stream. When another stream has read a GOAWAY that leaves this one unprocessed, the write
    /// fails the transfer as reading that GOAWAY does (STD-522). When another stream has read this one's RST_STREAM,
    /// nothing is written and nothing more will be: the stream's next read takes the reset in the order it arrived, after
    /// any response before it (BL-7065). When another stream has read a frame that failed the whole connection, the write
    /// fails this transfer, not the run (BL-7155): with the failure the session handed this stream, else with the
    /// framing layer's (BL-7236).
    /// </summary>
    /// <returns><see langword="false" /> when the stream had been reset and nothing went out.</returns>
    private async ValueTask<bool> IsWrittenBeforeResetAsync(Task write)
    {
        try
        {
            await write.ConfigureAwait(false);
            return true;
        }
        catch (Http2StreamResetException)
        {
            isResetByPeer = true;
            return false;
        }
        catch (Http2GoAwayException goAway)
        {
            throw FailureOf(goAway)!;
        }
        catch (InvalidOperationException refused) when (refused.InnerException is Http2ProtocolException)
        {
            throw handedConnectionFailure ?? FailureOfAnotherStreamsConnectionError();
        }
    }

    /// <summary>
    /// Gives the failure curl reports for each transfer, but the first unfinished one and the one a frame names, on a
    /// connection a frame failed: exit 16, <c>Error in the HTTP2 framing layer</c> (measured with curl 8.24.0, BL-7236).
    /// </summary>
    internal static HttpTransferException FailureOfAnotherStreamsConnectionError() => new(CurlExitCode.Http2, HttpTransferMessages.Http2FramingError);

    // BL-5312: a request with a -H Content-Length and no body never reaches the body writer, so
    // nothing else ends its stream; reading the response ends it.
    private async ValueTask EndBodylessRequestAsync(CancellationToken cancellationToken)
    {
        if (streamId != 0 && !isRequestEnded && bodyLength == 0)
        {
            _ = await QueueRequestEndAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Takes the stream's next frame (<see cref="TakeNextFrameAsync" />) and then sends what it
    /// can of any withheld DATA. The response read and the body write may both ask at once: one
    /// takes at a time, and one that waited while the other took a frame leaves it at that, to
    /// look at what that frame brought before asking again.
    /// </summary>
    /// <param name="framesSeen"><see cref="framesTaken" /> as it was before the caller last looked.</param>
    /// <param name="waitToken">Ends only the wait for a frame, which loses none: one that has arrived is still taken whole.</param>
    /// <param name="cancellationToken">Cancels the wait and what taking the frame sends.</param>
    private async ValueTask ReceiveFrameAsync(int framesSeen, CancellationToken waitToken, CancellationToken cancellationToken)
    {
        await receiving.WaitAsync(waitToken).ConfigureAwait(false);
        try
        {
            if (framesSeen == framesTaken)
            {
                await TakeNextFrameAsync(waitToken, cancellationToken).ConfigureAwait(false);
                await SendWithheldDataAsync(cancellationToken).ConfigureAwait(false);
                await ReadBufferedFramesAfterResponseEndAsync(cancellationToken).ConfigureAwait(false);
                framesTaken++;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            isReceiveFailed = true;
            framesTaken++;
            throw;
        }
        finally
        {
            receiving.Release();
        }
    }

    /// <summary>Whether the response has ended with the request unfinished, no reset failure is recorded, nothing is waiting for this stream and the session holds a buffered frame to read.</summary>
    private bool CanReadBufferedFramesAfterResponseEnd =>
        isResponseEnded && !isRequestEnded && resetAfterResponseEndFailure is null && !HasReceived && session.HasBufferedFrame;

    /// <summary>
    /// Reads the frames that already arrived once the response has ended with the request still unfinished, as curl goes on
    /// reading what is buffered: a RST_STREAM with an error then fails the transfer, once the response is read (exit 92,
    /// STD-459), where NO_ERROR leaves it whole. It stops at a frame this stream has to take.
    /// </summary>
    private async ValueTask ReadBufferedFramesAfterResponseEndAsync(CancellationToken cancellationToken)
    {
        while (CanReadBufferedFramesAfterResponseEnd)
        {
            try
            {
                await session.RouteBufferedFrameAsync(this, cancellationToken).ConfigureAwait(false);
            }
            catch (Http2StreamResetException reset)
            {
                // NO_ERROR is the stream's end, which the response already reached.
                resetAfterResponseEndFailure = reset.ErrorCode == Http2ErrorCode.NoError ? null : FailureOf(reset);
            }
        }
    }

    /// <summary>
    /// Sends what the windows now allow of the DATA a status of 300 or above left waiting
    /// (<see cref="IsUploadStopped" />), unless the response has ended: curl 8.18.0 sends what it
    /// had already read of the body when window opens, and nothing after the response's end
    /// (measured, BL-5973 Notes).
    /// </summary>
    private async ValueTask SendWithheldDataAsync(CancellationToken cancellationToken)
    {
        if (!withheldData.IsEmpty && !isResponseEnded && failureAfterReceivedBytes is null)
        {
            Http2QueuedData queued = await QueueBodyDataAsync(withheldData, cancellationToken).ConfigureAwait(false);
            withheldData = withheldData[queued.Length..];
        }
    }

    /// <summary>Puts as much of <paramref name="data" /> as the windows allow in line as DATA, giving how much and when it is out.</summary>
    private async ValueTask<Http2QueuedData> QueueBodyDataAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        bool isLast = bodyBytesSent + data.Length == bodyLength;
        Task<Http2QueuedData> queue = session.QueueDataAsync(streamId, data, isLast, cancellationToken).AsTask();
        if (!await IsWrittenBeforeResetAsync(queue).ConfigureAwait(false))
        {
            return new Http2QueuedData(0, Task.CompletedTask, null);
        }

        Http2QueuedData queued = await queue.ConfigureAwait(false);
        DataRefusedAtFrame = queued.RefusedAtFrame;
        bodyBytesSent += queued.Length;
        isRequestEnded = isLast && queued.Length == data.Length;
        if (queued.Length > 0)
        {
            FrameLog.FrameSent("DATA", streamId, queued.Length);
        }

        return queued;
    }

    /// <summary>
    /// Takes the next frame the session handed this stream, reading one from the connection
    /// first when none is waiting; a frame read for another stream goes to that stream and
    /// leaves this one to call again.
    /// </summary>
    private async ValueTask TakeNextFrameAsync(CancellationToken waitToken, CancellationToken cancellationToken)
    {
        if (failureAfterReceivedBytes is not null)
        {
            throw failureAfterReceivedBytes;
        }

        await EndBodylessRequestAsync(cancellationToken).ConfigureAwait(false);
        await GrowReceiveWindowOnceAsync(cancellationToken).ConfigureAwait(false);
        if (!inbox.TryDequeue(out ReceivedFrame? next))
        {
            await ReadFrameAsync(waitToken).ConfigureAwait(false);
            if (!inbox.TryDequeue(out next))
            {
                ThrowIfClosed();
                return;
            }
        }

        await TakeAsync(next, cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask TakeAsync(ReceivedFrame next, CancellationToken cancellationToken)
    {
        if (next.ConnectionFailure is not null)
        {
            throw next.ConnectionFailure;
        }
        else if (next.Reset is { } reset)
        {
            EndOnCleanReset(reset);
        }
        else if (next.GoAway is { } goAway)
        {
            throw FailureOf(goAway)!;
        }
        else if (next.Frame!.Type == Http2FrameType.Headers)
        {
            await ReceiveHeadersAsync(next.Frame, next.Fields!, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await ReceiveDataAsync(next.Frame, cancellationToken).ConfigureAwait(false);
        }
    }

    private async ValueTask ReadFrameAsync(CancellationToken cancellationToken)
    {
        try
        {
            await session.ReceiveAsync(this, cancellationToken).ConfigureAwait(false);
        }
        catch (Http2StreamResetException reset)
        {
            EndOnCleanReset(reset);
        }
        catch (Exception exception) when (FailureOf(exception) is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>
    /// Ends the response at a RST_STREAM NO_ERROR that came after the final head, which curl
    /// with nghttp2 takes as the body's end (CGR-141, measured, BL-3670 Notes); throws the
    /// transfer failure for any other reset.
    /// </summary>
    private void EndOnCleanReset(Http2StreamResetException reset)
    {
        if (reset.ErrorCode != Http2ErrorCode.NoError || !isFinalHeadReceived)
        {
            throw FailureOf(reset)!;
        }

        isResponseEnded = true;
        isAnsweredInSuccess = false;
    }

    /// <summary>
    /// Gives the exit 92 message for a reset: NO_ERROR, which reaches here only before the final
    /// head, says the stream closed cleanly too early; any other code says it did not close cleanly.
    /// </summary>
    private static string ResetMessageOf(Http2StreamResetException reset) => reset.ErrorCode == Http2ErrorCode.NoError
        ? HttpTransferMessages.Http2StreamClosedBeforeHead(reset.StreamId)
        : HttpTransferMessages.Http2StreamResetByServer(reset.StreamId, reset.ErrorCode);

    /// <summary>
    /// Gives the <c>-v</c> line curl 8.24.0 writes for a reset before the connection is left intact,
    /// its exit 92 message (measured, BL-7335). HTTP_1_1_REQUIRED has none here, as the request is
    /// sent again and the handler writes its message itself.
    /// </summary>
    private static string[] ResetInfoLinesOf(Http2StreamResetException reset) =>
        reset.ErrorCode == Http2ErrorCode.Http11Required ? [] : [ResetMessageOf(reset)];

    /// <summary>
    /// Gives the transfer failure curl reports for a failure of the stream or its connection,
    /// or <see langword="null" /> for one that passes through, such as an <see cref="IOException" />.
    /// A reset with HTTP_1_1_REQUIRED is marked <see cref="HttpTransferException.RequiresHttp11" />,
    /// which the handler sends again over HTTP/1.1 on a new connection (CGR-032); any reset is
    /// marked <see cref="HttpTransferException.LeavesConnectionIntact" />, since it ends only the
    /// stream and the next transfer goes on the same connection (CGR-140).
    /// </summary>
    private HttpTransferException? FailureOf(Exception exception) => IsRefusal(exception) ? Refused(exception) : exception switch
    {
        Http2StreamResetException reset => new(CurlExitCode.Http2Stream, ResetMessageOf(reset))
        {
            RequiresHttp11 = reset.ErrorCode == Http2ErrorCode.Http11Required,
            LeavesConnectionIntact = true,
            InfoLines = ResetInfoLinesOf(reset),
        },
        Http2ProtocolException error => ConnectionErrorOf(error),
        Http2GoAwayException goAway => GoAwayFailure(goAway),
        EndOfStreamException => Closed(),
        _ => null,
    };

    /// <summary>
    /// Gives the transfer failure for a connection error: exit 92 for a frame nghttp2 calls
    /// invalid (a WINDOW_UPDATE of 0 on a stream, which nghttp2 1.71.0 answers with GOAWAY but curl reports against the stream, BL-6573; a WINDOW_UPDATE that overflows a stream's window, error -524, or a PING or SETTINGS on a stream, error -505, STD-423; a PUSH_PROMISE with push disabled, CGR-142, measured with curl 8.22.0, BL-3912
    /// Notes), else exit 16 saying nghttp2 shut the connection down, as curl 8.23.0 does for every connection error (BL-6514; 8.18.0 worded a flow control or SETTINGS error as a failed receive callback, CGR-272).
    /// </summary>
    internal static HttpTransferException ConnectionErrorOf(Http2ProtocolException error) => error switch
    {
        { InvalidFrame: { Type: Http2FrameType.PushPromise } frame } => new(CurlExitCode.Http2Stream, HttpTransferMessages.Http2PushPromiseReceivedWithPushDisabled(frame.StreamId, frame.Payload.Length, frame.HasFlag(Http2FrameFlags.EndHeaders))),
        { InvalidFrame: { } frame, ErrorCode: Http2ErrorCode.FlowControlError } => new(CurlExitCode.Http2Stream, HttpTransferMessages.Http2FlowControlErrorFrameReceived(frame.StreamId, Http2FrameTrace.Describe(frame))),
        { InvalidFrame: { } frame } => new(CurlExitCode.Http2Stream, HttpTransferMessages.Http2ProtocolErrorFrameReceived(frame.StreamId, Http2FrameTrace.Describe(frame))),
        { ReceiveError: not Http2ReceiveError.None } => new(CurlExitCode.RecvError, HttpTransferMessages.Http2ReceiveFailed(error.ReceiveError)),
        _ => new(CurlExitCode.Http2, HttpTransferMessages.Http2ShutsDownConnection(error.ErrorCode)),
    };

    /// <summary>
    /// Tells whether the server refused this stream: reset it with REFUSED_STREAM, or sent a
    /// GOAWAY with NO_ERROR whose last stream ID is below it, which nghttp2 closes the stream for with
    /// REFUSED_STREAM too. A GOAWAY with an error code is no refusal, before or after the final head, and is never sent again (STD-419, STD-436).
    /// </summary>
    private bool IsRefusal(Exception exception) =>
        exception is Http2StreamResetException { ErrorCode: Http2ErrorCode.RefusedStream }
        || (exception is Http2GoAwayException goAway && goAway.GoAway.LastStreamId < streamId && goAway.GoAway.ErrorCode == Http2ErrorCode.NoError);

    /// <summary>
    /// Gives the failure for a stream the server refused (<see cref="IsRefusal" />): exit 56 marked
    /// <see cref="HttpTransferException.IsStreamRefused" />, which the handler sends again on a
    /// new connection as curl 8.18.0 with nghttp2 does, with no <c>-v</c> line of its own
    /// (measured, BL-3560 Notes). A GOAWAY refuses with the reset text, except a GOAWAY with NO_ERROR
    /// after the final head, which curl 8.23.0 reports as the plain failed receive (STD-426).
    /// </summary>
    private HttpTransferException Refused(Exception exception) =>
        new(CurlExitCode.RecvError, exception is Http2GoAwayException && !isFinalHeadReceived ? HttpTransferMessages.Http2GoAwayReceiveFailure : HttpTransferMessages.ReceiveFailed) { IsStreamRefused = true };

    private void ThrowIfClosed()
    {
        if (session.Frames.IsClosedByPeer)
        {
            throw Closed();
        }
    }

    /// <summary>
    /// Gives the failure for a GOAWAY with an error that leaves this stream unprocessed: exit 92, before or after the
    /// final head (curl 8.23.0 closes it with the GOAWAY's error code, STD-419, STD-436). A GOAWAY that covers the
    /// stream never reaches here: the stream is read on to its end (STD-420, STD-536). One with HTTP_1_1_REQUIRED is
    /// sent again over HTTP/1.1 on a new connection, as a reset with that code is (curl 8.24.0, BL-7275).
    /// </summary>
    private HttpTransferException GoAwayFailure(Http2GoAwayException goAway) =>
        new(CurlExitCode.Http2Stream, HttpTransferMessages.Http2StreamResetByCurl(streamId, goAway.GoAway.ErrorCode))
        {
            RequiresHttp11 = goAway.GoAway.ErrorCode == Http2ErrorCode.Http11Required,
        };

    /// <summary>
    /// Gives the failure for a close with the stream open: exit 18 once a body byte is in, else the HTTP/2 framing
    /// error, <c>-I</c> included (curl 8.24.0, STD-437, STD-569).
    /// </summary>
    private HttpTransferException Closed() => bodyBytesReceived > 0
        ? new(CurlExitCode.PartialFile, HttpTransferMessages.PartialFile)
        : new(CurlExitCode.Http2, HttpTransferMessages.Http2FramingError);

    /// <summary>
    /// Takes a header block of this stream, decoded by the session: a response head until the
    /// final one, then trailers.
    /// </summary>
    private async ValueTask ReceiveHeadersAsync(Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        int invalidIndex = Http2ResponseHead.IndexOfRejectedField(fields, isFinalHeadReceived, forbidsTrailerContentLength);
        if (invalidIndex >= 0)
        {
            await RejectInvalidFieldAsync(frame, fields, invalidIndex, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (isFinalHeadReceived && !frame.IsEndStream)
        {
            // Trailers must end the stream (RFC 9113 section 8.1); nghttp2 resets the stream (BL-6493).
            await ResetMalformedStreamAsync(HttpTransferMessages.Http2MessagingViolationReceived(streamId, FrameText(frame)), cancellationToken).ConfigureAwait(false);
            return;
        }

        if (isFinalHeadReceived)
        {
            await ReceiveTrailersAsync(frame, fields, cancellationToken).ConfigureAwait(false);
        }
        else if (!await IsResponseHeadTakenAsync(frame, fields, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        EndedWithEmptyData = frame.IsEndStream;
        await EndResponseAsync(frame, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes the response head of this stream, unless a field is too large or the head has no valid status.
    /// </summary>
    /// <returns><see langword="true" /> when the head was taken and the response goes on.</returns>
    private async ValueTask<bool> IsResponseHeadTakenAsync(Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        if (IsHeadFailedForOversizedLine(fields))
        {
            return false;
        }

        int statusCode = Http2ResponseHead.StatusOf(fields) ?? throw await RejectHeadWithoutValidStatusAsync(frame, fields, cancellationToken).ConfigureAwait(false);
        return await IsHeadTakenAsync(statusCode, frame, fields, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Fails the response at a head field curl refuses as too large (STD-427, BL-6651): the status line and the
    /// fields before it are written, and the next read reports exit 56 with curl's header text.
    /// </summary>
    /// <returns><see langword="true" /> when a field was too large and the head was handed on as a failure.</returns>
    private bool IsHeadFailedForOversizedLine(IReadOnlyList<HeaderField> fields)
    {
        int oversizedIndex = Http2ResponseHead.IndexOfOversizedLine(fields);
        if (oversizedIndex < 0)
        {
            return false;
        }

        TakeHeadBeforeFailure(new HttpTransferException(CurlExitCode.RecvError, HttpTransferMessages.Http2HeaderLineTooLarge), fields.Take(oversizedIndex).ToList());
        return true;
    }

    /// <summary>
    /// Keeps the trailers, which end the stream. When the body is not wanted (-I) and they end it
    /// short of the length the head promises, nghttp2 resets the stream instead: the
    /// trailers are dropped and curl still exits 0 (BL-5959 Notes; the reset and its line, BL-6493).
    /// </summary>
    private async ValueTask ReceiveTrailersAsync(Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        if (EndsAtFinalHead && IsShortOfPromisedLength)
        {
            await ResetUnwantedBodyAsync(HttpTransferMessages.Http2MessagingViolationReceived(streamId, FrameText(frame)), cancellationToken).ConfigureAwait(false);
            return;
        }

        promisedBodyLength ??= ContentLengthOf(fields);
        if (bodyBytesReceived != (promisedBodyLength ?? bodyBytesReceived))
        {
            // The body is not the length the trailers promise: the stream is reset and curl writes none of them (STD-569).
            return;
        }

        trailers.Write(Http2ResponseHead.FormatTrailers(fields));
    }

    /// <summary>
    /// Fails the response at a field nghttp2 rejects (<see cref="Http2ResponseHead.IndexOfRejectedField" />,
    /// measured, BL-3664 Notes): in a head, curl has written the status line and the lines before
    /// the field but not the empty line; nghttp2 1.71.0 resets the stream, and curl exits 92, or
    /// 8 when a regular field came before any <c>:status</c>, which leaves its HTTP/1 parser a
    /// header line with no status line (BL-6493: curl 8.23.0 exits 92 where 8.18.0 shut the
    /// connection down and exited 16).
    /// </summary>
    private async ValueTask RejectInvalidFieldAsync(Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, int invalidIndex, CancellationToken cancellationToken)
    {
        List<HeaderField> fieldsBefore = isFinalHeadReceived ? [] : fields.Take(invalidIndex).ToList();
        int? statusCode = Http2ResponseHead.StatusOf(fieldsBefore);
        if (statusCode is { } writtenStatusCode)
        {
            received.Enqueue(HeadWithoutEmptyLine(writtenStatusCode, fieldsBefore));
        }

        CurlExitCode exitCode = statusCode is null && fieldsBefore.Count > 0 ? CurlExitCode.WeirdServerReply : CurlExitCode.Http2Stream;
        string[] infoLines = [InvalidHeaderFieldReceived(streamId, fields[invalidIndex]), HttpTransferMessages.Http2InvalidHeaderFrameReceived(streamId, FrameText(frame))];
        await ResetMalformedStreamAsync(exitCode, infoLines, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Takes a response head as nghttp2 checks it (BL-3667 and BL-5947 Notes): a 1xx
    /// head that ends the stream, or a final head that ends it although its
    /// <c>content-length</c> promises a body, <c>-I -X GET</c> included, breaks HTTP's messaging
    /// rules; curl has written the lines but not the empty line, and nghttp2 1.71.0 resets the stream (BL-6493).
    /// </summary>
    /// <returns><see langword="true" /> for a head taken, <see langword="false" /> for one the stream was reset for.</returns>
    private async ValueTask<bool> IsHeadTakenAsync(int statusCode, Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        if (IsHeadMalformed(statusCode, fields, frame.IsEndStream))
        {
            received.Enqueue(HeadWithoutEmptyLine(statusCode, fields));
            await ResetMalformedStreamAsync(HttpTransferMessages.Http2MessagingViolationReceived(streamId, FrameText(frame)), cancellationToken).ConfigureAwait(false);
            return false;
        }

        received.Enqueue(Http2ResponseHead.Format(session.VersionName, statusCode, Http2ResponseHead.FieldsWritten(statusCode, fields)));
        isAnyHeadReceived = true;
        isFinalHeadReceived = statusCode >= 200;
        InterimHeadsReceived += isFinalHeadReceived ? 0 : 1;
        isErrorStatusReceived = statusCode >= 300;
        promisedBodyLength = PromisedBodyLengthOf(statusCode, fields);
        forbidsTrailerContentLength = statusCode == 204 || fields.Any(field => field.Name == "content-length");
        return true;
    }

    /// <summary>
    /// Gives the body length a head promises: none for a response to HEAD, a 204 or a 304, as
    /// nghttp2 counts it, else its <c>content-length</c>, or <see langword="null" /> when it has none.
    /// </summary>
    private long? PromisedBodyLengthOf(int statusCode, IReadOnlyList<HeaderField> fields) =>
        isHeadRequest || statusCode is 204 or 304 ? 0 : ContentLengthOf(fields);

    /// <summary>Tells whether nghttp2 rejects a head (<see cref="IsHeadTakenAsync" />).</summary>
    private bool IsHeadMalformed(int statusCode, IReadOnlyList<HeaderField> fields, bool isEndStream) =>
        isEndStream && (statusCode < 200 || PromisedBodyLengthOf(statusCode, fields) > 0);

    private async ValueTask ReceiveDataAsync(Http2StreamFrame frame, CancellationToken cancellationToken)
    {
        if (!isAnyHeadReceived)
        {
            throw await session.ShutDownForDataOnUnopenedStreamAsync(this, cancellationToken).ConfigureAwait(false);
        }

        if (!isFinalHeadReceived)
        {
            throw await ResetMalformedAsync(frame, cancellationToken).ConfigureAwait(false);
        }

        bodyBytesReceived += frame.Content.Length;
        if (EndsAtFinalHead)
        {
            await EndAtUnwantedBodyAsync(frame, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (bodyBytesReceived > promisedBodyLength)
        {
            await ResetMalformedStreamAsync(HttpTransferMessages.Http2ProtocolErrorFrameReceived(streamId, FrameText(frame)), cancellationToken).ConfigureAwait(false);
            return;
        }

        received.Enqueue(frame.Content);
        EndedWithEmptyData = frame.IsEndStream && bodyBytesReceived == 0;
        await EndResponseAsync(frame, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the response at the first DATA frame of a body that is not wanted (-I), without failing
    /// it; a trailer HEADERS right after the head is still read (BL-5468). DATA past the length the
    /// head promises, which for HEAD is none, or DATA that ends the stream short of it, still breaks
    /// RFC 9113 section 8.1.1: nghttp2 1.71.0 reports it as a <c>-v</c> invalid-frame line and resets
    /// the stream with RST_STREAM PROTOCOL_ERROR, and curl exits 0 (BL-5938 and BL-5959 Notes measured
    /// the older GOAWAY; the reset, BL-6493). curl reports the frame's data as <c>-v</c>'s
    /// <c>{ [N bytes data]</c> line, unless the response is abandoned (measured, BL-5941 Notes): past
    /// the length, empty data after the line; short of it, the data before that line and empty data after it.
    /// </summary>
    private async ValueTask EndAtUnwantedBodyAsync(Http2StreamFrame frame, CancellationToken cancellationToken)
    {
        isResponseEnded = true;
        bool endsShort = frame.IsEndStream && IsShortOfPromisedLength;
        if (endsShort || bodyBytesReceived > promisedBodyLength)
        {
            string invalidFrame = endsShort
                ? HttpTransferMessages.Http2MessagingViolationReceived(streamId, FrameText(frame))
                : HttpTransferMessages.Http2ProtocolErrorFrameReceived(streamId, FrameText(frame));
            await ResetAtUnwantedDataAsync(invalidFrame, endsShort ? frame.Content : ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
            return;
        }

        ReportUnwantedData(frame.Content);
    }

    /// <summary>
    /// Resets the stream at a malformed DATA frame of a body that is not wanted (-I): reports
    /// <paramref name="dataBeforeReset" />, when there is any, then the invalid-frame line, then empty data.
    /// </summary>
    private async ValueTask ResetAtUnwantedDataAsync(string invalidFrame, ReadOnlyMemory<byte> dataBeforeReset, CancellationToken cancellationToken)
    {
        if (!dataBeforeReset.IsEmpty)
        {
            ReportUnwantedData(dataBeforeReset);
        }

        await ResetUnwantedBodyAsync(invalidFrame, cancellationToken).ConfigureAwait(false);
        ReportUnwantedData(ReadOnlyMemory<byte>.Empty);
    }

    /// <summary>Reports data of a body that is not wanted (-I), unless the response is abandoned.</summary>
    private void ReportUnwantedData(ReadOnlyMemory<byte> data)
    {
        if (!isBodyAbandoned)
        {
            openedLines?.UnwantedDataReceived(data);
        }
    }

    /// <summary>
    /// Resets the stream for a malformed body that is not wanted (-I), which does not fail the
    /// transfer: the <c>-v</c> line <paramref name="invalidFrame" />, then RST_STREAM PROTOCOL_ERROR.
    /// </summary>
    private async ValueTask ResetUnwantedBodyAsync(string invalidFrame, CancellationToken cancellationToken)
    {
        openedLines?.InvalidFrameReceived(invalidFrame);
        await ResetProtocolErrorQuietlyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Ends the response when its last frame came, unless its body is wanted and shorter than its
    /// <c>content-length</c>, which nghttp2 resets the stream for (RFC 9113 section 8.1.1).
    /// A head that itself ends the stream short is refused before this (<see cref="IsHeadTakenAsync" />).
    /// </summary>
    private async ValueTask EndResponseAsync(Http2StreamFrame frame, CancellationToken cancellationToken)
    {
        if (frame.IsEndStream && isFinalHeadReceived && !EndsAtFinalHead && bodyBytesReceived != (promisedBodyLength ?? bodyBytesReceived))
        {
            await ResetMalformedStreamAsync(HttpTransferMessages.Http2MessagingViolationReceived(streamId, FrameText(frame)), cancellationToken).ConfigureAwait(false);
            return;
        }

        TakeEndOfStream(frame.IsEndStream);
    }

    private void TakeEndOfStream(bool isEndStream)
    {
        isResponseEnded = isEndStream;
        isAnsweredInSuccess = isEndStream && !isErrorStatusReceived;
    }

    /// <summary>Gives how curl 8.23.0 prints <paramref name="frame" /> in its invalid-frame line.</summary>
    private static string FrameText(Http2StreamFrame frame) => frame.Type == Http2FrameType.Headers
        ? HttpTransferMessages.Http2HeadersFrame(frame.Content.Length, frame.IsEndStream)
        : HttpTransferMessages.Http2DataFrame(frame.Content.Length, frame.IsEndStream);

    /// <summary>Resets the stream for a malformed response with one <c>-v</c> line, exit 92: the line is its message.</summary>
    private ValueTask ResetMalformedStreamAsync(string invalidFrame, CancellationToken cancellationToken) =>
        ResetMalformedStreamAsync(CurlExitCode.Http2Stream, [invalidFrame], cancellationToken);

    /// <summary>
    /// Resets the stream for a malformed response as nghttp2 1.71.0 does: RST_STREAM with
    /// PROTOCOL_ERROR, the connection staying up (BL-6493; curl 8.18.0 with nghttp2 1.68.0 shut the
    /// connection down with GOAWAY and exited 16). The failure is thrown by the stream's next read,
    /// after the bytes curl wrote before it. Its <c>-v</c> lines are <paramref name="infoLines" />;
    /// its message is the first of them, as curl keeps the first message of a transfer.
    /// </summary>
    private async ValueTask ResetMalformedStreamAsync(CurlExitCode exitCode, string[] infoLines, CancellationToken cancellationToken)
    {
        failureAfterReceivedBytes = new HttpTransferException(exitCode, infoLines[0]) { InfoLines = infoLines, LeavesConnectionIntact = true };
        await ResetProtocolErrorQuietlyAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends RST_STREAM PROTOCOL_ERROR for a response that broke the protocol. A peer that has
    /// already gone cannot be sent it, which changes nothing about how the transfer ends: the
    /// session is told the peer has gone.
    /// </summary>
    private async ValueTask ResetProtocolErrorQuietlyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await ResetAsync(Http2ErrorCode.ProtocolError, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The transport is already gone; there is no one left to tell.
            session.MarkPeerGone();
        }
    }

    /// <summary>
    /// Gives the head's first <c>content-length</c> that nghttp2 does not ignore, or
    /// <see langword="null" /> when it has none. A field whose value holds a CR, LF or NUL is
    /// skipped (<see cref="Http2ResponseHead.IsIgnored" />), as <see cref="Http2ResponseHead.IndexOfInvalidField" />
    /// skips it; every other one is already checked by that method.
    /// </summary>
    private static long? ContentLengthOf(IReadOnlyList<HeaderField> fields) =>
        fields.Where(field => field.Name == "content-length" && !Http2ResponseHead.IsIgnored(field)).Select(field => (long?)long.Parse(field.Value, NumberStyles.None, CultureInfo.InvariantCulture)).FirstOrDefault();

    /// <summary>Gives the status line and header lines curl writes for a head it fails part way through: no empty line.</summary>
    private byte[] HeadWithoutEmptyLine(int statusCode, IReadOnlyList<HeaderField> fields) =>
        Http2ResponseHead.Format(session.VersionName, statusCode, Http2ResponseHead.FieldsWritten(statusCode, fields))[..^2];

    /// <summary>The exit 16 message curl gives for a header field nghttp2 rejects (measured, BL-3667 Notes).</summary>
    private static string InvalidHeaderFieldReceived(int streamId, HeaderField field) =>
        string.Create(CultureInfo.InvariantCulture, $"Invalid HTTP header field was received: frame type: 1, stream: {streamId}, name: [{field.Name}], value: [{field.Value}]");

    /// <summary>
    /// Resets the stream with PROTOCOL_ERROR for a malformed response - DATA after an informational head, before the final one -
    /// as nghttp2 does, and gives the exit 92 failure to throw: curl 8.23.0 prints the invalid-frame
    /// line (<c>error -505: Protocol error</c>, BL-6493) where 8.18.0 printed that the stream was not closed cleanly.
    /// </summary>
    private async ValueTask<HttpTransferException> ResetMalformedAsync(Http2StreamFrame frame, CancellationToken cancellationToken)
    {
        await ResetAsync(Http2ErrorCode.ProtocolError, cancellationToken).ConfigureAwait(false);
        return new HttpTransferException(CurlExitCode.Http2Stream, HttpTransferMessages.Http2ProtocolErrorFrameReceived(streamId, FrameText(frame))) { LeavesConnectionIntact = true };
    }

    /// <summary>
    /// Resets the stream with PROTOCOL_ERROR for a response head whose <c>:status</c> is not
    /// three digits, as nghttp2 does, and gives the failure curl 8.22.0 reports (CGR-142,
    /// measured, BL-3912 Notes): exit 92 naming the invalid field when the head has a
    /// <c>:status</c>, and the invalid HEADERS frame when it has none: exit 92 for an empty header block
    /// (curl 8.23.0, STD-424), exit 8 when it carries regular fields, as <see cref="RejectInvalidFieldAsync" />
    /// does (STD-480, measured with curl 8.22.0 Windows).
    /// </summary>
    private async ValueTask<HttpTransferException> RejectHeadWithoutValidStatusAsync(Http2StreamFrame frame, IReadOnlyList<HeaderField> fields, CancellationToken cancellationToken)
    {
        await ResetAsync(Http2ErrorCode.ProtocolError, cancellationToken).ConfigureAwait(false);
        HeaderField status = fields.FirstOrDefault(field => field.Name == ":status");
        if (status.Name is not null)
        {
            return new HttpTransferException(CurlExitCode.Http2Stream, InvalidHeaderFieldReceived(streamId, status));
        }

        CurlExitCode exitCode = fields.Count > 0 ? CurlExitCode.WeirdServerReply : CurlExitCode.Http2Stream;
        return new HttpTransferException(exitCode, HttpTransferMessages.Http2HeadWithoutStatusReceived(streamId, frame.Content.Length, frame.IsEndStream));
    }

    /// <summary>Resets the stream with <paramref name="errorCode" /> and logs the RST_STREAM sent.</summary>
    private async ValueTask ResetAsync(Http2ErrorCode errorCode, CancellationToken cancellationToken)
    {
        isAnsweredInSuccess = false;
        await session.ResetStreamAsync(streamId, errorCode, cancellationToken).ConfigureAwait(false);
        FrameLog.FrameSent("RST_STREAM", streamId, ResetPayloadLength);
    }
}
