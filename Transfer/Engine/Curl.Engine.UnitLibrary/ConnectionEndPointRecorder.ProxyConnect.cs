using Curl.Protocol.Abstractions;

namespace Curl.Engine;

internal sealed partial class ConnectionEndPointRecorder
{
    /// <summary>The status of the proxy's reply to the transfer's last CONNECT, or <c>0</c>.</summary>
    private int proxyConnectResponseCode;

    /// <summary>The status of the proxy's reply to the CONNECT of the redirect hop before this one, or <c>0</c>.</summary>
    private int earlierHopConnectResponseCode;

    /// <summary>Until when the transfer now running counts a CONNECT reply's header lines in <c>%{num_headers}</c>.</summary>
    private ConnectReplyHeaderCounting connectReplyHeaderCounting;

    /// <summary>The events that note each line the server of the transfer now running sends, or <see langword="null" />.</summary>
    private ConnectReplyCountingTransferEvents? countingEvents;

    /// <summary>
    /// Sets how the transfer about to run counts a CONNECT reply's header lines: as its scheme does
    /// (<see cref="ConnectReplyHeaderCountingRule" />), or never under <c>--suppress-connect-headers</c>.
    /// </summary>
    /// <param name="scheme">The URL's scheme, in lower case.</param>
    /// <param name="events">
    /// The transfer's events when they are such; with <see langword="null" />
    /// <see cref="ConnectReplyHeaderCounting.UntilServerReplies" /> counts as <see cref="ConnectReplyHeaderCounting.UntilTunnelOpens" />.
    /// </param>
    internal void CountConnectReplyHeadersOf(string scheme, ConnectReplyCountingTransferEvents? events)
    {
        countingEvents = events;
        connectReplyHeaderCounting = events is { SuppressesConnectHeaders: true } ? ConnectReplyHeaderCounting.Never : ConnectReplyHeaderCountingRule.Of(scheme);
    }

    /// <summary>Whether the transfer's last connect that got a CONNECT reply opened its tunnel.</summary>
    private bool lastTunnelOpened;

    /// <summary>The bytes of the proxy's replies to every CONNECT of the transfer.</summary>
    private long proxyConnectHeaderBytes;

    /// <summary>How many header lines the proxy's reply to the transfer's last CONNECT held, a refused first line included.</summary>
    private int connectReplyHeaderCount;

    /// <summary>The header lines of the CONNECT replies that have not ended since the last one that did (<see cref="CountReplyHeaderLines" />).</summary>
    private int unendedReplyHeaderCount;

    /// <summary>The bytes curl wrote of CONNECT replies it refused at their first line, which gave no status (BL-7581).</summary>
    private long refusedConnectReplyBytes;

    /// <summary>How many connects of the transfer the proxy replied to with a CONNECT reply of their own.</summary>
    private int connectReplyCount;

    /// <summary>
    /// Records the proxy's reply to a CONNECT, as a connect result carries it whether the tunnel opened or not: its
    /// status, the source of <c>%{http_connect}</c> for every scheme (BL-5893), and, unless the connection was reused,
    /// its bytes and header lines, which count towards <c>%{size_header}</c> and <c>%{num_headers}</c> (BL-6019). A later
    /// reply's status and header lines replace the earlier one's and its bytes are added; a connect with no reply status
    /// (no CONNECT, or one refused at its first line) leaves what was recorded, and adds only that line: its bytes, and
    /// one header line when it holds a colon.
    /// </summary>
    /// <param name="connect">The connect's result.</param>
    internal void RecordProxyConnect(ConnectResult connect)
    {
        if (connect.ProxyConnectResponseCode == 0)
        {
            // A hop with no CONNECT reply of its own - on the earlier hop's tunnel, direct, or after a CONNECT reply curl could not read - keeps the earlier hop's status (STD-393, STD-455).
            proxyConnectResponseCode = proxyConnectResponseCode == 0 ? earlierHopConnectResponseCode : proxyConnectResponseCode;
            RecordRefusedFirstLine(connect);
            return;
        }

        lastTunnelOpened = connect.Connection is not null;
        countingEvents?.ForgetReplies();
        proxyConnectResponseCode = connect.ProxyConnectResponseCode;
        if (!connect.IsReused)
        {
            proxyConnectHeaderBytes += connect.ProxyConnectHeaderBytes;
            CountReplyHeaderLines(connect);
            connectReplyCount++;
        }
    }

    // A CONNECT reply refused at its first line gave no status; one that never came gave no line either.
    private void RecordRefusedFirstLine(ConnectResult connect)
    {
        if (connect.ProxyConnectHeaderBytes == 0)
        {
            return;
        }

        lastTunnelOpened = false;
        refusedConnectReplyBytes += connect.ProxyConnectHeaderBytes;
        CountReplyHeaderLines(connect);
    }

    // curl 8.24.0 counts a reply that ended, opening or refusing the tunnel, by its own lines alone. One that broke off
    // adds its lines to those of the replies that broke off before it, as an ftp transfer's EPSV and PASV data
    // connections can (measured, BL-7599).
    private void CountReplyHeaderLines(ConnectResult connect)
    {
        bool ended = connect.Connection is not null || connect.ExitCode is CurlExitCode.CouldntConnect or CurlExitCode.HttpReturnedError;
        connectReplyHeaderCount = connect.ConnectReplyHeadersStored + (ended ? 0 : unendedReplyHeaderCount);
        unendedReplyHeaderCount = ended ? 0 : connectReplyHeaderCount;
    }

