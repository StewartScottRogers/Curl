using System.Globalization;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Passes every event on to the transfer's own events and writes the <c>[MULTI]</c> lines curl 8.21.0
/// writes under <c>-v --trace-config multi</c> (or <c>network</c>, <c>all</c>, <c>-vvvv</c>) as its multi
/// state machine takes a transfer from <c>[CONNECT]</c> to <c>[MSGSENT]</c> (measured, BL-1188 Notes).
/// The runner writes <see cref="StartLines" /> itself, as the transfer starts.
/// </summary>
/// <remarks>
/// Curl has no multi state machine, so each group of lines is tied to the line or event of the transfer
/// that curl writes next to it: the connection's <c>[SETUP]</c>, <c>[DNS]</c>, <c>[HAPPY-EYEBALLS]</c> and
/// <c>[TCP]</c> lines, <c>Trying</c>, the connection opened event, the first HTTP/2 or HTTP/3 stream's <c>OPENED</c> line (or, over HTTP/1, the request), <c>Request
/// completely sent off</c>, the first response header, and the connection's <c>left intact</c> or
/// <c>shutting down connection</c> line. A group whose line never comes is written before the next group
/// that does, so curl's order holds whichever other components are traced. The <c>[PGRS-*] added</c>
/// numbers are the microseconds since the transfer's events were set up, which is what curl's are despite
/// their <c>ns</c>; the poll lines' descriptor is the one the <c>[TCP] connected on fd=</c> line names, or
/// <see cref="DefaultSocketDescriptor" /> when that line is not traced (ADR-0382, BL-1188). A reused
/// connection writes none of the connect groups but its own lines around the <c>Reusing existing</c>
/// line, up to <c>xfer_setup</c>. A refused connect writes the poll lines once, a
/// <c>Curl_multi_will_close</c> line before each <c>connect to ... failed</c> line, and after the
/// <c>Failed to connect to</c> line turns to its own groups: the <c>connect failed -&gt; 7</c> and
/// <c>multi_done</c> lines after it, the <c>[COMPLETED]</c> lines after <c>closing connection</c>
/// (ADR-0391, BL-1212).
/// </remarks>
internal sealed class MultiStateTraceEvents : ITransferEvents
{
    /// <summary>The lines curl 8.24.0 writes as the transfer joins the multi handle, before it resolves anything.</summary>
    /// <param name="runsOnWindows">Whether to write the Windows build's count of waited descriptors; the Linux build also waits on a wake-up one (BL-7366).</param>
    /// <param name="tracesRead">Whether <c>read</c> is traced, whose reader reset curl writes twice among them.</param>
    /// <param name="timerSetLines">The <c>[TIMER]</c> lines of the timers curl sets here.</param>
    /// <returns>The lines in order.</returns>
    public static IReadOnlyList<string> StartLines(bool runsOnWindows, bool tracesRead, IReadOnlyList<string> timerSetLines)
    {
        string[] reset = tracesRead ? [ClientReaderResetTraceEvents.ResetLine] : [];
        return
        [
            "[MULTI] [INIT] added to multi, mid=1, running=1, total=2",
            "[MULTI] [INIT] pollset[], timeouts=0, paused 0/0 (r/w)",
            Invariant($"[MULTI] [INIT] multi_wait(fds={(runsOnWindows ? 0 : 1)}, timeout=0) tinternal=0"),
            .. reset,
            "[MULTI] [INIT] -> [SETUP]",
            "[MULTI] [SETUP] [PGRS-STARTOP] set",
            "[MULTI] [SETUP] [PGRS-STARTSINGLE] set",
            .. timerSetLines,
            "[MULTI] [SETUP] -> [CONNECT]",
            .. reset,
        ];
    }

    /// <summary>The socket descriptor the poll lines name when no <c>[TCP]</c> line names one.</summary>
    public const string DefaultSocketDescriptor = "3";

    private const string TcpConnectedPrefix = "[TCP] connected on fd=";

    // A socket opening names the descriptor the multi polls before the attempt is answered.
    private const string TcpSocketOpenedPrefix = "[TCP] cf_socket_open() -> 0, fd=";

    // Happy eyeballing's line naming the attempt that answered, which curl writes after the connect's wait.
    private const string AnsweredAttemptPrefix = "[HAPPY-EYEBALLS] attempt [CHAIN]...[!TCP]<fd=";

