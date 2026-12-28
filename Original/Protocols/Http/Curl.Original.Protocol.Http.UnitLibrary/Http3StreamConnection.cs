using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using Curl.Http2;
using Curl.Http3;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// One HTTP/3 request stream presented as the connection an HTTP/1.1 exchange runs on, as
/// curl's HTTP/3 layer presents it to its HTTP/1 code (BL-731, ADR-0172). The first write is
/// the request head <see cref="HttpRequestHeadFormatter" /> formats, sent on a new
/// bidirectional QUIC stream as one <c>HEADERS</c> frame (<see cref="Http2RequestHeaders" />,
/// encoded with QPACK); later writes are the body, sent as <c>DATA</c> frames, the last one
/// ending the stream when the body's length is known. Reads give each response head as
/// <see cref="Http2ResponseHead" /> formats it, <c>HTTP/3 200 \r\n</c>, then the body's
/// <c>DATA</c>, then zero once the stream has ended; trailers are kept in
/// <see cref="TrailerBytes" />; <c>DATA</c> or another <c>HEADERS</c> after the trailers, and a 204 whose
/// <c>content-length</c> is not <c>0</c>, fail with exit 56, and a 204's <c>content-length: 0</c> is left out of the
/// head, as curl 8.24.0 does (BL-7014).
/// </summary>
/// <remarks>
/// Failures are the ones curl 8.21.0's <c>cf-ngtcp2.c</c> reports (ADR-0144 section 7,
/// ADR-0172, ADR-0187): a stream the server resets is exit 95, or 18 once body bytes have
/// arrived, with <c>HTTP/3 stream &lt;id&gt; reset by server (error 0x&lt;hex&gt;
/// &lt;name&gt;)</c>, and ends only its stream, marked
/// <see cref="HttpTransferException.LeavesConnectionIntact" /> (BL-5997). A response head
/// with no valid <c>:status</c>, which this client resets with <c>H3_MESSAGE_ERROR</c> as
/// nghttp3 does, fails the same way but is not so marked. A reset with
/// <c>H3_REQUEST_REJECTED</c> stops the session taking new streams and is exit 56 marked
/// <see cref="HttpTransferException.IsStreamRefused" />, for the handler to send the request
/// again; a reset with <c>H3_NO_ERROR</c>, or with any other code after the final head when
/// no body is wanted, ends the stream as its end would, but without the content-length check a
/// FIN gets, so a body cut short is the body reader's exit 18 (STD-384). A stream that ends before the final
/// head is exit 95; frames or field sections that break RFC 9114 or RFC 9204 are exit 56 with
/// nghttp3's error name, as is a connection error on the server's control or QPACK streams
/// (<see cref="Http3Session.ConnectionError" />), which fails the next read and any read it
/// interrupts; a request stream the connection cannot open is exit 55 with <c>cannot open
/// bidi streams</c> (ADR-0245); and a lost connection is the exit code and message its
/// <see cref="MultiplexedConnectionFailedException" /> carries.
/// </remarks>
/// <param name="session">The connection's HTTP/3 session.</param>
/// <param name="scheme">The URL's scheme, sent as <c>:scheme</c>.</param>
/// <param name="bodyLength">The request body's length, 0 when there is none, or <see langword="null" /> when unknown.</param>
/// <param name="ignoresBody">
/// <see langword="true" /> when no response body is wanted (<c>-I</c>), so a reset after the
/// final head ends the stream instead of failing it.
/// </param>
/// <param name="openedLines">Reports curl's <c>-v</c> lines for the stream once it is opened, or <see langword="null" /> for none.</param>
/// <param name="frameLog">Where the stream's frames are logged (BL-1073); <see cref="HttpFrameLog.Silent" /> for nowhere.</param>
/// <param name="trace">Writes the stream's <c>--trace-config http/3</c> lines (BL-1168); one made with no events writes none.</param>
internal sealed class Http3StreamConnection(Http3Session session, string scheme, long? bodyLength, bool ignoresBody, HttpStreamOpenedLines? openedLines, HttpFrameLog frameLog, Http3StreamTrace trace) : IHttpStreamConnection
{
    /// <summary>
    /// The longest payload of a frame other than <c>DATA</c> read off a request stream, which
    /// is read whole; <c>DATA</c> of any length streams through <see cref="dataBuffer" />
    /// (ADR-0172, BL-838).
    /// </summary>
    internal const long MaximumFramePayloadLength = Http3ClientRequestStream.MaximumFramePayloadLength;

    /// <summary>The most <c>DATA</c> payload bytes one read off the stream takes.</summary>
    internal const int DataBufferLength = 16 * 1024;

