using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

// The part of HttpProtocolHandler that turns a transfer exception or a timeout into the outcome and report curl would give.
public sealed partial class HttpProtocolHandler
{
    /// <summary>
    /// Reports a failed exchange's held header lines and the failure, and gives the attempt's
    /// outcome carrying the failure's exit code and the report as far as the exchange got.
    /// </summary>
    private static HttpAttemptOutcome OutcomeOfFailure(
        HttpRequestPlan plan,
        HttpExchange exchange,
        HttpResponseBodyReader body,
        HttpExchangeLog exchangeLog,
        HttpResponseHeadReader headReader,
        HttpRequestBodyWriter upload,
        bool reusedConnection,
        HttpTransferException failure)
    {
        ReportReturnedError(plan.Context.Events, failure);
        headReader.ReportHeldLines();
        ReportUploadEndedByServer(plan.Context.Events, exchange, upload);
        ReportReceiveFailure(plan.Context.Events, failure);
        ReportBodyFailure(plan.Context.Events, failure);
        ReportInfoLines(plan.Context.Events, failure.LinesAfterBodyFailure);
        exchangeLog.Failed(failure.ExitCode, failure);
        if (failure.ExitCode == CurlExitCode.HttpReturnedError && plan.Options.Fail == HttpFailMode.Fail)
        {
            exchange.RedirectUrl = null;
        }

        TransferResult failed = TransferResult.Failure(failure.ExitCode, failure.Message, body.BytesWritten)
            with
        {
            Report = WithoutFirstByteWhenHttp09Refused(exchange.WithTunnelHeadersCounted(WithHeadBeforeFailure(exchange.Report(body), failure, exchange.Head is not null), failure.HeadBytesBeforeFailure), failure),
        };
        HttpAttemptOutcome outcome = FailedOutcome(plan, reusedConnection, upload, headReader, failure, failed);
        ReportEmptyReply(plan.Context.Events, failure, outcome);
        return outcome;
    }

    /// <summary>
    /// Drops the first-byte time of a reply refused as HTTP/0.9: curl 8.22.0 reports <c>%{time_starttransfer}</c> 0 for it,
    /// as the bytes were never a response (STD-146).
    /// </summary>
    private static TransferReport? WithoutFirstByteWhenHttp09Refused(TransferReport? report, HttpTransferException failure) =>
        report is { Timings: { } timings } && failure.Message == HttpTransferMessages.Http09NotAllowed
            ? report with { Timings = timings with { FirstByteReceived = null } }
            : report;

    /// <summary>
    /// Echoes <c>-f</c>'s <c>The requested URL returned error: N</c> and <c>--max-filesize</c>'s messages as a <c>-v</c> line, as
    /// curl 8.22.0's <c>failf</c> does, before the head's held empty line (measured, BL-3617).
    /// </summary>
    private static void ReportReturnedError(ITransferEvents events, HttpTransferException failure)
    {
        if (failure.ExitCode is CurlExitCode.HttpReturnedError or CurlExitCode.FilesizeExceeded)
        {
            events.ReportInfo(failure.Message);
        }
    }

    /// <summary>
    /// Echoes the failf line of a body that failed as a <c>-v</c> line, as curl 8.22.0 does: a bad
    /// gzip or deflate stream, a bad chunk (its line and the one naming the chunk-decoder error),
    /// and a body the peer left short or a chunked body it cut off (measured, BL-3952).
    /// </summary>
    private static void ReportBodyFailure(ITransferEvents events, HttpTransferException failure)
    {
        string message = failure.Message;
        if (failure.ExitCode == CurlExitCode.RecvError)
        {
            ReportChunkFailure(events, message);
        }
        else if (failure.ExitCode == CurlExitCode.BadContentEncoding
            ? HttpTransferMessages.IsContentUnencodingError(message)
            : failure.ExitCode == CurlExitCode.PartialFile
                && (message == HttpTransferMessages.ChunkedBodyIncomplete || HttpTransferMessages.IsBodyBytesMissing(message)))
        {
            events.ReportInfo(message);
        }
    }

    private static void ReportChunkFailure(ITransferEvents events, string message)
    {
        string? followUp = HttpTransferMessages.ChunkSizeFollowUpLine(message);
        if (followUp is not null)
        {
            events.ReportInfo(message);
            events.ReportInfo(followUp);
        }
        else if (message == HttpTransferMessages.MalformedChunkedEncoding)
        {
            events.ReportInfo(message);
        }
    }