    // The first stream of a new HTTP/2 and of a new HTTP/3 connection; curl writes its [DO] lines before it (BL-7335).
    private const string Http2FirstStreamPrefix = "[HTTP/2] [1] OPENED";
    private const string Http3FirstStreamPrefix = "[HTTP/3] [0] OPENED";
    private const string ConnectionPrefix = "Connection #";
    private const string LeftIntactSuffix = " left intact";
    private const string ShuttingDownPrefix = "shutting down connection #";
    private const string TimeoutTimerPrefix = "[TIMER] [TIMEOUT] ";
    private const string ConnectTimeoutTimerPrefix = "[TIMER] [CONNECTTIMEOUT] ";

    /// <summary>Stands for the first response header among the anchors; no info line can equal it.</summary>
    private const string ResponseHeaderAnchor = "\0response header";

    /// <summary>Stands for the connection opened event, which <c>-v</c> writes as <c>Established connection</c>.</summary>
    private const string ConnectionOpenedAnchor = "\0connection opened";

    private const string TimerPrefix = "[TIMER] ";
    private const string TimerExpiryInfix = " expires in ";
    private const string WaitTimeoutInfix = " gives multi timeout in ";

    /// <summary>Stands for the connection's <c>left intact</c> or <c>shutting down connection</c> line.</summary>
    private const string TransferEndAnchor = "\0transfer end";

    private const string ConnectToPrefix = "connect to ";
    private const string ConnectToFailedInfix = " failed: ";
    private const string FailedToConnectPrefix = "Failed to connect to ";

    /// <summary>The index of the group that names the sockets the connect's wait polls.</summary>
    private const int ConnectPollSetMilestone = 3;

    /// <summary>The index of the group whose line starts the connect's wait, which a failed connect writes before it fails.</summary>
    private const int ConnectPolledMilestone = 4;

    /// <summary>The index of the group that names the connected filter chain reduced to its sockets.</summary>
    private const int ReducedChainMilestone = 6;

    /// <summary>The index of the first group a reused connection writes after its own lines: the request's.</summary>
    private const int RequestSentMilestone = 8;

    /// <summary>The lines of a group that writes none on one side of its line.</summary>
    private static readonly Func<string[]> None = Fixed();

    /// <summary>The lines curl writes before a reused connection's <c>Reusing existing</c> line.</summary>
    private static readonly string[] ReusedBeforeLines = ["[MULTI] [CONNECT] transfer credentials: -", "[MULTI] [CONNECT] [PGRS-POSTQUEUE] set"];

    /// <summary>The lines curl writes after a reused connection's <c>Reusing existing</c> line, up to the request.</summary>
    private static readonly string[] ReusedAfterLines =
    [
        "[MULTI] [CONNECT] -> [CONNECTING]",
        "[MULTI] [CONNECTING] -> [PROTOCONNECT]",
        "[MULTI] [PROTOCONNECT] -> [DO]",
        "[MULTI] [DO] xfer_setup: want_recv=1, want_send=1",
    ];

    private readonly ITransferEvents inner;
    private readonly TimeProvider timeProvider;
    private readonly Func<long> takeConnectionId;
    private readonly TransferTimers timers;
    private readonly IReadOnlyList<string> responseWaitTimerLines;
    private readonly long startTimestamp;
    private readonly Milestone[] failedConnectMilestones;
    private Milestone[] milestones;
    private int next;
    private bool connectFailed;
    private long connectionId;
    private string failedHostAndPort = string.Empty;
    private string socketDescriptor = DefaultSocketDescriptor;
    private readonly int waitedDescriptors;
    private readonly bool usesHttp2PriorKnowledge;
    private bool usesTls;
    private bool usesHttp2;
    private string hostAndPort = string.Empty;