    /// <summary>
    /// The most body bytes one write to the QUIC stream carries, as curl's 64 KiB upload buffer
    /// does: between two writes the stream can learn that the server stopped reading (BL-6402).
    /// </summary>
    internal const int UploadSliceLength = 64 * 1024;

    private readonly byte[] dataBuffer = new byte[DataBufferLength];

    // Concurrent, because the upload takes frames too while a read of the response waits.
    private readonly ConcurrentQueue<ReadOnlyMemory<byte>> received = new();

    // Held while a frame is taken, so that a read of the response and the upload do not both take one.
    private readonly SemaphoreSlim receiving = new(1, 1);

    private readonly CancellationTokenSource streamGivenUp = new();

    // A read of the next frame begun while the request was still being sent, which whoever waits next goes on waiting for.
    private Task<Http3FrameOrData>? pendingFrame;

    private volatile int framesTaken;

    private bool isReceiveFailed;

    // What a frame taken by the upload failed with after a head had arrived, thrown once what came before it is read.
    private HttpTransferException? failureWhileSending;

    private readonly MemoryStream trailers = new();

    private ReadOnlyMemory<byte> unread;

    private Http3ClientRequestStream? request;

    private long bodyBytesSent;

    private long bodyBytesReceived;

    private bool isRequestEnded;

    private bool isResponseEnded;

    // The failure of a malformed field section, thrown by the read after the status line and the fields before the bad one are read (STD-421).
    private HttpTransferException? malformedFieldsFailure;

    private bool isEndedByReset;

    private bool isFinalHeadReceived;

    private bool isTrailerSectionReceived;

    private bool isErrorStatusReceived;

    private bool isHeadRequest;

    private long? promisedBodyLength;

    /// <summary>
    /// Gets or sets whether a final status of 300 or above stops the request's body being sent, as
    /// it does when the request did not wait for <c>100 Continue</c> (measured with curl 8.24.0, BL-7382) and once that wait has run out.
    /// </summary>
    internal bool StopsUploadAtErrorStatus { get; set; }

    /// <summary>
    /// Gets whether such a status has arrived under <see cref="StopsUploadAtErrorStatus" />: the
    /// body writer then sends no further piece, and the request is not ended.
    /// </summary>
    internal bool IsUploadStopped => StopsUploadAtErrorStatus && isErrorStatusReceived;

    /// <summary>Gets a value indicating whether a final 2xx head has been received.</summary>
    internal bool HasReceivedFinal2xx => isFinalHeadReceived && !isErrorStatusReceived;

    /// <summary>
    /// Gets whether the server asked the stream to stop sending (STOP_SENDING) while the body went
    /// out: the body writer sends no further piece, and the stream is not ended again (BL-6402).
    /// </summary>
    internal bool IsUploadStoppedByServer { get; private set; }

    /// <summary>Gets how many body bytes were kept from going out by the server's STOP_SENDING, an error status, a reset or a lost connection.</summary>
    internal long BodyBytesNotSent { get; private set; }

    /// <summary>
    /// Takes the count of body bytes kept from going out (<see cref="BodyBytesNotSent" />) in the write
    /// just made, so the body writer does not count them as sent.
    /// </summary>
    /// <returns>The bytes not sent, 0 when the write went out whole.</returns>
    public long TakeBodyBytesNotSent()
    {
        long notSent = BodyBytesNotSent;
        BodyBytesNotSent = 0;
        return notSent;
    }

    /// <summary>Gets a value indicating that QUIC traffic is always encrypted.</summary>
    public bool IsSecure => true;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => session.RemoteEndPoint;

    /// <inheritdoc />
    public ReadOnlyMemory<byte> TrailerBytes => trailers.ToArray();