    /// <summary>
    /// Echoes <c>Empty reply from server</c> as a <c>-v</c> line, as curl 8.22.0's <c>failf</c>
    /// does, when the transfer ends with it rather than sending the request again on a new
    /// connection (measured, BL-3617).
    /// </summary>
    private static void ReportEmptyReply(ITransferEvents events, HttpTransferException failure, HttpAttemptOutcome outcome)
    {
        if (failure.Message is HttpTransferMessages.EmptyReply or HttpTransferMessages.InvalidResponseHeader && outcome.Retry is null)
        {
            events.ReportInfo(HttpTransferMessages.EmptyReply);
        }
    }

    /// <summary>
    /// Puts the response code, HTTP version and header size of the head a failure cut short on
    /// <paramref name="report" />, as libcurl 8.22.0 keeps them after a header line it refuses (BL-3195);
    /// <paramref name="report" /> itself when the head was read whole or the failure came before its status line.
    /// </summary>
    private static TransferReport WithHeadBeforeFailure(TransferReport report, HttpTransferException failure, bool headWasRead) =>
        WithStatusLineBeforeFailure(WithAnsweredHeaders(report, failure), failure, headWasRead);

    /// <summary>Puts the headers of the 401 or 407 whose challenge went unanswered on <paramref name="report" />, which curl keeps (BL-5331).</summary>
    private static TransferReport WithAnsweredHeaders(TransferReport report, HttpTransferException failure) =>
        failure.AnsweredHeadersBeforeFailure is { } headers ? report with { ResponseHeaders = headers } : report;

    /// <summary>
    /// Counts the empty lines a reply sent before bytes refused as HTTP/0.9 in the header size, as curl 8.23.0 does
    /// (<c>\r\n\r\nHTTP/1.1 200 OK</c> reports 2, STD-314, measured, BL-6448 Notes); the report itself otherwise.
    /// </summary>
    private static TransferReport WithEmptyLinesBeforeHttp09Refusal(TransferReport report, HttpTransferException failure) =>
        failure.Message == HttpTransferMessages.Http09NotAllowed
            ? report with { HeaderSize = report.HeaderSize + failure.HeadBytesBeforeFailure.Length }
            : report;

    private static TransferReport WithStatusLineBeforeFailure(TransferReport report, HttpTransferException failure, bool headWasRead) =>
        headWasRead
            ? WithReceiveErrno(report, failure)
            : failure.StatusLineBeforeFailure is not { } statusLine
            ? WithEmptyLinesBeforeHttp09Refusal(WithReceiveErrno(report, failure), failure)
            : WithHeadersBeforeFailure(report, failure, statusLine, WithReceiveErrno(report, failure) with
            {
                ResponseCode = statusLine.StatusCode,
                HttpVersion = statusLine.Version,
                HeaderSize = report.HeaderSize + failure.HeadBytesBeforeFailure.Length,
                ResponseHeadersStored = Math.Max(report.ResponseHeadersStored, failure.HeadersStoredBeforeFailure),
                ContentType = failure.ContentTypeBeforeFailure,
            });

    /// <summary>
    /// Gives <paramref name="cut" /> the header lines of the head a failure cut short. When that head is a 1xx
    /// one they are counted (<see cref="TransferReport.InformationalHeaderCount" />, for <c>%{num_headers}</c>)
    /// but kept out of <see cref="TransferReport.ResponseHeaders" />, which <c>%{header_json}</c> and
    /// <c>%header{}</c> read: curl 8.22.0 and 8.18.0 show none of them (STD-147, BL-5466). Only the last head's lines
    /// count, none when it has none, whatever earlier 1xx heads held (curl 8.24.0, BL-7224), and of a 1xx head whose
    /// write failed only the headers written (BL-7419).
    /// </summary>
    private static TransferReport WithHeadersBeforeFailure(TransferReport report, HttpTransferException failure, HttpStatusLine statusLine, TransferReport cut)
    {
        if (failure.HeadBytesBeforeFailure.Length == 0)
        {
            return cut with { ResponseHeaders = report.ResponseHeaders };
        }

        KeyValuePair<string, string>[] headers = HeadersBeforeFailure(failure.HeadBytesBeforeFailure);
        return statusLine.IsInformational
            ? cut with { ResponseHeaders = [], InformationalHeaderCount = failure.InformationalHeadersWritten ?? headers.Length }
            : cut with { ResponseHeaders = headers };
    }

