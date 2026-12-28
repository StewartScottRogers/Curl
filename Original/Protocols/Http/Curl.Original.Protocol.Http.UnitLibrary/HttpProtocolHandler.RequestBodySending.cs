using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that sends the request body.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Sends the request body as <see cref="SendBodyAsync" /> does, and holds a send failure after a
    /// final 2xx answered a request that waited for <c>100 Continue</c> instead of throwing it, so that
    /// response is read and delivered first, as curl 8.22.0 does (measured, BL-4909).
    /// </summary>
    /// <returns>
    /// Whether the body was left unsent, as <see cref="SendBodyAsync" /> gives it, and the send
    /// failure held, or <see langword="null" /> for none.
    /// </returns>
    private static async ValueTask<(bool BodyLeftUnsent, HttpTransferException? SendFailedAfter2xx)> SendBodyBefore2xxAsync(
        ITransferContext context,
        HttpRequestFraming framing,
        IConnection responseConnection,
        HttpRequestBodyWriter upload,
        HttpEarlyResponseConnection? watch,
        HttpUploadDuringResponse? sending,
        HttpResponseHeadReader headReader,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await SendBodyAsync(context, framing, responseConnection, upload, watch, sending, headReader, cancellationToken).ConfigureAwait(false), null);
        }
        catch (HttpTransferException failure) when (failure.ExitCode == CurlExitCode.SendError && responseConnection is HttpContinueWaitConnection { AnsweredWithFinal2xx: true })
        {
            return (false, failure);
        }
    }

    /// <summary>
    /// Throws a send failure held by <see cref="SendBodyBefore2xxAsync" /> or by a held body's send
    /// once the response has been delivered, unless that response names
    /// <c>Connection: close</c>: curl 8.22.0 then ends the transfer with the response, exit 0, and
    /// otherwise reports <c>Send failure</c>, exit 55, after it (measured, BL-4909).
    /// </summary>
    /// <exception cref="HttpTransferException"><paramref name="sendFailedAfter2xx" />, when the response does not close the connection.</exception>
    private static void ThrowIfSendFailedUnlessClosing(HttpTransferException? sendFailedAfter2xx, HttpResponseHead actedOn)
    {
        if (sendFailedAfter2xx is not null && !HttpConnectionPersistence.NamesConnectionClose(actedOn))
        {
            throw sendFailedAfter2xx;
        }
    }

    /// <summary>
    /// Sends the request head and body, if there is one: the head alone when there is no body
    /// or the request waits for <c>100 Continue</c>, and else with the body's first read, so a
    /// body whose first read fails sends nothing (measured, BL-184 Notes); the body at once, or
    /// once <paramref name="responseConnection" /> has waited for <c>100 Continue</c> and not
    /// been answered with a final status instead.
    /// </summary>
    /// <returns>
    /// <see langword="true" /> when a final status, or the end of the connection, came during the
    /// wait and the body has not been sent (over HTTP/1.x a final status leaves it held,
    /// <see cref="HttpContinueWaitConnection.HoldsBody" />); <see langword="false" /> when the
    /// body was sent or there is none.
    /// </returns>
    private static async ValueTask<bool> SendBodyAsync(
        ITransferContext context,
        HttpRequestFraming framing,
        IConnection responseConnection,
        HttpRequestBodyWriter upload,
        HttpEarlyResponseConnection? watch,
        HttpUploadDuringResponse? sending,
        HttpResponseHeadReader headReader,
        CancellationToken cancellationToken)
    {
        if (framing.Body is not { } requestBody)
        {
            await upload.WriteHeldHeadAsync(cancellationToken).ConfigureAwait(false);
            return false;
        }

        FollowResponseDuringUpload(upload.ServerStoppableStream, framing, headReader);
        if (responseConnection is HttpContinueWaitConnection waiting)
        {
            await upload.WriteHeadBeforeContinueAsync(requestBody, cancellationToken).ConfigureAwait(false);
            waiting.InterimHeadArrived = headReader.ReadInterimHeadAsync;
            waiting.SendBody = token => sending is not null && watch is not null && waiting.AnsweredWithFinal2xx
                ? SendHeldBodyBesideTheResponseAsync(context.Events, framing, upload, requestBody, waiting, watch, sending, token)
                : SendHeldBodyAsync(context.Events, framing, upload, requestBody, waiting, token);
            if (!await waiting.WaitForContinueAsync(context.TimeProvider, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            ReportContinueWaitRanOut(context.Events, waiting);
            if (waiting.AnsweredWithInformational)
            {
                await headReader.ReadInterimHeadAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        // Every body goes out over HTTP/1.x with a watch or on an HTTP/2 or HTTP/3 stream, so it has a sender beside its response.
        ReadResponseBesideUpload(responseConnection, upload, watch, sending!, headReader);
        await sending!.SendAsync(requestBody, framing.IsChunked, cancellationToken).ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Readies what reads the response while the body is sent: over HTTP/1.x <paramref name="watch" />, and on an HTTP/2 or
    /// HTTP/3 stream the stream itself, which takes turns with the upload once a final status arrives while it is held up
    /// (<see cref="IHttpStreamConnection.Turns" />).
    /// </summary>
    private static void ReadResponseBesideUpload(IConnection responseConnection, HttpRequestBodyWriter upload, HttpEarlyResponseConnection? watch, HttpUploadDuringResponse sending, HttpResponseHeadReader headReader)
    {
        if (watch is null)
        {
            upload.ServerStoppableStream!.Turns = sending.Turns;
            return;
        }

        (responseConnection as HttpContinueWaitConnection)?.ReadOnThrough(watch);
        watch.InterimHeadArrived = headReader.ReadInterimHeadAsync;
        upload.EarlyResponseRead = watch;
    }

    /// <summary>
    /// Has <paramref name="stream" /> read each 1xx head that arrives while it sends the body, which reports and writes it
    /// at once, and the stream stop the body at an error status, as curl 8.24.0 does (measured, BL-7383, BL-7382 and BL-7428);
    /// for a request that waits for <c>100 Continue</c> <see cref="HttpContinueWaitConnection" /> decides that.
    /// </summary>
    private static void FollowResponseDuringUpload(IHttpStreamConnection? stream, HttpRequestFraming framing, HttpResponseHeadReader headReader)
    {
        if (stream is null)
        {
            return;
        }

        StopUploadAtErrorStatus(stream, !framing.AwaitsContinue);
        stream.FrameTakenWhileSending = async cancellationToken =>
        {
            // Once the response has its own reader, that reader reads every head.
            while (stream.Turns is not { AreTaken: true } && headReader.InterimHeadsRead < stream.InterimHeadsReceived)
            {
                await headReader.ReadInterimHeadAsync(cancellationToken).ConfigureAwait(false);
            }
        };
    }

    private static void StopUploadAtErrorStatus(IHttpStreamConnection stream, bool stops)
    {
        if (stream is Http3StreamConnection http3)
        {
            http3.StopsUploadAtErrorStatus = stops;
        }

        if (stream is Http2StreamConnection http2)
        {
            http2.StopsUploadAtErrorStatus = stops;
        }
    }

    /// <summary>Reports the request sent, unless its body is still being sent while the response is read, which reports it itself.</summary>
    private static void ReportRequestSentBeforeTheResponse(ITransferEvents events, HttpRequestFraming framing, HttpRequestBodyWriter upload, HttpUploadDuringResponse? sending, bool bodyLeftUnsent)
    {
        if (sending is not { IsBesideTheResponse: true })
        {
            ReportRequestSent(events, framing, upload, bodyLeftUnsent);
        }
    }

    /// <summary>
    /// Ends a body still being sent beside its response once that is delivered (<see cref="HttpUploadDuringResponse.FinishAsync" />),
    /// with curl 8.24.0's lines for one given up: a server that closed gets only the second (measured, BL-7363 Notes).
    /// </summary>
    /// <returns>What the sending failed with, or <see langword="null" />.</returns>
    private static async ValueTask<HttpTransferException?> EndSendingBesideTheResponseAsync(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload, HttpEarlyResponseConnection? watch, HttpUploadDuringResponse sending, CancellationToken cancellationToken)
    {
        // A stream's response never closes its connection, so its upload goes on to the end.
        (bool givenUp, HttpTransferException? failure) = await sending.FinishAsync(watch is not null && !KeepsConnectionOpen(plan, head)).ConfigureAwait(false);
        await EndStreamUploadBesideTheResponseAsync(upload, sending, cancellationToken).ConfigureAwait(false);
        if (givenUp && !watch!.EndedByServer)
        {
            plan.Context.Events.ReportInfo(HttpConnectionInfoLines.DoneReadingStopSending);
        }

        if (givenUp)
        {
            plan.Context.Events.ReportInfo(HttpConnectionInfoLines.AbortUpload(upload.BytesSent));
        }

        return AsCurlEndsIt(failure, upload.ServerStoppableStream);
    }

    /// <summary>
    /// Gives the failure of a body sent beside its response as curl ends the transfer: over HTTP/2 a broken pipe, which Linux
    /// gives a write after the server has reset the connection, is exit 18 with the send's words, not 55 (curl 8.24.0,
    /// measured, BL-7457).
    /// </summary>
    private static HttpTransferException? AsCurlEndsIt(HttpTransferException? failure, IHttpStreamConnection? stream) =>
        stream is Http2StreamConnection && failure is { ExitCode: CurlExitCode.SendError } && failure.Message == BrokenPipe
            ? HttpTransferException.Failf(CurlExitCode.PartialFile, failure.Message)
            : failure;

    // The words of a broken pipe, EPIPE, on the platform this runs on.
    private static readonly string BrokenPipe = CurlSocketErrorText.SendFailure(new IOException(null, new SocketException((int)SocketError.Shutdown)))!;

    /// <summary>
    /// Resets an HTTP/2 or HTTP/3 stream whose upload was cut short beside its response, and fails with what that upload met
    /// after the response had ended; nothing over HTTP/1.x or for a body not sent beside its response.
    /// </summary>
    private static async ValueTask EndStreamUploadBesideTheResponseAsync(HttpRequestBodyWriter upload, HttpUploadDuringResponse sending, CancellationToken cancellationToken)
    {
        if (upload.ServerStoppableStream is not { } stream || !sending.IsBesideTheResponse)
        {
            return;
        }

        stream.ThrowFailureAfterUpload();
        await ResetStoppedStreamUploadAsync(upload, false, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Starts sending a body held until the wait for <c>100 Continue</c> ran out after a final 2xx over HTTP/1.x, beside that
    /// response: a server that sends the body back as it reads it reads on only while its response is read (measured, BL-7363 Notes).
    /// </summary>
    private static async ValueTask SendHeldBodyBesideTheResponseAsync(
        ITransferEvents events,
        HttpRequestFraming framing,
        HttpRequestBodyWriter upload,
        HttpRequestBody requestBody,
        HttpContinueWaitConnection waiting,
        HttpEarlyResponseConnection watch,
        HttpUploadDuringResponse sending,
        CancellationToken cancellationToken)
    {
        events.ReportInfo(HttpConnectionInfoLines.DoneWaitingForContinue);
        waiting.ReadRestThrough(watch);
        upload.EarlyResponseRead = watch;
        watch.Turns.HandOver();
        await sending.SendAsync(requestBody, framing.IsChunked, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Sends a body held until the wait for <c>100 Continue</c> ran out after a final status, with
    /// curl 8.22.0's lines around it (measured, BL-5960 Notes), and keeps a send failure for after
    /// the response (<see cref="FinishSendingBodyAsync" />). On an HTTP/2 stream whose response
    /// has already ended, the body still goes out and then fails with exit 55 after
    /// <c>stream N closed</c>, the connection staying open, as curl 8.18.0's nghttp2 build does
    /// (measured, BL-5972 Notes).
    /// </summary>
    private static async ValueTask SendHeldBodyAsync(
        ITransferEvents events,
        HttpRequestFraming framing,
        HttpRequestBodyWriter upload,
        HttpRequestBody requestBody,
        HttpContinueWaitConnection waiting,
        CancellationToken cancellationToken)
    {
        Http2StreamConnection? answeredStream = waiting.Http2Stream is { IsResponseEnded: true } ended ? ended : null;
        if (answeredStream is not null)
        {
            answeredStream.SendBodyAfterResponseEnd();
            upload.LeaveSentDataUnreported();
        }

        events.ReportInfo(HttpConnectionInfoLines.DoneWaitingForContinue);
        try
        {
            await upload.WriteAsync(requestBody, framing.IsChunked, cancellationToken).ConfigureAwait(false);
            if (answeredStream is null)
            {
                ReportRequestSent(events, framing, upload, bodyLeftUnsent: false);
                return;
            }

            events.ReportInfo(HttpConnectionInfoLines.StreamClosed(answeredStream.StreamId));
            waiting.HeldSendFailure = new HttpTransferException(CurlExitCode.SendError, HttpTransferMessages.SendFailed) { LeavesConnectionIntact = true };
        }
        catch (HttpTransferException failure) when (failure.ExitCode == CurlExitCode.SendError)
        {
            waiting.HeldSendFailure = failure;
        }
    }

    /// <summary>
    /// Settles an unsent body once the final status's head is read. A held body, as curl 8.22.0
    /// does (measured, BL-5960 Notes): a response answered with a resend gives it up, an
    /// authentication retry after a 401 or 407 stopping the upload, which shuts the connection
    /// down (<see cref="AbandonsHeldUploadForAuthRetry" />, BL-6481); a status of
    /// 300 or above on a connection that stays open stops the upload, which shuts the connection
    /// down (<see cref="ReportUploadStopped" />); any other response leaves it held while it is
    /// read. A body left unsent on an HTTP/2 or HTTP/3 stream
    /// (<see cref="HttpContinueWaitConnection.StoppedStreamUpload" />) writes the same two stop
    /// lines unless a resend after a 417 answers it, and the connection stays open (measured, BL-5970 Notes).
    /// </summary>
    private static void SettleUnsentBodyAtHead(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload, IConnection responseConnection, bool discardsBody)
    {
        if (responseConnection is not HttpContinueWaitConnection waiting)
        {
            return;
        }

        if (waiting.HoldsBody)
        {
            LeaveEndedStreamsEmptyDataUnreported(waiting);
            StopOrKeepHolding(plan, head, retry, upload, waiting, discardsBody);
        }
        else if (waiting.StoppedStreamUpload)
        {
            ReportStreamUploadLeftUnsent(plan, head, retry, upload);
        }
    }

    /// <summary>
    /// Leaves unreported the empty data of a stream whose head ended it while the body is held:
    /// curl writes no <c>{ [0 bytes data]</c> for it (measured, BL-5972 Notes).
    /// </summary>
    private static void LeaveEndedStreamsEmptyDataUnreported(HttpContinueWaitConnection waiting)
    {
        if (waiting.Http2Stream is { IsResponseEnded: true } ended)
        {
            ended.LeavesEmptyDataUnreported = true;
        }
    }

    /// <summary>
    /// Gives up a held body that a resend, a followed redirect or the response's status stops, and else leaves it held.
    /// An authentication retry after a 401 or 407 also stops it, which shuts the connection down
    /// so the retry goes on a new one (<see cref="ReportHeldUploadAbandonedForAuthRetry" />).
    /// </summary>
    private static void StopOrKeepHolding(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload, HttpContinueWaitConnection waiting, bool discardsBody)
    {
        bool stops = retry is null ? discardsBody || StopsHeldUpload(plan, head) : AbandonsHeldUploadForAuthRetry(plan, head);
        if (stops)
        {
            upload.StopBeforeSending();
            ReportHeldUploadAbandonedForAuthRetry(plan, head, retry, upload);
        }

        if (stops || retry is not null)
        {
            waiting.Dispose();
        }
    }

    /// <summary>
    /// Finishes sending the body once the response is read: the rest of one kept sending past an
    /// error; a body still held, which goes out when its wait runs out on a connection that stays
    /// open, as an HTTP/2 or HTTP/3 stream's does, and is given up with curl 8.22.0's lines on one
    /// that closes (measured, BL-5960 Notes); the reset of an HTTP/2 or HTTP/3 stream whose upload a
    /// status stopped (measured over HTTP/2, BL-5972 Notes; ADR-1411); and then any send failure
    /// kept for after the response.
    /// </summary>
    /// <exception cref="HttpTransferException">The send failed and the response does not close the connection (exit 55).</exception>
    private static async ValueTask FinishSendingBodyAsync(
        HttpRequestPlan plan,
        HttpResponseHead head,
        HttpRequestBodyWriter upload,
        HttpEarlyResponseConnection? watch,
        HttpUploadDuringResponse? sending,
        IConnection responseConnection,
        HttpTransferException? sendFailedAfter2xx,
        CancellationToken cancellationToken)
    {
        await ResetStoppedStreamUploadAsync(upload, responseConnection is HttpContinueWaitConnection { StoppedStreamUpload: true }, cancellationToken).ConfigureAwait(false);
        if (responseConnection is HttpContinueWaitConnection waiting)
        {
            await SettleHeldBodyAfterResponseAsync(plan, head, waiting, cancellationToken).ConfigureAwait(false);
            sendFailedAfter2xx ??= waiting.HeldSendFailure;
        }

        if (sending is not null)
        {
            sendFailedAfter2xx ??= await EndSendingBesideTheResponseAsync(plan, head, upload, watch, sending, cancellationToken).ConfigureAwait(false);
        }

        await upload.WriteRestAfterResponseAsync(cancellationToken).ConfigureAwait(false);

        ThrowIfSendFailedUnlessClosing(sendFailedAfter2xx, head);
    }

    /// <summary>
    /// Resets the HTTP/2 or HTTP/3 stream whose upload was stopped, during the wait for <c>100 Continue</c>
    /// (<paramref name="stoppedDuringWait" />) or part way through the body, once its response is read; nothing when none was.
    /// </summary>
    private static ValueTask ResetStoppedStreamUploadAsync(HttpRequestBodyWriter upload, bool stoppedDuringWait, CancellationToken cancellationToken) =>
        (stoppedDuringWait || upload.CutShort, upload.ServerStoppableStream) switch
        {
            (true, Http3StreamConnection http3) => http3.CancelUnlessEndedBothWaysAsync(cancellationToken),
            (true, Http2StreamConnection http2) => http2.ResetUnendedRequestAsync(cancellationToken),
            _ => ValueTask.CompletedTask,
        };

    /// <summary>
    /// Resets a failed exchange's HTTP/2 stream whose response ended it with the upload unsent
    /// (<see cref="Http2StreamConnection.ResetUnendedRequestOfEndedResponseAsync" />); nothing on
    /// any other connection.
    /// </summary>
    private static ValueTask ResetFailedStreamUploadAsync(IHttpStreamConnection? requestStream, CancellationToken cancellationToken) =>
        requestStream is Http2StreamConnection stream ? stream.ResetUnendedRequestOfEndedResponseAsync(cancellationToken) : ValueTask.CompletedTask;

    /// <summary>Sends or gives up a body still held once the response is read.</summary>
    private static async ValueTask SettleHeldBodyAfterResponseAsync(HttpRequestPlan plan, HttpResponseHead head, HttpContinueWaitConnection waiting, CancellationToken cancellationToken)
    {
        if (!waiting.HoldsBody)
        {
            return;
        }

        // A stream's response does not close its connection, whatever its length (measured, BL-5972 Notes).
        if (waiting.IsMultiplexedStream || KeepsConnectionOpen(plan, head))
        {
            await waiting.SendHeldBodyAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        ReportUploadGivenUpAtClose(plan, head, 0);
        waiting.Dispose();
    }

    /// <summary>
    /// Tells whether the resend that answers <paramref name="head" /> gives up a body held for
    /// <c>100 Continue</c> and closes the connection: an authentication retry after a 401 or 407,
    /// as curl 8.23.0's <c>http_perhapsrewind</c> does (measured with
    /// <c>Record-CurlExchange.ps1 -RespondAfterBodyBytes 0</c>, BL-6481 Notes), so the retry goes
    /// on a new connection. Kept open, the server reads the unsent body's bytes as the next
    /// request (fitness finding STD-328). A 401 or 407 that closes its connection itself, such as
    /// an HTTP/1.0 one, leaves curl nothing to close, and a resend after a 417 keeps the connection.
    /// </summary>
    private static bool AbandonsHeldUploadForAuthRetry(HttpRequestPlan plan, HttpResponseHead head) =>
        head.StatusLine.StatusCode is 401 or 407 && KeepsConnectionOpen(plan, head);

    /// <summary>Tells whether <paramref name="head" /> stops a held upload: a status of 300 or above that leaves the connection open.</summary>
    private static bool StopsHeldUpload(HttpRequestPlan plan, HttpResponseHead head) =>
        head.StatusLine.StatusCode >= 300 && KeepsConnectionOpen(plan, head);

    /// <summary>Tells whether <paramref name="head" /> leaves its connection open.</summary>
    private static bool KeepsConnectionOpen(HttpRequestPlan plan, HttpResponseHead head) =>
        HttpConnectionPersistence.KeepsAlive(head, plan.Context.NoBody, plan.Options.PassesTransferCoding, plan.Options.IgnoreContentLength, plan.Options.TransferEncoding, IsThroughHttpProxy(plan.Options));

    /// <summary>Tells whether the body of <paramref name="head" /> runs until the server closes the connection.</summary>
    private static bool BodyRunsToClose(HttpRequestPlan plan, HttpResponseHead head) =>
        HttpConnectionPersistence.BodyRunsToClose(head, plan.Context.NoBody, plan.Options.PassesTransferCoding, plan.Options.IgnoreContentLength, plan.Options.TransferEncoding);

    /// <summary>
    /// Reports <c>Done waiting for 100-continue</c> before the body when the wait for
    /// <c>100 Continue</c> ran out with nothing received, as curl 8.21.0 does (measured,
    /// BL-449 Notes); nothing when a <c>100 Continue</c> ended it.
    /// </summary>
    private static void ReportContinueWaitRanOut(ITransferEvents events, HttpContinueWaitConnection waiting)
    {
        if (waiting.WaitRanOut)
        {
            events.ReportInfo(HttpConnectionInfoLines.DoneWaitingForContinue);
        }
    }
}
