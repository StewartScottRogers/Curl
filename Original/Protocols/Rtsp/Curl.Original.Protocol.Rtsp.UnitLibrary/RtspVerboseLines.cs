using System.Globalization;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// The <c>-v</c> information lines curl 8.21.0 writes during an RTSP transfer, measured with
/// <c>Record-CurlExchange.ps1</c> (ADR-0169, BL-593), and what becomes of the connection each
/// outcome leaves.
/// </summary>
internal static class RtspVerboseLines
{
    /// <summary>The line written once the request has been sent.</summary>
    internal const string RequestSent = "Request completely sent off";

    /// <summary>
    /// The line written after a failed send's own message, as curl 8.21.0's <c>rtsp_do</c>
    /// writes it (<c>lib/rtsp.c</c>); never the transfer's message (BL-1230).
    /// </summary>
    internal const string RequestSendFailed = "Failed sending RTSP request";

    /// <summary>
    /// Determines whether curl keeps the connection a transfer ended with
    /// <paramref name="result" />: after a success, a <c>CSeq</c> mismatch (85) or a refused
    /// <c>-H Session</c> header (43), a reply body or not after a success (curl 8.23.0 keeps it, STD-466) but only without one after the others; never after any other
    /// failure.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <returns><see langword="true" /> when the connection is left intact for reuse.</returns>
    internal static bool LeavesIntact(TransferResult result) =>
        result.ExitCode == CurlExitCode.Ok
        || (result.ExitCode is CurlExitCode.RtspCseqError or CurlExitCode.BadFunctionArgument && result.BytesTransferred == 0);

    /// <summary>
    /// Formats the line for what became of a connection curl does not keep: <c>shutting down</c>
    /// after a reply with a body or an empty reply (52), <c>closing</c> after any other failure.
    /// </summary>
    /// <param name="result">The transfer's result.</param>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <returns>The line, such as <c>closing connection #0</c>.</returns>
    internal static string Dropped(TransferResult result, long connectionNumber) =>
        result.ExitCode is CurlExitCode.Ok or CurlExitCode.RtspCseqError or CurlExitCode.GotNothing
            ? string.Create(CultureInfo.InvariantCulture, $"shutting down connection #{connectionNumber}")
            : string.Create(CultureInfo.InvariantCulture, $"closing connection #{connectionNumber}");

    /// <summary>Formats the line for a connection curl keeps once the transfer is done.</summary>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    /// <param name="host">The host the connection was opened to.</param>
    /// <param name="port">The port the connection was opened to.</param>
    /// <returns>The line, such as <c>Connection #0 to host 127.0.0.1:554 left intact</c>.</returns>
    internal static string LeftIntact(long connectionNumber, string host, int port) =>
        string.Create(CultureInfo.InvariantCulture, $"Connection #{connectionNumber} to host {host}:{port} left intact");

    /// <summary>
    /// Reports the head of a <c>401</c> the request is sent again on the same connection to answer, as curl 8.23.0 does
    /// (STD-467): its body is ignored, and the size set while ignoring it when a <c>Content-Length</c> gave one.
    /// </summary>
    /// <param name="events">The transfer's events.</param>
    /// <param name="head">The <c>401</c> reply's head.</param>
    internal static void ReportIgnoredBody(ITransferEvents events, RtspReplyHead head)
    {
        events.ReportInfo("Ignoring the response-body");
        ReportIgnoredBodySize(events, head);
    }

    /// <summary>Reports the size set while ignoring a reply's body, when a <c>Content-Length</c> gave one.</summary>
    /// <param name="events">The transfer's events.</param>
    /// <param name="head">The reply's head.</param>
    internal static void ReportIgnoredBodySize(ITransferEvents events, RtspReplyHead head)
    {
        if (head.HeaderLines.Any(line => line.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)))
        {
            events.ReportInfo("setting size while ignoring");
        }
    }

    /// <summary>
    /// Reports what curl 8.23.0 writes between a <c>401</c> and the request that answers it on the same connection: the
    /// connection left intact, <c>Issue another request to this URL</c>, then the connection reused (STD-467).
    /// </summary>
    /// <param name="context">The transfer.</param>
    /// <param name="connectionNumber">curl's number for the connection.</param>
    internal static void ReportRetryOnSameConnection(ITransferContext context, long connectionNumber)
    {
        CurlUrl url = context.Url;
        int port = url.IsDefaultPort ? RtspProtocolHandler.DefaultPort : url.Port;
        context.Events.ReportInfo(LeftIntact(connectionNumber, url.IdnHost, port));
        context.Events.ReportInfo(string.Create(CultureInfo.InvariantCulture, $"Issue another request to this URL: '{url.OriginalString}'"));
        context.Events.ReportConnectionReused(new ConnectionReusedEvent
        {
            Scheme = "rtsp",
            IsProxy = false,
            HostName = url.IdnHost,
            Port = port,
            ConnectionNumber = connectionNumber,
        });
    }

    /// <summary>
    /// Formats the line curl writes before it sends a request with an auth scheme picked, such as
    /// <c>Server auth using Basic with user 'a'</c>, or gives <see langword="null" /> when it picked none (STD-510).
    /// </summary>
    /// <param name="authorization">The <c>Authorization</c> header value the request sends, or <see langword="null" /> for none; its first word is the scheme.</param>
    /// <param name="allowedSchemes">The schemes the transfer allows: <c>--digest</c> picks Digest before any challenge even though no value is sent.</param>
    /// <param name="userName">The user name the credentials carry, or <see langword="null" /> when there are no credentials.</param>
    /// <returns>The line, or <see langword="null" />.</returns>
    internal static string? ServerAuthUsing(string? authorization, HttpAuthSchemes allowedSchemes, string? userName)
    {
        string? scheme = authorization is not null
            ? authorization.Split(' ')[0]
            : (allowedSchemes == HttpAuthSchemes.Digest && userName is not null ? "Digest" : null);
        return scheme is null ? null : string.Create(CultureInfo.InvariantCulture, $"Server auth using {scheme} with user '{userName}'");
    }
}