    /// <summary>
    /// Gives the whole header lines a failure let through before it cut the head short, from the
    /// head's bytes after its status line: curl stores each header line as it writes it, so
    /// <c>%{num_headers}</c> counts them (CGR-135 <c>cltwo</c>, curl 8.18.0 with nghttp2 1.68
    /// measured, BL-4005 Notes). A line cut off before its end is not one of them. Only the last
    /// head's lines count, when 1xx heads came before it (BL-5401).
    /// </summary>
    private static KeyValuePair<string, string>[] HeadersBeforeFailure(byte[] headBytes)
    {
        List<string> lines = HeadLinesBeforeFailure(System.Text.Encoding.Latin1.GetString(headBytes).Split('\n'));
        return [.. lines.Skip(lines.LastIndexOf(string.Empty) + 1).Skip(1).Select(HeaderOfLine)];
    }

    // The head's lines curl took, from its bytes split at each line feed: the whole ones, and a header line cut after
    // its carriage return (BL-7443), without an empty line a later head has not followed.
    private static List<string> HeadLinesBeforeFailure(string[] pieces)
    {
        string tail = pieces[^1];
        IEnumerable<string> taken = IsHeaderCutAfterCarriageReturn(tail) ? pieces : pieces.SkipLast(1);
        List<string> lines = [.. taken.Select(line => line.TrimEnd('\r'))];
        if (EndsAtAnEmptyLine(lines, tail))
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    private static bool IsHeaderCutAfterCarriageReturn(string tail) => tail is [not '\r', .., '\r'];

    // curl counts no header of a head whose empty line a line ending was begun after (measured, BL-7447).
    private static bool EndsAtAnEmptyLine(List<string> lines, string tail) => lines is [.., ""] && !tail.StartsWith('\r');

    /// <summary>The key the engine reads a cancelled transfer's report from, spelled as <c>EndPointReportingProtocolHandler.ReportDataKey</c> spells it (BL-5862).</summary>
    private const string CancelledReportDataKey = "Curl.Engine.TransferReport";

    private static KeyValuePair<string, string> HeaderOfLine(string line)
    {
        string name = line.Split(':')[0];
        return KeyValuePair.Create(name, line[Math.Min(name.Length + 1, line.Length)..].Trim());
    }

    /// <summary>
    /// Puts the socket error number of a failed receive on <paramref name="report" /> as its
    /// <see cref="TransferReport.OsErrno" />, as libcurl 8.22.0 keeps it (BL-3329);
    /// <paramref name="report" /> itself when no socket error failed the receive.
    /// </summary>
    private static TransferReport WithReceiveErrno(TransferReport report, HttpTransferException failure) =>
        failure.OsErrno == 0 ? report : report with { OsErrno = failure.OsErrno };

    /// <summary>
    /// Reports a timed-out exchange's held header lines, and gives the attempt's outcome: exit
    /// 28 with the report as far as the exchange got, on a connection that is not kept. When the upload's own read gave up
    /// at <c>-m</c> (<see cref="IRewindableUpload.WaitsInReadThatMaxTimeAborts" />) the lines are those of the aborted read.
    /// </summary>
    private static HttpAttemptOutcome OutcomeOfTimeout(
        HttpRequestPlan plan,
        HttpExchange exchange,
        HttpResponseBodyReader body,
        HttpExchangeLog exchangeLog,
        HttpResponseHeadReader headReader,
        OperationCanceledException canceled)
    {
        headReader.CutHeadByTimeout();
        headReader.ReportHeldLines();
        exchangeLog.Failed(CurlExitCode.OperationTimedOut, canceled);
        long? size = exchange.Head is null ? headReader.SizeOfCutHead : body.ExpectedLength;
        string timedOutMessage = HttpTransferMessages.OperationTimedOut(plan.Deadline.OperationElapsedMilliseconds, body.BytesArrived, size);
        (string message, string infoLine) = plan.Context.Upload is IRewindableUpload { WaitsInReadThatMaxTimeAborts: true }
            ? (HttpTransferMessages.TimeoutWasReached, HttpTransferMessages.OperationAbortedByCallback)
            : (timedOutMessage, timedOutMessage);
        plan.Context.Events.ReportInfo(infoLine);
        TransferReport report = exchange.ReportOfTimeout(body);
        if (exchange.Head is null)
        {
            headReader.ReportLinesCutByTimeout();
            byte[] headBytes = headReader.HeadBytesReceived;
            report = exchange.WithTunnelHeadersCounted(report, headBytes) with
            {
                ResponseHeaders = headReader.HeadersSoFar,
                ResponseHeadersStored = headReader.HeadersStoredSoFar,
                HeaderSize = report.HeaderSize + headBytes.Length,
            };
        }

        TransferResult timedOut = TransferResult.Failure(CurlExitCode.OperationTimedOut, message, body.BytesArrived)
            with
        { Report = report };
        return new HttpAttemptOutcome(timedOut, null, KeepsAlive: false);
    }
}