    /// <summary>
    /// Records whether a connect of the transfer goes through a proxy, forwarded or tunnelled, before it is attempted:
    /// curl 8.24.0 reports <c>%{proxy_used}</c> 1 for every scheme whose transfer was set to use one, also when the
    /// proxy or the tunnel failed (measured, BL-7050), and the HTTP proxy a <c>tftp</c> transfer asks for a UDP tunnel (BL-7534).
    /// </summary>
    /// <param name="target">Where the transfer is about to connect.</param>
    internal void RecordProxyOf(ConnectTarget target) => Counts.UsedProxy |= target.IsForwardProxy || target.Proxy is not null || target.ForwardProxy is not null;

    /// <summary>
    /// Sets <see cref="TransferReport.UsedProxy" /> on <paramref name="result" />'s report when a connect went through a
    /// proxy and the handler did not say so, building a report as <see cref="ReportOn" /> does when the handler returned none.
    /// </summary>
    private TransferResult WithUsedProxy(TransferResult result) =>
        !Counts.UsedProxy || result.Report is { UsedProxy: true }
            ? result
            : result with { Report = (result.Report ?? new TransferReport { DownloadSize = result.BytesTransferred }) with { UsedProxy = true } };

    /// <summary>Forgets the recorded CONNECT replies.</summary>
    private void ClearProxyConnect(bool followingRedirect)
    {
        earlierHopConnectResponseCode = followingRedirect ? proxyConnectResponseCode : 0;
        proxyConnectResponseCode = 0;
        proxyConnectHeaderBytes = 0;
        refusedConnectReplyBytes = 0;
        connectReplyHeaderCount = 0;
        unendedReplyHeaderCount = 0;
        connectReplyCount = 0;
        lastTunnelOpened = false;
    }

    /// <summary>
    /// Puts the recorded CONNECT replies on <paramref name="result" />'s report when the handler reported no CONNECT
    /// status, as only the HTTP handler does, building a report as <see cref="ReportOn" /> does when the handler returned
    /// none; <paramref name="result" /> itself when no CONNECT reply was recorded or the handler reported its own.
    /// </summary>
    private TransferResult WithProxyConnect(TransferResult result) =>
        (proxyConnectResponseCode == 0 && refusedConnectReplyBytes == 0) || result.Report is { ProxyConnectResponseCode: not 0 }
            ? WithoutSuppressedConnectHeaders(result)
            : result with
            {
                Report = WithConnectReplies(result.Report ?? new TransferReport { DownloadSize = result.BytesTransferred }),
            };

    // The HTTP handler reports its own CONNECT replies and counts their lines, also under --suppress-connect-headers.
    private TransferResult WithoutSuppressedConnectHeaders(TransferResult result) =>
        connectReplyHeaderCounting == ConnectReplyHeaderCounting.Never && result.Report is { ConnectReplyHeaderCount: > 0 } report
            ? result with { Report = report with { ConnectReplyHeaderCount = 0 } }
            : result;

    /// <summary>
    /// <paramref name="report" /> with the last CONNECT reply's status, every reply's bytes added to its header size and
    /// the last reply's header lines counted as <see cref="CountedConnectReplyHeaders" /> says (ADR-1434). A refused first
    /// line's bytes are added only to a header size of zero: the HTTP handler has counted them itself (BL-7581).
    /// </summary>
    private TransferReport WithConnectReplies(TransferReport report) =>
        report with
        {
            ProxyConnectResponseCode = proxyConnectResponseCode,
            HeaderSize = report.HeaderSize + proxyConnectHeaderBytes + (report.HeaderSize == 0 ? refusedConnectReplyBytes : 0),
            ConnectReplyHeaderCount = CountsNoConnectReplyHeader() ? 0 : CountedConnectReplyHeaders(HasOwnResponse(report)),
        };

    private bool CountsNoConnectReplyHeader() => connectReplyHeaderCounting switch
    {
        ConnectReplyHeaderCounting.Never => true,
        ConnectReplyHeaderCounting.UntilTunnelOpens => lastTunnelOpened,
        ConnectReplyHeaderCounting.UntilServerReplies => lastTunnelOpened && countingEvents is not { HasReplied: false },
        _ => false,
    };

    /// <summary>
    /// The last CONNECT reply's header lines that curl still counts: all of them, except when the transfer had one reply
    /// and its handler received a response of its own after it, whose headers curl counts in their place, also when it
    /// has none (measured for ws, BL-7587).
    /// </summary>
    private int CountedConnectReplyHeaders(bool hasOwnResponse) =>
        connectReplyCount == 1 && hasOwnResponse ? 0 : connectReplyHeaderCount;

    private static bool HasOwnResponse(TransferReport report) =>
        report.ResponseCode != 0 || report.PseudoHeaders.Count + report.ResponseHeaders.Count > 0;
}