    /// <inheritdoc />
    /// <exception cref="HttpTransferException">The stream or connection failed (exit 18, 56, 95 or the connection's own).</exception>
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        trace.Flush();
        ReportCancelledStreamsClosed();
        while (unread.IsEmpty)
        {
            int framesSeen = framesTaken;
            if (received.TryDequeue(out unread))
            {
                continue;
            }

            if (failureWhileSending is not null)
            {
                throw failureWhileSending;
            }

            if (isResponseEnded)
            {
                trace.Flush();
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
    /// <exception cref="HttpTransferException">The connection was lost (the connection's own exit code).</exception>
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            await StartAsync(buffer, cancellationToken).ConfigureAwait(false);
            return;
        }

        await SendDataAsync(buffer, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Does nothing: the QUIC stream sends what it is given.</summary>
    /// <param name="cancellationToken">Not used.</param>
    /// <returns>A completed task.</returns>
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <summary>
    /// Ends the request stream with an empty write carrying FIN, unless it has ended already
    /// (it had no body, or the last body write ended it) or a status stopped the upload
    /// (<see cref="IsUploadStopped" />).
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the stream's end is sent.</returns>
    /// <exception cref="HttpTransferException">The connection was lost (the connection's own exit code).</exception>
    public async ValueTask EndRequestAsync(CancellationToken cancellationToken)
    {
        if (isRequestEnded || StopsSendingData)
        {
            return;
        }

        await WriteOnStreamAsync(() => request!.EndRequestAsync(cancellationToken)).ConfigureAwait(false);
        isRequestEnded = true;
    }

    /// <inheritdoc />
    /// <exception cref="HttpTransferException">The stream or connection failed (exit 18, 56, 95 or the connection's own).</exception>
    public async ValueTask ReadToEndAsync(CancellationToken cancellationToken)
    {
        while (!isResponseEnded)
        {
            await ReceiveFrameAsync(framesTaken, cancellationToken).ConfigureAwait(false);
            received.Clear();
        }

        trace.Flush();
        unread = ReadOnlyMemory<byte>.Empty;
    }

    /// <summary>Echoes a response head line as its <c>header:</c> trace line, before it is reported (BL-1208).</summary>
    /// <param name="line">The line about to be reported, its line end included.</param>
    internal void EchoResponseLineBefore(byte[] line) => trace.ResponseLineReporting(request!.StreamId, line);

    /// <summary>Echoes the response's status line as its <c>status:</c> trace line, after it is reported (BL-1208).</summary>
    /// <param name="line">The line just reported, its line end included.</param>
    internal void EchoResponseLineAfter(byte[] line) => trace.ResponseLineReported(request!.StreamId, line);

    /// <summary>
    /// Reads what has already arrived of a response <c>-f</c>, <c>--max-filesize</c> or a failed
    /// write ended, without waiting for more, and drops its body: curl takes those frames in
    /// before it gives the stream up, so a stream whose end came with them is closed and not
    /// cancelled (measured, BL-5983, BL-5996, ADR-1414, ADR-1415). A read that fails stops the
    /// reading, and the stream is left to be cancelled.
    /// </summary>
    /// <returns>A task that completes at the response's end or when nothing more has arrived.</returns>
    internal async ValueTask ReadArrivedResponseAsync()
    {
        using CancellationTokenSource noWait = new();
        try
        {
            while (!isResponseEnded)
            {
                ValueTask read = ReceiveFrameAsync(framesTaken, noWait.Token);
                if (!read.IsCompleted)
                {
                    await noWait.CancelAsync().ConfigureAwait(false);
                }

                await read.ConfigureAwait(false);
                received.Clear();
            }
        }
        catch (Exception stopped) when (stopped is OperationCanceledException or HttpTransferException)
        {
            // Nothing more has arrived, or the stream or connection failed: the transfer's failure stands.
        }

        trace.Flush();
    }

    /// <summary>
    /// Gives up the stream of a transfer that timed out, as curl's HTTP/3 layer does
    /// (<see cref="Http3ClientRequestStream.CancelAsync" />, measured, BL-5978), of one <c>-f</c>
    /// (BL-5983), <c>--max-filesize</c> or a failed write (BL-5996) ended, or of one whose upload
    /// a status stopped, once its response is read
    /// (ADR-1411), or of one the server reset while its request was still being sent (BL-5997),
    /// unless it was never opened
    /// or has ended both ways. A connection too broken to send that takes no new stream. A stream
    /// cancelled before its response ended is kept for the next read on the connection to write
    /// curl's <c>quic close</c> trace line for it (BL-5982, ADR-1412).
    /// </summary>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the cancellation is sent or the send has failed.</returns>
    internal async ValueTask CancelUnlessEndedBothWaysAsync(CancellationToken cancellationToken)
    {
        if (request is null || (isRequestEnded && isResponseEnded))
        {
            return;
        }

        await streamGivenUp.CancelAsync().ConfigureAwait(false);
        try
        {
            await request.CancelAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            session.StopNewStreams();
            return;
        }

        if (!isResponseEnded)
        {
            session.AddCancelledStream(request.StreamId);
        }
    }

    /// <summary>
    /// Marks the transfer on this stream done with the session and writes curl's
    /// <c>--trace-config http/3</c> lines for it (<see cref="Http3StreamTrace.TransferDone" />, BL-1208).
    /// Nothing for a stream a time limit cut off before it opened.
    /// </summary>
    /// <param name="connectionNumber">The connection's number, as in <c>Connection #&lt;n&gt;</c>.</param>
    internal void ReportTransferDone(long connectionNumber)
    {
        if (request is null)
        {
            return;
        }

        (long? streamsLeft, int streamsInUse) = session.EndRequestStream();
        trace.TransferDone(request.StreamId, connectionNumber, streamsLeft, streamsInUse);
    }

    /// <summary>
    /// Does nothing: the session disposes every stream it opened when it is disposed.
    /// </summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // curl's failf writes the loss as a -v line too, the ERR_DRAINING of a connection the server closed among them (BL-7429).
    private static HttpTransferException Lost(MultiplexedConnectionFailedException lost) => HttpTransferException.Failf(lost.ExitCode, lost.Message);

    private void ReportCancelledStreamsClosed()
    {
        while (session.TryTakeCancelledStream(out long streamId))
        {
            trace.CancelledStreamClosed(streamId);
        }
    }

    /// <summary>
    /// Gives nghttp3's name for an HTTP/3 error as <c>nghttp3_strerror</c> gives it, such as
    /// <c>ERR_H3_FRAME_UNEXPECTED</c> for <see cref="Http3ErrorCode.FrameUnexpected" />.
    /// </summary>
    /// <param name="errorCode">The HTTP/3 error.</param>
    /// <returns>nghttp3's name for it.</returns>
    internal static string Nghttp3ErrorName(Http3ErrorCode errorCode) => "ERR_H3_" + UpperSnakeCase(errorCode.ToString());

    /// <summary>
    /// Gives a Pascal-case enumeration member's name in nghttp3's upper snake case, such as
    /// <c>FRAME_UNEXPECTED</c> for <c>FrameUnexpected</c>.
    /// </summary>
    /// <param name="name">The member's name.</param>
    /// <returns>The name in upper snake case.</returns>
    internal static string UpperSnakeCase(string name) =>
        string.Concat(name.Select((letter, index) => index > 0 && char.IsUpper(letter) ? $"_{letter}" : $"{letter}")).ToUpperInvariant();

    private static HttpTransferException ReadStreamFailed(string errorName) =>
        new(CurlExitCode.RecvError, HttpTransferMessages.Http3ReadStreamFailed(errorName));

    private async ValueTask StartAsync(ReadOnlyMemory<byte> head, CancellationToken cancellationToken)
    {
        isRequestEnded = bodyLength == 0;
        try
        {
            request = await session.OpenRequestStreamAsync(frameLog, cancellationToken, trace).ConfigureAwait(false);
        }
        catch (MultiplexedConnectionFailedException lost)
        {
            throw Lost(lost);
        }

        List<HeaderField> fields = Http2RequestHeaders.Of(head.Span, scheme);
        isHeadRequest = fields.Contains(new HeaderField(":method", "HEAD"));
        openedLines?.Report(session.VersionName, request.StreamId, fields);
        int sectionLength = 0;
        await WriteOnStreamAsync(async () => sectionLength = await request.SendHeadersAsync(fields, isRequestEnded, cancellationToken).ConfigureAwait(false)).ConfigureAwait(false);
        frameLog.FrameSent("HEADERS", request.StreamId, sectionLength);
    }

    private async ValueTask SendDataAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken)
    {
        if (data.IsEmpty)
        {
            return;
        }

        bodyBytesSent += data.Length;
        bool isLast = bodyBytesSent == bodyLength;
        ReadOnlyMemory<byte> remaining = data;
        while (!remaining.IsEmpty)
        {
            ReadOnlyMemory<byte> slice = remaining[..Math.Min(remaining.Length, UploadSliceLength)];
            remaining = remaining[slice.Length..];
            bool endsRequest = isLast && remaining.IsEmpty;
            if (!await IsSliceSentAsync(slice, endsRequest, cancellationToken).ConfigureAwait(false))
            {
                BodyBytesNotSent += slice.Length + remaining.Length;
                return;
            }

            frameLog.FrameSent("DATA", request!.StreamId, slice.Length);
        }

        isRequestEnded = isLast;
    }

    /// <summary>
    /// Sends one slice of the body, taking the frames that arrive while flow control holds it up, and tells whether it went
    /// out: the server's STOP_SENDING (curl 8.23.0 stops the upload there, BL-6402), an error status, a reset or a lost
    /// connection ends the upload first (BL-7382).
    /// </summary>
    private async ValueTask<bool> IsSliceSentAsync(ReadOnlyMemory<byte> slice, bool endsRequest, CancellationToken cancellationToken)
    {
        if (StopsSendingData)
        {
            return false;
        }

        using CancellationTokenSource writing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task written = request!.SendDataAsync(slice, endsRequest, writing.Token).AsTask();
        try
        {
            await ReceiveUntilWrittenAsync(written, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            LetGoOfHeldUpWrite(writing);
        }

        return await IsWrittenAsync(written, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Ends the write <paramref name="writing" /> covers if it is still held up; the stream is reset with its bytes.</summary>
    private static void LetGoOfHeldUpWrite(CancellationTokenSource writing) => writing.Cancel();

    private async ValueTask ReceiveUntilWrittenAsync(Task written, CancellationToken cancellationToken)
    {
        while (!written.IsCompleted)
        {
            int framesSeen = framesTaken;
            await FrameTakenWhileSending(cancellationToken).ConfigureAwait(false);
            if (StopsSendingData)
            {
                return;
            }

            if (isResponseEnded)
            {
                // Nothing more comes on the stream; how the write ends is told by IsWrittenAsync.
                HandOverIfAnswered(written);
                await AwaitOutOfTurnAsync(Task.WhenAny(written)).ConfigureAwait(false);
                return;
            }

            await ReceiveUnlessWrittenAsync(written, framesSeen, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public HttpUploadTurns? Turns { get; set; }

    /// <inheritdoc />
    public async ValueTask<bool> IsStoppedWhileWaitingAsync(Task held, CancellationToken cancellationToken)
    {
        while (!held.IsCompleted && Turns is { AreTaken: false } && !StopsSendingData && !isResponseEnded)
        {
            int framesSeen = framesTaken;
            await FrameTakenWhileSending(cancellationToken).ConfigureAwait(false);
            await ReceiveUnlessWrittenAsync(held, framesSeen, cancellationToken).ConfigureAwait(false);
        }

        HandOverIfAnswered(held);
        return StopsSendingData;
    }

    /// <summary>Does nothing: a connection lost after the response ended is not reported (ADR-1976).</summary>
    public void ThrowFailureAfterUpload()
    {
    }

    /// <summary>Hands a response already received to its reader (<see cref="Turns" />) when the write of DATA is held up.</summary>
    private void HandOverIfAnswered(Task written)
    {
        if (Turns is { AreTaken: false } turns && HasReceivedFinal2xx && !written.IsCompleted)
        {
            turns.HandOver();
        }
    }

    private ValueTask AwaitOutOfTurnAsync(Task task) => Turns?.AwaitOutOfTurnAsync(task) ?? new ValueTask(task);

    /// <summary>Takes a frame for a read of the response, letting the upload beside it go on meanwhile.</summary>
    private ValueTask ReceiveForReadAsync(int framesSeen, CancellationToken cancellationToken)
    {
        ValueTask receive = ReceiveFrameAsync(framesSeen, cancellationToken);
        return Turns is { AreTaken: true } turns ? turns.AwaitResponseAsync(receive.AsTask(), isUploadToLookAgain: false) : receive;
    }

    private async ValueTask<bool> IsWrittenAsync(Task written, CancellationToken cancellationToken)
    {
        try
        {
            await written.ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (MultiplexedStreamResetException)
        {
            IsUploadStoppedByServer = true;
            isRequestEnded = true;
            return false;
        }
        catch (MultiplexedConnectionFailedException)
        {
            session.StopNewStreams();
            await ReceiveUntilLostAsync(cancellationToken).ConfigureAwait(false);
            isRequestEnded = true; // not even the end of the stream can be sent
            return false;
        }
    }

    /// <summary>Takes a frame, ending the wait for one, and losing none, when <paramref name="written" /> completes first.</summary>
    private async ValueTask ReceiveUnlessWrittenAsync(Task written, int framesSeen, CancellationToken cancellationToken)
    {
        using CancellationTokenSource waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task receive = ReceiveWhileSendingAsync(framesSeen, waiting.Token).AsTask();
        HandOverIfAnswered(written);
        await AwaitOutOfTurnAsync(Task.WhenAny(written, receive)).ConfigureAwait(false);
        await waiting.CancelAsync().ConfigureAwait(false);
        try
        {
            await receive.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // No frame had arrived: the next wait takes it.
        }
    }

    /// <summary>Takes what arrived before the connection was lost, whose failure or whose response's end then says how the transfer ends, as curl's does.</summary>
    private async ValueTask ReceiveUntilLostAsync(CancellationToken cancellationToken)
    {
        while (!StopsSendingData && !isResponseEnded)
        {
            await ReceiveWhileSendingAsync(framesTaken, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Takes a frame for the upload; a failure after a head arrived is kept for the read of the response (<see cref="ReadAsync" />).</summary>
    private async ValueTask ReceiveWhileSendingAsync(int framesSeen, CancellationToken cancellationToken)
    {
        try
        {
            await ReceiveFrameAsync(framesSeen, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpTransferException failure) when (InterimHeadsReceived > 0 || isFinalHeadReceived)
        {
            failureWhileSending = failure;
        }
    }

    /// <inheritdoc />
    public bool IsFailureWaiting => failureWhileSending is not null;

    // A 2xx that ends the response leaves the upload going, as curl does: the server may still be reading it.
    private bool StopsSendingData => IsUploadStopped || isReceiveFailed || isEndedByReset;

    /// <summary>Gets how many 1xx heads have been received.</summary>
    public int InterimHeadsReceived { get; private set; }

    /// <inheritdoc />
    public Func<CancellationToken, ValueTask> FrameTakenWhileSending { get; set; } = static _ => ValueTask.CompletedTask;

    private static async ValueTask WriteOnStreamAsync(Func<ValueTask> write)
    {
        try
        {
            await write().ConfigureAwait(false);
        }
        catch (MultiplexedConnectionFailedException lost)
        {
            throw Lost(lost);
        }
    }

    /// <summary>
    /// Takes the next frame, unless another caller has taken one since <paramref name="framesSeen" /> was
    /// <see cref="framesTaken" />: that one may be what the caller waits for.
    /// </summary>
    private async ValueTask ReceiveFrameAsync(int framesSeen, CancellationToken cancellationToken)
    {
        await receiving.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (framesSeen == framesTaken)
            {
                await TakeNextFrameAsync(cancellationToken).ConfigureAwait(false);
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

    private async ValueTask TakeNextFrameAsync(CancellationToken cancellationToken)
    {
        if (malformedFieldsFailure is not null)
        {
            throw malformedFieldsFailure;
        }

        Http3FrameOrData read = await ReadNextFrameOrDataAsync(cancellationToken).ConfigureAwait(false);
        switch (read.Frame)
        {
            case null when read.IsEndOfStream:
                ReceiveEnd();
                break;
            case null:
                ReceiveData(read.DataLength);
                break;
            case Http3HeadersFrame headers:
                ReceiveHeaders(headers);
                break;
            default:
                throw ReadStreamFailed(Nghttp3ErrorName(Http3ErrorCode.FrameUnexpected));
        }
    }

    /// <summary>
    /// Reads the next frame as <see cref="ReadFrameOrDataAsync" /> does. While the request is still being sent a caller may stop
    /// waiting part way through a frame, so the read itself goes on and the next caller waits for it.
    /// </summary>
    private async ValueTask<Http3FrameOrData> ReadNextFrameOrDataAsync(CancellationToken cancellationToken)
    {
        if (isRequestEnded && pendingFrame is null)
        {
            return await ReadFrameOrDataAsync(cancellationToken).ConfigureAwait(false);
        }

        pendingFrame ??= ReadFrameOrDataAsync(streamGivenUp.Token).AsTask();
        Http3FrameOrData read = await pendingFrame.WaitAsync(cancellationToken).ConfigureAwait(false);
        pendingFrame = null;
        return read;
    }

    /// <summary>
    /// Reads the next frame, or the next <c>DATA</c> bytes into <see cref="dataBuffer" />,
    /// unless a connection error on the server's control or QPACK streams failed the whole
    /// connection (<see cref="Http3Session.ConnectionError" />).
    /// </summary>
    private async ValueTask<Http3FrameOrData> ReadFrameOrDataAsync(CancellationToken cancellationToken)
    {
        if (session.ConnectionError is { } failed)
        {
            throw failed;
        }

        try
        {
            return await request!.ReadFrameOrDataAsync(dataBuffer, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (session.ConnectionError is { } connectionError)
        {
            // The session closed the connection under the read: its error is the cause.
            throw connectionError;
        }
        catch (MultiplexedStreamResetException reset) when (reset.ApplicationErrorCode == (long)Http3ErrorCode.RequestRejected)
        {
            session.StopNewStreams();
            string refusal = HttpTransferMessages.Http3StreamRefused(request!.StreamId);
            throw new HttpTransferException(CurlExitCode.RecvError, refusal) { IsStreamRefused = true, InfoLines = [refusal] };
        }
        catch (MultiplexedStreamResetException reset) when (reset.ApplicationErrorCode == (long)Http3ErrorCode.NoError || (isFinalHeadReceived && ignoresBody))
        {
            isEndedByReset = true;
            return Http3FrameOrData.EndOfStream;
        }
        catch (MultiplexedStreamResetException reset)
        {
            throw ResetByServer(reset.ApplicationErrorCode);
        }
        catch (MultiplexedConnectionFailedException lost)
        {
            throw Lost(lost);
        }
        catch (Http3Exception error)
        {
            throw ReadStreamFailed(Nghttp3ErrorName(error.ErrorCode));
        }
    }

    /// <summary>
    /// Takes the server's reset of the stream: logs and traces it, takes the response as ended,
    /// so only a request not yet ended is left to cancel, and gives its failure, which <c>-v</c>
    /// reports and which leaves the connection intact, as curl does (measured, BL-5997).
    /// </summary>
    private HttpTransferException ResetByServer(long errorCode)
    {
        frameLog.StreamResetReceived(request!.StreamId, errorCode);
        trace.StreamReset(request.StreamId, errorCode);
        isResponseEnded = true;
        return Reset(errorCode);
    }

    /// <summary>
    /// Gives the failure for a request stream reset with <paramref name="errorCode" />: exit
    /// 95, or exit 18 once body bytes have arrived, as <c>cf-ngtcp2.c</c> counts them. It also
    /// carries its <c>-v</c> line and leaves the connection intact.
    /// </summary>
    private HttpTransferException Reset(long errorCode)
    {
        string message = HttpTransferMessages.Http3StreamReset(request!.StreamId, errorCode);
        return new HttpTransferException(bodyBytesReceived > 0 ? CurlExitCode.PartialFile : CurlExitCode.Http3, message)
        {
            LeavesConnectionIntact = true,
            InfoLines = [message],
        };
    }

    private void ReceiveEnd()
    {
        if (!isFinalHeadReceived)
        {
            throw new HttpTransferException(CurlExitCode.Http3, HttpTransferMessages.Http3StreamClosedBeforeHead(request!.StreamId));
        }

        // Only a FIN short of content-length breaks the framing nghttp3 checks; a stream the server reset
        // with H3_NO_ERROR just ends, and the body reader then reports the bytes missing, exit 18 (STD-384).
        if (!ignoresBody && !isEndedByReset && bodyBytesReceived < promisedBodyLength)
        {
            throw BrokenMessageFraming();
        }

        isResponseEnded = true;
        trace.StreamClosed(request!.StreamId);
    }

    /// <summary>
    /// Takes a field section: a response head until the final one, then trailers.
    /// </summary>
    private void ReceiveHeaders(Http3HeadersFrame frame)
    {
        frameLog.FrameReceived("HEADERS", request!.StreamId, frame.EncodedFieldSection.Length);
        if (isTrailerSectionReceived)
        {
            throw BrokenMessageFraming();
        }

        IReadOnlyList<HeaderField> fields = Http2ResponseHead.Http3FieldsKept(Decode(frame), isFinalHeadReceived);
        int invalidIndex = Http2ResponseHead.IndexOfRejectedField(fields, isFinalHeadReceived);
        if (invalidIndex >= 0 || (!isFinalHeadReceived && Http2ResponseHead.StatusOf(fields) is null))
        {
            RejectMalformedFields(fields, invalidIndex);
            return;
        }

        if (isFinalHeadReceived)
        {
            ReceiveTrailers(fields);
            return;
        }

        ReceiveHead(fields);
    }

    private void ReceiveTrailers(IReadOnlyList<HeaderField> fields)
    {
        trailers.Write(Http2ResponseHead.FormatTrailers(fields));
        isTrailerSectionReceived = true;
    }

    private void ReceiveHead(IReadOnlyList<HeaderField> fields)
    {
        int statusCode = Http2ResponseHead.StatusOf(fields)!.Value;

        received.Enqueue(Http2ResponseHead.Format(session.VersionName, statusCode, Http2ResponseHead.FieldsWritten(statusCode, fields)));
        trace.HeadReceived(request!.StreamId, statusCode);
        isFinalHeadReceived = statusCode >= 200;
        InterimHeadsReceived += isFinalHeadReceived ? 0 : 1;
        isErrorStatusReceived = statusCode >= 300;
        promisedBodyLength = isFinalHeadReceived ? PromisedBodyLengthOf(statusCode, fields) : null;
    }

    /// <summary>
    /// Fails a field section nghttp3 finds malformed (RFC 9114 section 4.2: an uppercase name, a
    /// connection-specific field, a head with no valid <c>:status</c>): the status line and the
    /// lines before the bad field are written, then the stream is reset as for broken framing,
    /// so curl 8.23.0 exits 56 with the closing connection's error (BL-6620, STD-421). The failure is
    /// thrown by the next read, after the status line is read, so the response code is reported
    /// beside it (BL-6712).
    /// </summary>
    private void RejectMalformedFields(IReadOnlyList<HeaderField> fields, int invalidIndex)
    {
        List<HeaderField> fieldsBefore = isFinalHeadReceived ? [] : fields.Take(invalidIndex >= 0 ? invalidIndex : fields.Count).ToList();
        if (Http2ResponseHead.StatusOf(fieldsBefore) is { } writtenStatusCode)
        {
            byte[] head = Http2ResponseHead.Format(session.VersionName, writtenStatusCode, Http2ResponseHead.FieldsWritten(writtenStatusCode, fieldsBefore));
            received.Enqueue(head[..^2]);
        }

        malformedFieldsFailure = BrokenMessageFraming();
    }

    /// <summary>
    /// Gives the body length a final head promises as nghttp3 counts it (RFC 9114 section 4.1.2):
    /// none for a response to HEAD, a 204 or a 304, else its first <c>content-length</c> that is a
    /// decimal number, or <see langword="null" /> when it has none.
    /// </summary>
    private long? PromisedBodyLengthOf(int statusCode, IReadOnlyList<HeaderField> fields) =>
        HasNoBodyByRule(statusCode) ? 0 : ParsedContentLength(FirstContentLengthValue(fields));

    /// <summary>Tells whether the response has no body whatever its fields say: it answers HEAD, or is a 204 or a 304.</summary>
    private bool HasNoBodyByRule(int statusCode) => isHeadRequest || statusCode is 204 or 304;

    /// <summary>Gives the value of the first <c>content-length</c> field that is not ignored, or <see langword="null" /> when there is none.</summary>
    private static string? FirstContentLengthValue(IReadOnlyList<HeaderField> fields) =>
        fields.FirstOrDefault(field => field.Name == "content-length" && !Http2ResponseHead.IsIgnored(field)).Value;

    /// <summary>Gives <paramref name="value" /> as a length when it is a decimal number, else <see langword="null" />.</summary>
    private static long? ParsedContentLength(string? value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long length) ? length : null;

    /// <summary>
    /// Gives the failure for a response whose body breaks the framing its head promised: more DATA
    /// than <c>content-length</c> (or any for HEAD, 204 and 304), or a stream that ends short of it.
    /// nghttp3 fails the read with <c>NGHTTP3_ERR_MALFORMED_HTTP_MESSAGE</c>, curl closes the QUIC
    /// connection and prints the error its closing connection then reports, as for an oversized field
    /// (BL-6517, BL-6491).
    /// </summary>
    private HttpTransferException BrokenMessageFraming()
    {
        request!.Stream.Abort((long)Http3ErrorCode.MessageError);
        return new HttpTransferException(CurlExitCode.RecvError, HttpTransferMessages.Http3MessageFramingBroken);
    }

    /// <summary>
    /// Takes <c>DATA</c> bytes just read into <see cref="dataBuffer" />; they are read out
    /// before the buffer is read into again.
    /// </summary>
    private void ReceiveData(int count)
    {
        frameLog.FrameReceived("DATA", request!.StreamId, count);
        if (!isFinalHeadReceived)
        {
            throw ReadStreamFailed(Nghttp3ErrorName(Http3ErrorCode.FrameUnexpected));
        }

        // DATA past the promised length, or after the trailers, breaks the message's framing.
        if (isTrailerSectionReceived || bodyBytesReceived + count > promisedBodyLength)
        {
            throw BrokenMessageFraming();
        }

        // The upload may take the next DATA before this is read, so it gets a copy.
        ReadOnlyMemory<byte> data = dataBuffer.AsMemory(0, count);
        received.Enqueue(isRequestEnded ? data : data.ToArray());
        bodyBytesReceived += count;
        trace.DataReceived(request!.StreamId, count);
    }

    /// <summary>
    /// Decodes a field section. It never blocks: the session advertises no dynamic table and
    /// no blocked streams, so a section that refers to the dynamic table fails instead.
    /// </summary>
    private IReadOnlyList<HeaderField> Decode(Http3HeadersFrame frame)
    {
        try
        {
            return request!.DecodeFieldSection(frame);
        }
        catch (QpackException error) when (error.IsFieldTooLarge)
        {
            throw new HttpTransferException(CurlExitCode.RecvError, HttpTransferMessages.Http3HeaderTooLarge);
        }
        catch (QpackException)
        {
            throw ReadStreamFailed("ERR_QPACK_DECOMPRESSION_FAILED");
        }
    }
}