    /// <summary>Creates the events, taking the transfer's start time from <paramref name="timeProvider" />.</summary>
    /// <param name="inner">The transfer's own events.</param>
    /// <param name="timeProvider">The clock the <c>[PGRS-*] added</c> numbers are measured on.</param>
    /// <param name="takeConnectionId">Gives the number of the connection the transfer opens.</param>
    /// <param name="timers">
    /// The transfer's <c>-m</c> and <c>--connect-timeout</c> timers, whose count and nearest delay the poll
    /// lines give as <c>timeouts=</c> and <c>tinternal=</c> (measured, BL-1258 Notes); none when
    /// <see langword="null" />.
    /// </param>
    /// <param name="responseWaitTimerLines">
    /// The <c>[TIMER]</c> lines written between the response wait's poll lines, empty unless
    /// <c>--trace-config timer</c> is on too (<see cref="TransferTimers.WaitLines" />); none when
    /// <see langword="null" />.
    /// </param>
    /// <param name="runsOnWindows">Whether the poll lines count the Windows build's waited descriptors.</param>
    /// <param name="usesHttp2PriorKnowledge">Whether a clear-text connection is HTTP/2, so its filter chain names it.</param>
    public MultiStateTraceEvents(
        ITransferEvents inner,
        TimeProvider timeProvider,
        Func<long> takeConnectionId,
        TransferTimers? timers = null,
        IReadOnlyList<string>? responseWaitTimerLines = null,
        bool runsOnWindows = false,
        bool usesHttp2PriorKnowledge = false)
    {
        waitedDescriptors = runsOnWindows ? 1 : 3;
        this.usesHttp2PriorKnowledge = usesHttp2PriorKnowledge;
        this.inner = inner;
        this.timeProvider = timeProvider;
        this.takeConnectionId = takeConnectionId;
        this.timers = timers ?? new TransferTimers(null, null);
        this.responseWaitTimerLines = responseWaitTimerLines ?? [];
        startTimestamp = timeProvider.GetTimestamp();
        milestones =
        [
            new(["[DNS] [A+AAAA] created ", "[DNS] [A] created ", "[DNS] [AAAA] created "], ConnectionCreatedLines),
            new(["[DNS] [A+AAAA] cf_dns_start", "[DNS] [A] cf_dns_start", "[DNS] [AAAA] cf_dns_start"], Fixed("[MULTI] [CONNECT] Curl_conn_setup() -> 0", "[MULTI] [CONNECT] -> [CONNECTING]")),
            new(["[SETUP] happy eyeballing", "[DNS] get ", "[HAPPY-EYEBALLS] init ip ballers", "  Trying "], NameLookedUpLines),
            new([AnsweredAttemptPrefix, TcpConnectedPrefix], ConnectPollSetLines),
            new([AnsweredAttemptPrefix, TcpConnectedPrefix], ConnectWaitLines),
            new([ConnectionOpenedAnchor], ConnectedLines, ConnectedChainLines),
            new([Http2FirstStreamPrefix, Http3FirstStreamPrefix], ReducedChainLines),
            new([Http2FirstStreamPrefix, Http3FirstStreamPrefix], Fixed("[MULTI] [DO] xfer_setup: want_recv=1, want_send=1")),
            new(["Request completely sent off"], None, RequestSentLines),
            new([ResponseHeaderAnchor], ResponsePolledLines, ResponseStartedLines),
            new([ClientWriterTraceEvents.DoneLine, ClientReaderResetTraceEvents.ResetLine, TransferEndAnchor], Fixed("[MULTI] [PERFORMING] -> [DONE]", "[MULTI] [DONE] multi_done: status: 0 prem: 0 done: 0")),
            new([TransferEndAnchor], Fixed("[MULTI] [DONE] multi_done_locked, in use=0"), Fixed("[MULTI] [DONE] -> [COMPLETED]", "[MULTI] [COMPLETED] [TIMEOUT] all cleared", "[MULTI] [COMPLETED] -> [MSGSENT]", "[MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1")),
        ];
        failedConnectMilestones =
        [
            new([FailedToConnectPrefix], None, FailedConnectLines),
            new(["closing connection #"], None, FailedConnectCompletedLines),
        ];
    }

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        TrackSocketDescriptor(text);
        if (next < RequestSentMilestone && IsTimerSetLine(text))
        {
            // Written at the transfer's start by StartLines, where curl 8.24.0 sets its timers.
            return;
        }

        if (!connectFailed)
        {
            FollowConnectFailure(text);
        }

        if (IsConnectWaitTimer(text))
        {
            WriteConnectWaitTimer(text);
            return;
        }

