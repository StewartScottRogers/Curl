using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that reports what became of the request body in the -v lines.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Reports what curl 8.24.0 writes before the first <c>Location</c> header of a redirect that <c>-L</c> follows
    /// (<see cref="IsFollowedLocation" />) when the request has a body that is not empty, whatever the redirect then does with
    /// it: a <c>307</c> sends it again, a <c>302</c> drops it (measured, BL-1213 and BL-7516 Notes). A body on its way, or sent,
    /// gives <c>Need to rewind upload for next request</c>, and <c>close instead of sending N more bytes</c> when the status cut
    /// it short (measured, BL-1527 Notes); one that still waits for <c>100 Continue</c>, or that a status on an HTTP/2 or HTTP/3
    /// stream left unsent, gives the second line alone, unless fewer than <see cref="LeastUnsentBytesClosedFor" /> bytes are left.
    /// </summary>
    private static void ReportUploadRewind(HttpRequestPlan plan, HttpRequestBodyWriter upload)
    {
        if (!SentNonEmptyBody(plan))
        {
            return;
        }

        if (upload.EarlyResponseWatch is { HoldsBody: true } or { StoppedStreamUpload: true })
        {
            ReportClosedInsteadOfSending(plan, string.Empty, upload);
            return;
        }

        plan.Context.Events.ReportInfo(HttpConnectionInfoLines.NeedToRewindUpload);
        ReportUploadClosed(plan.Context.Events, plan.Framing.KnownLength, upload);
    }

    /// <summary>Tells whether <paramref name="header" /> gives the target of a redirect that <c>-L</c> follows.</summary>
    private static bool IsFollowedLocation(HttpRequestPlan plan, HttpStatusLine statusLine, HttpResponseHeader header) =>
        plan.Options.FollowRedirects
            && statusLine.StatusCode is >= 300 and < 400
            && string.Equals(header.Name, "Location", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(header.Value);

    /// <summary>
    /// Reports <c>close instead of sending N more bytes</c> when the body was cut short, N being
    /// what was left of <paramref name="knownLength" />, or <c>unknown amount of</c> without one.
    /// </summary>
    private static void ReportUploadClosed(ITransferEvents events, long? knownLength, HttpRequestBodyWriter upload)
    {
        if (upload.CutShort)
        {
            events.ReportInfo(HttpConnectionInfoLines.CloseInsteadOfSending(knownLength, upload.BytesSent));
        }
    }

    /// <summary>
    /// Reports what curl 8.21.0 writes before the head's empty line when a final status arrived
    /// while the request body was being sent and cut it short (measured, BL-1527 Notes): nothing
    /// for one answered with a resend, which writes its own lines; <c>Keep sending data to get
    /// tossed away</c> for a redirect <c>-L</c> follows; and otherwise <c>HTTP error before end of
    /// send, stop sending</c> and <c>abort upload after having sent N bytes</c>. A body stopped
    /// while it still waited for <c>100 Continue</c> writes the last two, ending <c>abort
    /// upload</c>, for a followed redirect too (measured, BL-5960 Notes), unless that redirect left at least
    /// <see cref="LeastUnsentBytesClosedFor" /> bytes and so has its line already (<see cref="ReportUploadRewind" />, BL-7516). Nothing yet for a response that
    /// closes its connection (<see cref="ReportUploadStoppedByClosingResponse" />).
    /// </summary>
    private static void ReportUploadStopped(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload, HttpRequestPlan? retry, bool discardsBody)
    {
        if (!upload.CutShort || retry is not null)
        {
            return;
        }

        ITransferEvents events = plan.Context.Events;
        if (discardsBody && !upload.StoppedBeforeSending)
        {
            events.ReportInfo(HttpConnectionInfoLines.KeepSendingToTossAway);
        }
        else if (StopsBeforeEndOfSend(plan, head, upload, discardsBody))
        {
            ReportStopBeforeEndOfSend(events, upload);
        }
    }

    /// <summary>Tells whether a body cut short gets the stop lines with the head: it has no line of its own yet, and the connection stays open.</summary>
    private static bool StopsBeforeEndOfSend(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload, bool discardsBody) =>
        !IsClosedForFollowedRedirect(plan, upload, discardsBody) && !ClosesHttp1Connection(plan, head);

    /// <summary>Tells whether a followed redirect gave up a held body with the line that says so (<see cref="ReportUploadRewind" />).</summary>
    private static bool IsClosedForFollowedRedirect(HttpRequestPlan plan, HttpRequestBodyWriter upload, bool discardsBody) =>
        discardsBody && !HasLittleLeftToSend(plan, upload);

    /// <summary>
    /// Reports what curl 8.24.0 writes once an HTTP/1.x response that closes its connection, and stopped the body part way, has
    /// been read whole (measured, BL-7439 Notes): <c>we are done reading and this is set to close, stop send</c>, unless the
    /// server's close ended the response's body, and <c>abort upload after having sent N bytes</c>. Nothing for a redirect
    /// <c>-L</c> follows or a response answered with a resend.
    /// </summary>
    private static void ReportUploadStoppedByClosingResponse(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload, bool isStoppedAtHead, bool discardsBody)
    {
        if (isStoppedAtHead && !discardsBody && ClosesHttp1Connection(plan, head))
        {
            ReportUploadGivenUpAtClose(plan, head, upload.BytesSent);
        }
    }

    /// <summary>Reports the lines of a body given up because its response has been read and closes the connection.</summary>
    private static void ReportUploadGivenUpAtClose(HttpRequestPlan plan, HttpResponseHead head, long bytesSent)
    {
        ITransferEvents events = plan.Context.Events;
        if (!BodyRunsToClose(plan, head))
        {
            events.ReportInfo(HttpConnectionInfoLines.DoneReadingStopSending);
        }

        events.ReportInfo(HttpConnectionInfoLines.AbortUpload(bytesSent));
    }

    /// <summary>Tells whether <paramref name="head" /> is an HTTP/1.x response that closes its connection.</summary>
    private static bool ClosesHttp1Connection(HttpRequestPlan plan, HttpResponseHead head) =>
        head.StatusLine.Version.Major < 2 && !KeepsConnectionOpen(plan, head);

    /// <summary>
    /// The fewest unsent body bytes for which curl 8.23.0 writes <c>close instead of sending N more
    /// bytes</c> when an authentication retry or a followed redirect gives up a body; below it, curl's
    /// <c>little_upload_remains</c>, it writes the stop lines instead for a held body (measured, BL-6481 Notes)
    /// and leaves the line out for one being sent (measured, BL-7412 Notes).
    /// </summary>
    private const long LeastUnsentBytesClosedFor = 2000;

    /// <summary>
    /// Reports what curl 8.23.0 writes after the head's last header when an authentication retry
    /// after a 401 or 407 gives up a body held for <c>100 Continue</c> (measured with
    /// <c>Record-CurlExchange.ps1 -RespondAfterBodyBytes 0</c>, BL-6481 Notes): <c>close instead of
    /// sending N more bytes</c> for 2000 bytes or more, or <c>unknown amount of</c> for a chunked
    /// body, and else
    /// <c>HTTP error before end of send, stop sending</c> and <c>abort upload</c>; nothing when no
    /// retry gave it up (<paramref name="retry" /> is <see langword="null" />).
    /// </summary>
    private static void ReportHeldUploadAbandonedForAuthRetry(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload)
    {
        if (retry is null)
        {
            return;
        }

        if (!ReportClosedInsteadOfSending(plan, OngoingAuthPrefixOf(plan, head), upload))
        {
            ReportStopBeforeEndOfSend(plan.Context.Events, upload);
        }
    }

    /// <summary>
    /// Reports that a status on an HTTP/2 or HTTP/3 stream left the whole body unsent during the wait for <c>100 Continue</c>, as
    /// curl 8.24.0 does: the stop lines, after <c>close instead of sending N more bytes</c> when an authentication retry answers it and
    /// at least 2000 bytes were left (measured, BL-7440 Notes); nothing for a resend after a 417.
    /// </summary>
    private static void ReportStreamUploadLeftUnsent(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload)
    {
        if (IsAuthChallengeRetried(head, retry))
        {
            ReportClosedInsteadOfSending(plan, OngoingAuthPrefixOf(plan, head), upload);
        }
        else if (retry is not null)
        {
            return;
        }

        ReportStopBeforeEndOfSend(plan.Context.Events, upload);
    }

    /// <summary>
    /// Reports what curl 8.24.0 writes after <c>Need to rewind upload for next request</c> when the 401 or 407 that is answered
    /// with a retry arrived while the body was being sent and cut it short (measured, BL-7412 Notes): <c>close instead of sending
    /// N more bytes</c>, unless the response closes the connection itself or fewer than 2000 bytes are left, and then
    /// <c>Keep sending data to get tossed away</c>. The last bytes that are really sent get that line alone (measured, BL-7438 Notes).
    /// </summary>
    private static void ReportRunningUploadAtAuthRetry(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload, HttpUploadDuringResponse? sending)
    {
        if (!upload.CutShort && !IsRestSentBeforeResend(sending))
        {
            return;
        }

        if (LeavesConnectionOpen(plan, head))
        {
            ReportClosedInsteadOfSending(plan, OngoingAuthPrefixOf(plan, head), upload);
        }

        plan.Context.Events.ReportInfo(HttpConnectionInfoLines.KeepSendingToTossAway);
    }

    /// <summary>
    /// Reports <c>close instead of sending N more bytes</c>, behind <paramref name="prefix" />, or <c>unknown amount
    /// of</c> for a chunked body; nothing when fewer than <see cref="LeastUnsentBytesClosedFor" /> are left.
    /// </summary>
    /// <returns>Whether the line was reported.</returns>
    private static bool ReportClosedInsteadOfSending(HttpRequestPlan plan, string prefix, HttpRequestBodyWriter upload)
    {
        if (HasLittleLeftToSend(plan, upload))
        {
            return false;
        }

        plan.Context.Events.ReportInfo(prefix + HttpConnectionInfoLines.CloseInsteadOfSending(LengthKnownToCurl(plan), upload.BytesSent));
        return true;
    }

    /// <summary>Tells whether fewer than <see cref="LeastUnsentBytesClosedFor" /> bytes of the body are left, as far as curl knows its length.</summary>
    private static bool HasLittleLeftToSend(HttpRequestPlan plan, HttpRequestBodyWriter upload) =>
        LengthKnownToCurl(plan) - upload.BytesSent < LeastUnsentBytesClosedFor;

    /// <summary>
    /// Gives the body's length, or <see langword="null" /> for a chunked one, whose length is unknown to curl even when Curl knows
    /// it (measured, BL-6481 and BL-7412 Notes).
    /// </summary>
    private static long? LengthKnownToCurl(HttpRequestPlan plan) => plan.Framing.IsChunked ? null : plan.Framing.KnownLength;

    /// <summary>
    /// Tells whether <paramref name="head" /> cut short, or left unsent, a body on an HTTP/2 or HTTP/3 stream that curl then closes
    /// instead of sending the rest: the connection stays open, and the response's body counts as empty (measured, BL-7436 and
    /// BL-7440 Notes).
    /// </summary>
    private static bool ClosesStreamUpload(HttpRequestPlan plan, HttpResponseHead head, HttpRequestBodyWriter upload) =>
        (upload.CutShort || upload.EarlyResponseWatch is { StoppedStreamUpload: true })
            && head.StatusLine.Version.Major >= 2
            && !HasLittleLeftToSend(plan, upload);

    /// <summary>
    /// Reports <c>abort upload after having sent N bytes</c> once the response is over when an HTTP/2 or HTTP/3 upload was given up
    /// for the request that answers its 401 or 407, as curl 8.24.0 does (measured, BL-7436 Notes), however little was left when
    /// <c>--limit-rate</c> held it back (measured, BL-7441 Notes).
    /// </summary>
    private static void ReportStreamUploadAbortedForAuthRetry(HttpRequestPlan plan, HttpResponseHead head, HttpRequestPlan? retry, HttpRequestBodyWriter upload)
    {
        if (upload.CutShort && IsAuthChallengeRetried(head, retry) && (upload.StoppedAtStreamRateWait || ClosesStreamUpload(plan, head, upload)))
        {
            plan.Context.Events.ReportInfo(HttpConnectionInfoLines.AbortUpload(upload.BytesSent));
        }
    }

    /// <summary>
    /// Gives what curl 8.23.0 writes before <c>close instead of sending</c> while an authentication
    /// is ongoing (<c>http_perhapsrewind</c>, measured, BL-6534 and BL-6546 Notes): <c>NEGOTIATE send, </c>
    /// when the 401 or 407 offers Negotiate and it is allowed, since curl picks it over NTLM, Digest
    /// and Basic; <c>NTLM send, </c> when NTLM is the best of them (curl 8.23.0 <c>lib/http.c</c>
    /// lines 432 to 456, never measured: the Windows reference curl is built without NTLM);
    /// nothing for any other scheme.
    /// </summary>
    private static string OngoingAuthPrefixOf(HttpRequestPlan plan, HttpResponseHead head)
    {
        // Only a 401 or a 407 gives a body up for an authentication retry, and a 407 means a proxy was asked.
        HttpAuthSchemes picked = head.StatusLine.StatusCode == 407
            ? plan.ProxyAuthRequest!.AllowedSchemes & plan.ProxyAuthSchemesOffered
            : plan.AuthRequest.AllowedSchemes & plan.AuthSchemesOffered;

        if ((picked & HttpAuthSchemes.Negotiate) != 0)
        {
            return "NEGOTIATE send, ";
        }

        return (picked & HttpAuthSchemes.Ntlm) != 0 ? "NTLM send, " : string.Empty;
    }

    /// <summary>
    /// Reports <c>HTTP error before end of send, stop sending</c> and the <c>abort upload</c> line; nothing when the
    /// stream's failure stopped the upload (<see cref="HttpRequestBodyWriter.IsStoppedByStreamFailure" />).
    /// </summary>
    private static void ReportStopBeforeEndOfSend(ITransferEvents events, HttpRequestBodyWriter upload)
    {
        if (upload.IsStoppedByStreamFailure)
        {
            return;
        }

        events.ReportInfo(HttpConnectionInfoLines.StopSendingBeforeEndOfSend);
        events.ReportInfo(HttpConnectionInfoLines.AbortUpload(upload.BytesSent));
    }

    /// <summary>
    /// Reports how much of the body was sent when the server ended the connection of a failed exchange before all of it was,
    /// as curl 8.24.0 does (measured, BL-7384 Notes); nothing after a status that stopped the upload, whose own lines
    /// (<see cref="ReportUploadStopped" />) say it.
    /// </summary>
    private static void ReportUploadEndedByServer(ITransferEvents events, HttpExchange exchange, HttpRequestBodyWriter upload)
    {
        if (upload.IsEndedByServer && (exchange.Head is null || upload.IsBesideTheResponse))
        {
            events.ReportInfo(HttpConnectionInfoLines.AbortUpload(upload.BytesSent));
        }
    }

    /// <summary>
    /// Reports that the request went out, as curl 8.21.0 does (measured, BL-407 Notes):
    /// <c>Request completely sent off</c> for a request without a body or whose body put no
    /// bytes on the wire (an empty <c>-d ''</c> or <c>-T</c> file, BL-1216 Notes), and
    /// <c>upload completely sent off: N bytes</c> once a whole body has been sent; nothing for
    /// a body a final status stopped.
    /// </summary>
    private static void ReportRequestSent(ITransferEvents events, HttpRequestFraming framing, HttpRequestBodyWriter upload, bool bodyLeftUnsent)
    {
        if (framing.Body is null)
        {
            events.ReportInfo(HttpConnectionInfoLines.RequestSent);
        }
        else if (!bodyLeftUnsent && !upload.CutShort)
        {
            events.ReportInfo(upload.BytesSent == 0 ? HttpConnectionInfoLines.RequestSent : HttpConnectionInfoLines.UploadSent(upload.BytesSent));
        }
    }

    /// <summary>
    /// Reports what curl writes after <c>Got HTTP failure 417 while ...</c>, before the 417's
    /// empty line. After a 417 that arrived while the body was being sent:
    /// <c>Need to rewind upload for next request</c> and <c>abort upload after having sent N
    /// bytes</c> (curl 8.21.0, measured, BL-1446 Notes). After one that arrived while the body
    /// still waited for <c>100 Continue</c>, so none of it was sent: only <c>abort upload</c>
    /// (curl 8.22.0, measured, BL-5952 Notes).
    /// </summary>
    private static void ReportUploadAbandoned(ITransferEvents events, HttpRequestBodyWriter upload, bool bodyLeftUnsent)
    {
        if (!bodyLeftUnsent)
        {
            events.ReportInfo(HttpConnectionInfoLines.NeedToRewindUpload);
        }

        events.ReportInfo(HttpConnectionInfoLines.AbortUpload(upload.BytesSent));
    }
}
