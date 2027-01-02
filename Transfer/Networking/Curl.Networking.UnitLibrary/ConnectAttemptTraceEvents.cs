using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Passes every event on to <paramref name="inner" /> and adds the <c>[HAPPY-EYEBALLS]</c> and
/// <c>[TCP]</c> lines curl 8.21.0 writes around its connect attempts under <c>--trace-config
/// happy-eyeballs</c>, <c>tcp</c>, <c>network</c> or <c>all</c> (measured, BL-1161 Notes), and the
/// <c>[TIMER] [HAPPY_EYEBALLS]</c> lines of its second-family timer under <c>timer</c>, <c>network</c> or
/// <c>all</c> (measured, BL-1186 Notes), with a given <c>-m</c>'s <c>[TIMER] [TIMEOUT]</c> and
/// <c>--connect-timeout</c>'s <c>[TIMER] [CONNECTTIMEOUT]</c> lines and, when the multi is traced too, each
/// timer's <c>expires in</c> line (measured, BL-1210 and BL-1258 Notes;
/// <see cref="ConnectStarting" />). It sits below
/// the <c>[DNS]</c> and <c>[SETUP]</c> filters' events, so the lines it writes as a <c>Trying</c> line
/// passes through come before theirs; the <see cref="AddressFamilyRace" /> tells it the rest
/// (<see cref="RaceStarting" />, <see cref="SecondFamilyDue" />, <see cref="AttemptFailing" />,
/// <see cref="AttemptFailed" />, <see cref="AttemptConnected" />, <see cref="NoMoreAttempts" />).
/// </summary>
/// <remarks>
/// curl's volatile values are produced as ADR-0357 records: socket descriptors are numbered from
/// <see cref="FirstSocketDescriptor" /> per connect, and each wake-up of the race writes one poll round,
/// where curl repeats its <c>not connected yet</c> and <c>adjust_pollset</c> lines once per poll of the
/// system. curl writes the <c>local address</c> line as a socket opens; .NET tells the local end only once
/// the dial ends, so under <c>tcp</c> tracing every line after <c>cf_socket_open()</c> is held until then,
/// and the address and port are written in their place (ADR-2049). An attempt that fails, is cancelled, or
/// is still dialling when the next one opens is written with its family's unspecified address and port <c>0</c>.
/// </remarks>
/// <param name="inner">The transfer's own events.</param>
/// <param name="host">The host the connection dials, after any <c>--connect-to</c> mapping.</param>
/// <param name="tracesHappyEyeballs">Whether the <c>[HAPPY-EYEBALLS]</c> lines are written.</param>
/// <param name="tracesTcp">Whether the <c>[TCP]</c> lines are written.</param>
/// <param name="tracesTimer">Whether the <c>[TIMER]</c> lines are written.</param>
/// <param name="tracesTimerExpiry">
/// Whether the <c>[TIMER] ... expires in</c> lines are written too, which curl writes only when its
/// multi is traced as well (measured, BL-1210 Notes).
/// </param>
/// <param name="connectTimeout">
/// The <c>--connect-timeout</c> given, whose <c>[TIMER] [CONNECTTIMEOUT]</c> lines are written, or
/// <see langword="null" /> when none was: curl's default connect timeout writes none (measured, BL-1210 Notes).
/// </param>
/// <param name="runsOnWindows">Whether to write the Winsock build's <c>Set TCP_KEEP*</c> line (BL-7523).</param>
/// <param name="transferTimeout">
/// The <c>-m</c> given, whose <c>[TIMER] [TIMEOUT]</c> lines are written, or <see langword="null" /> when
/// none was (measured, BL-1258 Notes).
/// </param>
internal sealed class ConnectAttemptTraceEvents(
    ITransferEvents inner,
    string host,
    bool tracesHappyEyeballs,
    bool tracesTcp,
    bool tracesTimer = false,
    bool tracesTimerExpiry = false,
    TimeSpan? connectTimeout = null,
    TimeSpan? transferTimeout = null,
    bool runsOnWindows = false) : ITransferEvents
{
    private const string HappyEyeballsTimer = "HAPPY_EYEBALLS";
    private const string ConnectTimeoutTimer = "CONNECTTIMEOUT";
    private const string TransferTimeoutTimer = "TIMEOUT";

    /// <summary>The descriptor the first socket of a connect is written with.</summary>
    public const int FirstSocketDescriptor = 3;

    /// <summary>The line the filter writes as it is removed after <c>Established connection</c>.</summary>
    public const string RemovingLine = "[HAPPY-EYEBALLS] removing connected setup filter";

    /// <summary>The line the filter writes as it is destroyed, after <see cref="RemovingLine" />.</summary>
    public const string DestroyLine = "[HAPPY-EYEBALLS] destroy";

    private const string TryingPrefix = "  Trying ";
    private const string TryingSuffix = "...";

    private readonly List<(IPEndPoint RemoteEndPoint, int Descriptor, int Number)> _ongoing = [];
    private int _attempts;
    private TimeSpan? _secondFamilyTimeout;
    private bool _secondFamilyStartedOnTime;

    // The timers of the wait the last opened socket started, until that wait is written.
    private List<(string Name, TimeSpan Remaining)>? _timersOfTheWait;

    /// <summary>Gets a value indicating whether the <c>[HAPPY-EYEBALLS]</c> lines are written.</summary>
    public bool TracesHappyEyeballs => tracesHappyEyeballs;

    /// <summary>Gets a value indicating whether the <c>[TCP]</c> lines are written.</summary>
    public bool TracesTcp => tracesTcp;

    // The "get 0th result" lines the DNS filter writes before the first attempt, held for the ballers.
    private const string FirstDnsResultPrefix = "[DNS] get 0th result ";
    private readonly Queue<string> _heldDnsResults = new();

    // The attempt whose local address line is not written yet, with the lines that follow it.
    private (IPEndPoint RemoteEndPoint, List<string> Lines)? _awaitingLocalEnd;

    /// <summary>
    /// Notes that the race has a second family, started after <paramref name="timeout" />, which
    /// curl names after the first attempt's <c>checked connect attempts</c> line.
    /// </summary>
    /// <param name="timeout">The <c>--happy-eyeballs-timeout-ms</c> delay.</param>
    public void RaceStarting(TimeSpan timeout) => _secondFamilyTimeout = timeout;

    /// <summary>
    /// Writes the <c>[TIMER] [TIMEOUT] set for</c> line of a given <c>-m</c>, then the <c>[TIMER]
    /// [CONNECTTIMEOUT] set for</c> line of a given <c>--connect-timeout</c>, which curl writes as the
    /// transfer sets up, before any connection filter's line (measured, BL-1210 and BL-1258 Notes).
    /// </summary>
    public void ConnectStarting()
    {
        foreach (var (name, timeout) in GivenTimers())
        {
            WriteTimer(name, $"set for {Microseconds(timeout)}us");
        }
    }

    // The timers of the -m and --connect-timeout given, in the order curl sets them.
    private List<(string Name, TimeSpan Remaining)> GivenTimers()
    {
        var timers = new List<(string Name, TimeSpan Remaining)>();
        if (transferTimeout is { } transfer)
        {
            timers.Add((TransferTimeoutTimer, transfer));
        }

        if (connectTimeout is { } connect)
        {
            timers.Add((ConnectTimeoutTimer, connect));
        }

        return timers;
    }

    /// <summary>Writes the wait in which the second family's delay ran out.</summary>
    public void SecondFamilyDue()
    {
        _secondFamilyStartedOnTime = true;
        WriteWait();
        foreach (var attempt in _ongoing)
        {
            WriteTcp($"not connected yet on fd={attempt.Descriptor}");
        }

        WriteChecked();
        WriteHappyEyeballs("happy eyeballs timeout expired, start next attempt");
    }

    /// <summary>
    /// Writes the wait in which the attempt at <paramref name="remoteEndPoint" /> failed, before
    /// the race's <c>connect to ... failed</c> line.
    /// </summary>
    /// <param name="remoteEndPoint">Where the attempt went.</param>
    /// <param name="localEndPoint">The end its socket was bound to, when the failure tells it.</param>
    public void AttemptFailing(IPEndPoint remoteEndPoint, IPEndPoint? localEndPoint = null)
    {
        WriteHeldLines(remoteEndPoint, localEndPoint);
        WriteWait();
        WriteTcp($"poll/select error on fd={Find(remoteEndPoint).Descriptor}");
    }

    /// <summary>
    /// Writes the failed attempt's socket closing, after the race's <c>connect to ... failed</c> line.
    /// </summary>
    /// <param name="remoteEndPoint">Where the attempt went.</param>
    public void AttemptFailed(IPEndPoint remoteEndPoint)
    {
        _ongoing.Remove(Find(remoteEndPoint));
        WriteTcp("destroy");
        WriteChecked();
    }

    /// <summary>
    /// Writes the wait in which the attempt at <paramref name="remoteEndPoint" /> connected,
    /// the closing of every other attempt still running, and the filter's <c>Connected to</c> line.
    /// </summary>
    /// <param name="remoteEndPoint">Where the winning attempt went.</param>
    /// <param name="localEndPoint">The end its socket was bound to.</param>
    public void AttemptConnected(IPEndPoint remoteEndPoint, IPEndPoint? localEndPoint = null)
    {
        WriteHeldLines(remoteEndPoint, localEndPoint);
        WriteWait();
        var winner = Find(remoteEndPoint);
        WriteHappyEyeballs($"attempt [CHAIN]...[!TCP]<fd={winner.Descriptor}>");
        foreach (var attempt in _ongoing)
        {
            WriteTcp(attempt == winner ? $"connected on fd={attempt.Descriptor}" : $"not connected yet on fd={attempt.Descriptor}");
        }

        WriteHappyEyeballs($"connect attempt #{winner.Number} successful");
        CloseLosers(winner);
        WriteHappyEyeballs($"merged winner [CHAIN][!DNS][!SETUP][HAPPY-EYEBALLS][TCP]<fd={winner.Descriptor}>");
        WriteHappyEyeballs($"Connected to {host} ({remoteEndPoint.Address}) port {remoteEndPoint.Port}");
        WriteTimer(HappyEyeballsTimer, "cleared");
    }

    private void CloseLosers((IPEndPoint RemoteEndPoint, int Descriptor, int Number) winner)
    {
        foreach (var attempt in _ongoing.Where(attempt => attempt != winner))
        {
            WriteTcp("destroy");
            WriteTcp($"cf_socket_close, fd={attempt.Descriptor}");
        }

        _ongoing.Clear();
    }

    /// <summary>Writes the lines with which the filter gives up once every address has failed.</summary>
    public void NoMoreAttempts()
    {
        WriteHappyEyeballs("want to do more");
        WriteHappyEyeballs("check for next AAAA address: none");
        WriteHappyEyeballs("check for next A address: none");
        WriteHappyEyeballs("no more attempts to try");
        WriteHappyEyeballs("baller 0: result=7");
    }

    /// <summary>
    /// Writes the lines still held for an attempt that never ended, such as one the connect timeout cancelled, and the wait it ended in.
    /// </summary>
    public void RaceEnded()
    {
        WriteHeldLinesOfARunningAttempt();
        if (_timersOfTheWait is not null)
        {
            WriteWait();
        }
    }

    private void WriteHeldLinesOfARunningAttempt()
    {
        if (_awaitingLocalEnd is { } awaiting)
        {
            WriteHeldLines(awaiting.RemoteEndPoint, null);
        }
    }

    // Writes the local address line of the attempt awaiting one, from localEndPoint when that attempt is the one
    // that ended, then the lines held behind it.
    private void WriteHeldLines(IPEndPoint endedAttempt, IPEndPoint? localEndPoint)
    {
        if (_awaitingLocalEnd is not { } awaiting)
        {
            return;
        }

        _awaitingLocalEnd = null;
        var ownEnd = awaiting.RemoteEndPoint.Equals(endedAttempt) ? localEndPoint : null;
        var localEnd = ownEnd ?? UnspecifiedEndOf(awaiting.RemoteEndPoint.AddressFamily);
        WriteTcp($"local address {localEnd.Address} port {localEnd.Port}");
        foreach (var line in awaiting.Lines)
        {
            inner.ReportInfo(line);
        }
    }

    private static IPEndPoint UnspecifiedEndOf(AddressFamily family) =>
        new(family == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);

    private void Write(string line)
    {
        if (_awaitingLocalEnd is { } awaiting)
        {
            awaiting.Lines.Add(line);
            return;
        }

        inner.ReportInfo(line);
    }

    /// <inheritdoc />
    public void ReportInfo(string text)
    {
        if (tracesHappyEyeballs && _attempts == 0 && text.StartsWith(FirstDnsResultPrefix, StringComparison.Ordinal))
        {
            // curl takes each family's first result as its ballers look for it, so the line waits for them.
            _heldDnsResults.Enqueue(text);
            return;
        }

        if (!text.StartsWith(TryingPrefix, StringComparison.Ordinal))
        {
            Write(text);
            return;
        }

        var remoteEndPoint = IPEndPoint.Parse(text[TryingPrefix.Length..^TryingSuffix.Length]);
        WriteAttemptStarting(remoteEndPoint.AddressFamily == AddressFamily.InterNetworkV6);
        WriteHappyEyeballs("attempt [CHAIN]...[!TCP]");
        Write(text);
        WriteSocketOpened(remoteEndPoint);
    }

    // curl's ballers look for an IPv6 address first; a later attempt looks only in its own family.
    private void WriteAttemptStarting(bool isIPv6)
    {
        var (recordType, version) = isIPv6 ? ("AAAA", "ipv6") : ("A", "ipv4");
        if (_attempts == 0)
        {
            WriteHappyEyeballs("init ip ballers for transport 3");
            WriteHappyEyeballs("want to do more");
            WriteHeldDnsResults(isIPv6 ? _heldDnsResults.Count : 1);
            if (!isIPv6)
            {
                WriteHappyEyeballs("check for next AAAA address: none");
            }

            WriteHeldDnsResults(_heldDnsResults.Count);
            WriteHappyEyeballs($"check for next {recordType} address: found");
            WriteHappyEyeballs($"starting first attempt for {version} -> 0");
            return;
        }

        WriteHappyEyeballs("want to do more");
        WriteHappyEyeballs($"check for next {recordType} address: found");
        WriteHappyEyeballs($"starting next attempt for {version} -> 0");
        foreach (var attempt in _ongoing)
        {
            WriteTcp($"not connected yet on fd={attempt.Descriptor}");
        }
    }

    private void WriteHeldDnsResults(int count)
    {
        while (count-- > 0 && _heldDnsResults.TryDequeue(out var line))
        {
            Write(line);
        }
    }

    private void WriteSocketOpened(IPEndPoint remoteEndPoint)
    {
        var descriptor = FirstSocketDescriptor + _attempts;
        _ongoing.Add((remoteEndPoint, descriptor, _attempts));
        // An earlier attempt still dialling gets its line now, before this one's socket lines.
        WriteHeldLinesOfARunningAttempt();
        // Only curl's Winsock build says so (cf-socket.c).
        if (runsOnWindows)
        {
            WriteTcp($"Set TCP_KEEP* on fd={descriptor}");
        }

        WriteTcp($"cf_socket_open() -> 0, fd={descriptor}");
        if (tracesTcp)
        {
            _awaitingLocalEnd = (remoteEndPoint, []);
        }

        WriteChecked();
        _timersOfTheWait = TimersOfTheWait();
        _attempts++;
    }

    // The timers the multi waits on once the attempt's socket is open. Volatile values are written from the configured delays
    // (ADR-0357). Once the second family started on time, the -m and connect timeouts are the only timers left, with the second
    // family's delay gone from each.
    private List<(string Name, TimeSpan Remaining)> TimersOfTheWait() => _attempts switch
    {
        0 => TimersOfTheFirstWait(),
        1 when _secondFamilyStartedOnTime => [.. GivenTimers().Select(timer => (timer.Name, timer.Remaining - _secondFamilyTimeout!.Value))],
        _ => [],
    };

    // The second family's delay, whose timer is set and named here, and the timeouts given.
    private List<(string Name, TimeSpan Remaining)> TimersOfTheFirstWait()
    {
        if (_secondFamilyTimeout is not { } secondFamily)
        {
            return GivenTimers();
        }

        WriteHappyEyeballs($"next HAPPY_EYEBALLS timeout in {(long)secondFamily.TotalMilliseconds}ms");
        WriteTimer(HappyEyeballsTimer, $"set for {Microseconds(secondFamily)}us");
        return [(HappyEyeballsTimer, secondFamily), .. GivenTimers()];
    }

    // curl's multi writes each pending timer's "expires in" line when it is traced, nearest first, then
    // names the nearest as the one that "gives multi timeout", in milliseconds rounded up (measured,
    // BL-1210 and BL-1258 Notes).
    private void WriteTimers(List<(string Name, TimeSpan Remaining)> pending)
    {
        if (pending.Count == 0)
        {
            return;
        }

        var nearestFirst = pending.OrderBy(timer => timer.Remaining).ToList();
        if (tracesTimerExpiry)
        {
            foreach (var (name, remaining) in nearestFirst)
            {
                WriteTimer(name, $"expires in {Microseconds(remaining)}us");
            }
        }

        var nearest = nearestFirst[0];
        WriteTimer(nearest.Name, $"gives multi timeout in {(long)Math.Ceiling(nearest.Remaining.TotalMilliseconds)}ms");
    }

    // curl 8.24.0 names its timers in microseconds followed by "us" (measured, BL-7523).
    private static long Microseconds(TimeSpan timeout) => (long)timeout.TotalMicroseconds;

    // The wait that ends here: the multi collects the sockets to poll, then reads its timers (curl 8.24.0, BL-7710). It is
    // written only as it ends, because the DNS filter's lines, which curl writes before it, come once the attempt has started.
    private void WriteWait()
    {
        WritePollRound();
        WriteTimers(_timersOfTheWait ?? []);
        _timersOfTheWait = null;
    }

    private void WritePollRound()
    {
        foreach (var attempt in _ongoing)
        {
            WriteTcp($"adjust_pollset, !connected, POLLOUT fd={attempt.Descriptor}");
        }

        WriteHappyEyeballs($"adjust_pollset -> 0, {_ongoing.Count} socks");
    }

    private void WriteChecked() => WriteHappyEyeballs($"checked connect attempts: {_ongoing.Count} ongoing, 0 inconclusive");

    private (IPEndPoint RemoteEndPoint, int Descriptor, int Number) Find(IPEndPoint remoteEndPoint) =>
        _ongoing.First(attempt => attempt.RemoteEndPoint.Equals(remoteEndPoint));

    private void WriteHappyEyeballs(string text)
    {
        if (tracesHappyEyeballs)
        {
            Write($"[HAPPY-EYEBALLS] {text}");
        }
    }

    private void WriteTimer(string name, string text)
    {
        if (tracesTimer)
        {
            Write($"[TIMER] [{name}] {text}");
        }
    }

    private void WriteTcp(string text)
    {
        if (tracesTcp)
        {
            Write($"[TCP] {text}");
        }
    }

    /// <inheritdoc />
    public void ReportConnectionOpened(ConnectionOpenedEvent opened) => inner.ReportConnectionOpened(opened);

    /// <inheritdoc />
    public void ReportConnectionReused(ConnectionReusedEvent reused) => inner.ReportConnectionReused(reused);

    /// <inheritdoc />
    public void ReportTlsHandshake(TlsHandshakeEvent handshake) => inner.ReportTlsHandshake(handshake);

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
    public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => inner.ReportRequestHeader(bytes);

    /// <inheritdoc />
    public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => inner.ReportResponseHeader(bytes);

    /// <inheritdoc />
    public void ReportDataSent(ReadOnlySpan<byte> bytes) => inner.ReportDataSent(bytes);

    /// <inheritdoc />
    public void ReportDataReceived(ReadOnlySpan<byte> bytes) => inner.ReportDataReceived(bytes);
}