        List<string> after = Advance(AnchorOf(text));
        WriteTerminatingLine(text);
        inner.ReportInfo(text);
        Write(after);
    }

    // curl traces the poll set of the connect's wait, reads its timers, and then waits (curl 8.24.0, BL-7710).
    private void WriteConnectWaitTimer(string text)
    {
        PassThrough(ConnectPollSetMilestone);
        inner.ReportInfo(text);
        if (text.Contains(WaitTimeoutInfix, StringComparison.Ordinal))
        {
            PassThrough(ConnectPolledMilestone);
        }
    }

    private bool IsConnectWaitTimer(string text) =>
        next is ConnectPollSetMilestone or ConnectPolledMilestone
        && StartsWith(text, TimerPrefix) && (text.Contains(TimerExpiryInfix, StringComparison.Ordinal) || text.Contains(WaitTimeoutInfix, StringComparison.Ordinal));

    private void TrackSocketDescriptor(string text)
    {
        if (StartsWith(text, TcpConnectedPrefix))
        {
            socketDescriptor = text[TcpConnectedPrefix.Length..];
        }
        else if (StartsWith(text, TcpSocketOpenedPrefix))
        {
            socketDescriptor = text[TcpSocketOpenedPrefix.Length..];
        }
        else if (StartsWith(text, AnsweredAttemptPrefix))
        {
            socketDescriptor = text[AnsweredAttemptPrefix.Length..^1];
        }
    }

    // curl 8.24.0 writes it before it shuts down a connection the transfer used.
    private void WriteTerminatingLine(string text)
    {
        if (next > ConnectPolledMilestone && StartsWith(text, ShuttingDownPrefix) && !connectFailed)
        {
            inner.ReportInfo(Invariant($"[MULTI] [DONE] multi_done, terminating conn #{connectionId} to {hostAndPort}, forbid=0, close=1, premature=0, conn_multiplex=0"));
        }
    }

    private static bool IsTimerSetLine(string text) =>
        (StartsWith(text, TimeoutTimerPrefix) || StartsWith(text, ConnectTimeoutTimerPrefix)) && text.Contains(" set for ", StringComparison.Ordinal);

    // The first send of a connected transfer ends its connect groups; a TLS handshake's sends come before that.
    private string AnchorOf(string text)
    {
        if (EndsTheTransfer(text))
        {
            return TransferEndAnchor;
        }

        return next == ReducedChainMilestone && StartsWith(text, "[TCP] send(") ? Http2FirstStreamPrefix : text;
    }

    /// <summary>
    /// Writes curl's close line before each address's <c>connect to ... failed</c> line, and on the
    /// <c>Failed to connect to</c> line that ends the connect, turns to the failed connect's groups.
    /// </summary>
    /// <param name="text">The line about to be written.</param>
    private void FollowConnectFailure(string text)
    {
        if (StartsWith(text, ConnectToPrefix) && text.Contains(ConnectToFailedInfix, StringComparison.Ordinal))
        {
            PassThrough(ConnectPolledMilestone);
            Write([Invariant($"[MULTI] [CONNECTING] Curl_multi_will_close fd={socketDescriptor}")]);
        }

        if (StartsWith(text, FailedToConnectPrefix))
        {
            PassThrough(ConnectPolledMilestone);
            connectFailed = true;
            failedHostAndPort = text[FailedToConnectPrefix.Length..].Split(" after ", 2)[0];
            milestones = failedConnectMilestones;
            next = 0;
        }
    }

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened)
    {
        hostAndPort = Invariant($"{opened.HostName}:{opened.RemoteEndPoint.Port}");
        usesHttp2 |= usesHttp2PriorKnowledge && !usesTls;
        List<string> after = Advance(ConnectionOpenedAnchor);
        inner.ReportConnectionOpened(opened);
        Write(after);
    }

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused)
    {
        Write(ReusedBeforeLines);
        inner.ReportConnectionReused(reused);
        Write(ReusedAfterLines);
        next = Math.Max(next, RequestSentMilestone);
    }

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake)
    {
        if (handshake is { IsProxy: false })
        {
            usesTls = true;
            usesHttp2 = handshake.NegotiatedApplicationProtocol == "h2";
        }

        inner.ReportTlsHandshake(handshake);
    }

    /// <inheritdoc />
    public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => inner.ReportTlsData(bytes, sent);

    /// <inheritdoc />
    public void ReportTlsMessage(TlsMessageEvent message) => inner.ReportTlsMessage(message);

    /// <inheritdoc />
    public void ReportTlsTrust(TlsTrustEvent trust) => inner.ReportTlsTrust(trust);

    /// <inheritdoc />
    public void ReportWarning(string text) => inner.ReportWarning(text);

    /// <inheritdoc />
    public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) =>
        inner.ReportCertificateVerifyResult(verifyResult, isProxy);

    /// <inheritdoc />
    public void ReportTlsEarlyData(long bytes) => inner.ReportTlsEarlyData(bytes);

    /// <inheritdoc />
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
    {
        // An HTTP/1 transfer has no stream line, so the request is what ends its connect groups.
        if (next < RequestSentMilestone)
        {
            Write(Advance(Http2FirstStreamPrefix));
        }

        inner.ReportRequestHeader(bytes);
    }

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
    {
        List<string> after = Advance(ResponseHeaderAnchor);
        inner.ReportResponseHeader(bytes);
        Write(after);
    }

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);

    /// <summary>
    /// Writes the lines of every group up to the last one <paramref name="text" /> anchors: the whole of
    /// each group passed over, and the lines before <paramref name="text" /> of each it anchors.
    /// </summary>
    /// <param name="text">The line about to be written, or the anchor standing for the event or line about to be written.</param>
    /// <returns>The lines that go after <paramref name="text" />.</returns>
    private List<string> Advance(string text)
    {
        List<string> after = [];
        for (int index = next; index < milestones.Length; index++)
        {
            if (milestones[index].IsAnchoredBy(text))
            {
                PassThrough(index - 1);
                Write(milestones[index].Before());
                after.AddRange(milestones[index].After());
                next = index + 1;
            }
        }

        return after;
    }

    /// <summary>Writes the whole of every group not yet written up to and including <paramref name="last" />.</summary>
    /// <param name="last">The index of the last group to write.</param>
    private void PassThrough(int last)
    {
        for (; next <= last; next++)
        {
            Write(milestones[next].Before());
            Write(milestones[next].After());
        }
    }

    /// <summary>Writes each line as an info line to the transfer's own events, so it takes their stamp and marker.</summary>
    /// <param name="lines">The <c>[MULTI]</c> lines.</param>
    private void Write(IEnumerable<string> lines)
    {
        foreach (string line in lines)
        {
            inner.ReportInfo(line);
        }
    }

    /// <summary>The lines before <c>[DNS] created</c>; takes the connection's number from the run here, as curl creates the connection then.</summary>
    /// <returns>The lines, naming that connection in the pool line.</returns>
    private string[] ConnectionCreatedLines()
    {
        connectionId = takeConnectionId();
        return
        [
            "[MULTI] [CONNECT] transfer credentials: -",
            "[MULTI] [CONNECT] [PGRS-POSTQUEUE] set",
            Invariant($"[MULTI] [CONNECT] [CPOOL] added connection {connectionId}. The cache now contains 1 members"),
        ];
    }

    /// <summary>The lines curl writes after <c>Failed to connect to</c>, up to the connection's termination (ADR-0391).</summary>
    /// <returns>The lines, naming the connection and the host and port that failed.</returns>
    private string[] FailedConnectLines() =>
    [
        "[MULTI] [CONNECTING] failed to connect [CHAIN][!DNS][!SETUP][!HAPPY-EYEBALLS]",
        "[MULTI] [CONNECTING] connect failed -> 7",
        "[MULTI] [CONNECTING] multi_done: status: 7 prem: 1 done: 0",
        "[MULTI] [CONNECTING] multi_done_locked, in use=0",
        Invariant($"[MULTI] [CONNECTING] multi_done, terminating conn #{connectionId} to {failedHostAndPort}, forbid=0, close=0, premature=1, conn_multiplex=0"),
    ];

    private string[] FailedConnectCompletedLines() =>
    [
        "[MULTI] [CONNECTING] -> [COMPLETED]",
        "[MULTI] [COMPLETED] [TIMEOUT] all cleared",
        "[MULTI] [COMPLETED] -> [MSGSENT]",
        "[MULTI] [COMPLETED] removed from multi, mid=1, running=0, total=1",
    ];

    private string[] NameLookedUpLines() =>
        [Added("CONNECTING", "NAMELOOKUP")];

    private string[] ConnectPollSetLines() =>
    [
        Invariant($"[MULTI] [CONNECTING] pollset[fd={socketDescriptor} OUT], timeouts={timers.Count}"),
    ];

    private string[] ConnectWaitLines() =>
    [
        Invariant($"[MULTI] [CONNECTING] multi_wait(fds={waitedDescriptors}, timeout=1000) tinternal={timers.InternalTimeout}"),
    ];

    private string[] ConnectedLines() =>
        usesTls ? [Added("CONNECTING", "APPCONNECT"), Added("CONNECTING", "CONNECT")] : [Added("CONNECTING", "CONNECT")];

    // curl names the connection's filters, outermost first; a TLS one has its ALPN connect and SSL filters.
    private string[] ConnectedChainLines()
    {
        string alpnConnect = usesTls ? "[HTTPS-CONNECT]" : string.Empty;
        string http2 = usesHttp2 ? "[HTTP/2]" : string.Empty;
        string ssl = usesTls ? "[SSL]" : string.Empty;
        return [$"[MULTI] [CONNECTING] connected [CHAIN][DNS]{alpnConnect}[SETUP]{http2}{ssl}[HAPPY-EYEBALLS][TCP]<fd={socketDescriptor}>"];
    }

    private string[] ReducedChainLines()
    {
        string http2 = usesHttp2 ? "[HTTP/2]" : string.Empty;
        string ssl = usesTls ? "[SSL]" : string.Empty;
        string[] multiChanged = usesHttp2 ? ["[MULTI] [PROTOCONNECT] multi changed, check CONNECT_PEND queue"] : [];
        return
        [
            $"[MULTI] [CONNECTING] reduced to [CHAIN]{http2}{ssl}[TCP]<fd={socketDescriptor}>",
            "[MULTI] [CONNECTING] -> [PROTOCONNECT]",
            .. multiChanged,
            "[MULTI] [PROTOCONNECT] -> [DO]",
        ];
    }

    private string[] RequestSentLines() =>
        ["[MULTI] [DO] -> [DID]", Added("DID", "PRETRANSFER"), Added("DID", "POSTRANSFER"), "[MULTI] [DID] -> [PERFORMING]"];

    // curl writes its [TIMER] lines for the response wait between the poll set and the wait (measured,
    // BL-1258 Notes).
    private string[] ResponsePolledLines() =>
    [
        Invariant($"[MULTI] [PERFORMING] pollset[fd={socketDescriptor} IN], timeouts={timers.Count}"),
        .. responseWaitTimerLines,
        Invariant($"[MULTI] [PERFORMING] multi_wait(fds={waitedDescriptors}, timeout=1000) tinternal={timers.InternalTimeout}"),
    ];

    private string[] ResponseStartedLines() => [Added("PERFORMING", "STARTTRANSFER")];

    /// <summary>A <c>[PGRS-*] added</c> line, whose number is the microseconds since this object was created, as curl labels them <c>ns</c>.</summary>
    /// <param name="state">The multi state the line is written in.</param>
    /// <param name="timer">The name of the progress timer, without <c>PGRS-</c>.</param>
    /// <returns>The line.</returns>
    private string Added(string state, string timer) =>
        Invariant($"[MULTI] [{state}] [PGRS-{timer}] added {(long)timeProvider.GetElapsedTime(startTimestamp).TotalMicroseconds}us");

    /// <summary>Makes a group side whose lines do not depend on the transfer.</summary>
    /// <param name="lines">The lines.</param>
    /// <returns>A function that gives them.</returns>
    private static Func<string[]> Fixed(params string[] lines) => () => lines;

    private static bool StartsWith(string text, string prefix) => text.StartsWith(prefix, StringComparison.Ordinal);

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>Whether <paramref name="text" /> is curl's <c>Connection #N ... left intact</c> or <c>shutting down connection #N</c> line, which closes the multi's last groups.</summary>
    /// <param name="text">The line about to be written.</param>
    /// <returns><see langword="true" /> for either line.</returns>
    private static bool EndsTheTransfer(string text) =>
        (StartsWith(text, ConnectionPrefix) && text.EndsWith(LeftIntactSuffix, StringComparison.Ordinal))
        || StartsWith(text, ShuttingDownPrefix);

    /// <summary>One group of lines, tied to the line of the transfer curl writes them beside.</summary>
    /// <param name="Anchors">The starts of the lines, or the anchors standing for events, the group is tied to.</param>
    /// <param name="Before">The group's lines that go before that line.</param>
    /// <param name="After">The group's lines that go after it.</param>
    private sealed record Milestone(string[] Anchors, Func<string[]> Before, Func<string[]> After)
    {
        public Milestone(string[] anchors, Func<string[]> before)
            : this(anchors, before, None)
        {
        }

        public bool IsAnchoredBy(string text) => Array.Exists(Anchors, anchor => StartsWith(text, anchor));
    }
}
