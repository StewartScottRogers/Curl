using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    /// <summary>
    /// Gets the shortest connect limit a loopback destination is held to, 100 ms. curl's non-blocking
    /// connect to loopback completes before its timer is first checked, so <c>--connect-timeout 0.01</c>
    /// connects; here the runtime's own overhead can pass 10 ms first (CGR-187, BL-3716).
    /// </summary>
    public static TimeSpan MinimumLoopbackConnectTimeout { get; } = TimeSpan.FromMilliseconds(100);

    // The most the caller's own limit can run out ahead of this connect's and still be taken for it (CallerLimitLeadFor).
    private static readonly TimeSpan LongestCallerLimitLead = TimeSpan.FromMilliseconds(500);

    private TimeSpan LimitForDestination(ConnectTarget target, ConnectDestination destination, TimeSpan connectLimit) =>
        UnixSocket is null && TunnelProxyOf(target) is null && IsLoopbackDestination(destination.Host) && connectLimit < MinimumLoopbackConnectTimeout
            ? MinimumLoopbackConnectTimeout
            : connectLimit;

    private static bool IsLoopbackDestination(string host) =>
        IsLocalhost(host) || (IPAddress.TryParse(host.Trim('[', ']'), out var address) && IPAddress.IsLoopback(address));

    /// <summary>
    /// Runs the resolve, dials, any tunnel and any TLS handshake under <paramref name="connectLimit" />
    /// on the injected <see cref="TimeProvider" />, counted from <paramref name="started" /> (ADR-0117).
    /// A cancellation that ends the connect at its limit (<see cref="IsEndedByConnectLimit" />) is
    /// curl 8.24.0's exit 28 <c>Connection timeout after &lt;n&gt; ms</c> (<c>Connection timed out after &lt;n&gt; milliseconds</c> when <see cref="IsConnectLimitMaxTime" />), also
    /// reported on the target's events as its <c>-v</c> repeats it (measured, BL-510); any
    /// other cancellation escapes.
    /// </summary>
    private async ValueTask<ConnectResult> ConnectWithinTimeoutAsync(
        ConnectTarget target,
        ConnectDestination destination,
        long started,
        TimeSpan connectLimit,
        CancellationToken cancellationToken)
    {
        connectLimit = LimitForDestination(target, destination, connectLimit);
        using var timeout = new CancellationTokenSource(connectLimit, timeProvider);
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            if (UnixSocket is { } unixSocketAddress)
            {
                return await ConnectOverUnixSocketAsync(target, unixSocketAddress, started, limited.Token).ConfigureAwait(false);
            }

            return TunnelProxyOf(target) is { } proxy
                ? await ConnectThroughProxyAsync(target, destination, proxy, started, limited.Token).ConfigureAwait(false)
                : await ConnectDirectlyAsync(target, destination, started, limited.Token).ConfigureAwait(false);
        }
        catch (CanceledWhileResolvingException) when (IsEndedByConnectLimit(timeout, started, connectLimit))
        {
            // Only a resolve cancelled at the limit is curl's "Resolving timed out" (CGR-284); an earlier cancellation escapes.
            return ResolveTimedOutFailure(target, destination, TimedOutMilliseconds(started, connectLimit));
        }
        catch (OperationCanceledException canceled) when (IsEndedByConnectLimit(timeout, started, connectLimit))
        {
            return ConnectLimitFailure(target, destination, canceled, TimedOutMilliseconds(started, connectLimit));
        }
    }

    // The exit 28 failure of a connect its limit ended, worded for what was awaited, its -v lines reported. curl 8.24.0
    // prints "Connection timeout after N ms" only while the TCP connect is pending (lib/cf-ip-happy.c); a limit that passes
    // once the TCP connection is open, as in the TLS handshake, is multi.c's "Connection timed out after N milliseconds" (BL-6861).
    private ConnectResult ConnectLimitFailure(ConnectTarget target, ConnectDestination destination, OperationCanceledException canceled, long milliseconds)
    {
        var isTcpConnected = ConnectResult.CarriedBy(canceled)?.IsTcpConnectedBeforeFailure == true;
        var isEndedByMaxTime = IsConnectLimitMaxTime || isTcpConnected;
        var message = ConnectLimitMessage(canceled, isTcpConnected, milliseconds);
        target.Events.ReportInfo(message);
        if (!isEndedByMaxTime)
        {
            ReportFailedToConnectAtLimit(target, destination, milliseconds);
        }

        return TimedOutFailure(canceled, message);
    }

    // The words alone, a CONNECT's and a CONNECT-UDP's reply being awaited in the same ones.
    private string ConnectLimitMessage(OperationCanceledException canceled, bool isTcpConnected, long milliseconds) =>
        canceled.Data[AwaitingConnectReplyKey] is true && !IsConnectLimitMaxTime
            ? ProxyConnectTimedOutMessage
            : ConnectionTimeoutMessage(milliseconds, IsConnectLimitMaxTime || isTcpConnected);

    // The exit 28 failure of a resolve its limit ended. curl 8.24.0 prints "Resolving timed out after N milliseconds", except
    // for a DoH server that never answers when --connect-timeout, not -m, ended it: then "Connection timeout after N ms"
    // followed by the closing "Failed to connect ... Timeout was reached" line, as for a connect (BL-6909, STD-498).
    private ConnectResult ResolveTimedOutFailure(ConnectTarget target, ConnectDestination destination, long milliseconds)
    {
        var isDohConnectTimeout = KindOfResolver is DohDnsResolver && !IsConnectLimitMaxTime;
        var message = isDohConnectTimeout
            ? ConnectionTimeoutMessage(milliseconds, isEndedByMaxTime: false)
            : $"Resolving timed out after {milliseconds} milliseconds";
        target.Events.ReportInfo(message);
        if (isDohConnectTimeout)
        {
            ReportFailedToConnectAtLimit(target, destination, milliseconds);
        }

        return ConnectResult.Failed(CurlExitCode.OperationTimedOut, message);
    }

    // curl 8.24.0 follows "Connection timeout after N ms" with its closing line, the reason "Timeout was reached", for a
    // connect that dialled the destination, a forward proxy or a proxy's first hop; the exit 28 message stays the first line (BL-6907).
    private void ReportFailedToConnectAtLimit(ConnectTarget target, ConnectDestination destination, long milliseconds)
    {
        if (UnixSocket is not null)
        {
            return;
        }

        target.Events.ReportInfo(TunnelProxyOf(target) is { } proxy
            ? FailedToConnectOverProxy(target, proxy, FirstHopTo(proxy), milliseconds, ConnectLimitReason)
            : FailedToConnectDirectly(target, destination, milliseconds, ConnectLimitReason));
    }

    private const string ConnectLimitReason = "Timeout was reached";

    // curl 8.24.0's words for --connect-timeout passing while a CONNECT's reply is awaited; -m keeps multi.c's (STD-558).
    private const string ProxyConnectTimedOutMessage = "Proxy CONNECT aborted due to timeout";

    // Marks a cancellation that came while a CONNECT's or CONNECT-UDP's reply was awaited.
    private const string AwaitingConnectReplyKey = "Curl.TcpConnector.AwaitingConnectReply";

    private static void MarkIfCanceledAwaitingConnectReply(Exception exception)
    {
        if (exception is OperationCanceledException canceled)
        {
            canceled.Data[AwaitingConnectReplyKey] = true;
        }
    }

    // The exit 28 failure of a connect its limit ended, carrying the resolve's timings and whatever the cancellation
    // carried: that the TCP connection was open (STD-231), its end points, and a proxy's reply to the CONNECT (STD-238).
    private static ConnectResult TimedOutFailure(OperationCanceledException canceled, string message)
    {
        var carried = ConnectResult.CarriedBy(canceled) ?? ConnectResult.Failed(CurlExitCode.OperationTimedOut, message);
        return ConnectResult.Failed(
                CurlExitCode.OperationTimedOut,
                message,
                carried.Timings ?? (canceled as CanceledAfterResolveException)?.Timings,
                carried.ConnectionNumber,
                carried.ProxyConnectResponseCode,
                carried.LastSocketError,
                carried.ProxyError,
                carried.ConnectReplyHeadersStored,
                carried.ProxyConnectHeaderBytes)
            .WithTcpConnectedBeforeFailure(carried.IsTcpConnectedBeforeFailure)
            .WithEndPointsBeforeFailure(carried.LocalEndPointBeforeFailure, carried.RemoteEndPointBeforeFailure);
    }

    // True when this connect's own timer fired, which on Linux can be a few milliseconds before the clock reads the
    // limit, or when the clock has reached the limit as IsAtConnectLimit judges it (ADR-1457).
    private bool IsEndedByConnectLimit(CancellationTokenSource ownTimer, long started, TimeSpan connectLimit) =>
        ownTimer.IsCancellationRequested || IsAtConnectLimit(timeProvider.GetElapsedTime(started), connectLimit);

    // True when a cancellation this long into a connect is its limit passing: the clock is within CallerLimitLeadFor
    // of the limit or past it. -m is the same limit, but its clock starts before the connect's, so its cancellation
    // arrives with that much of the limit still to run (ADR-1457).
    internal static bool IsAtConnectLimit(TimeSpan elapsed, TimeSpan connectLimit) =>
        elapsed >= connectLimit - CallerLimitLeadFor(connectLimit);

    // A quarter of the limit, at most LongestCallerLimitLead.
    private static TimeSpan CallerLimitLeadFor(TimeSpan connectLimit) =>
        connectLimit / 4 < LongestCallerLimitLead ? connectLimit / 4 : LongestCallerLimitLead;

    // The N of a timed-out message: the time since the connect started, but never less than the limit that passed,
    // since curl's N counts from the transfer's start, where -m's clock started, and so is never below the limit.
    private long TimedOutMilliseconds(long started, TimeSpan connectLimit) =>
        TimedOutMilliseconds(timeProvider.GetElapsedTime(started), connectLimit);

    /// <summary>
    /// Formats the exit 28 message of a connect that <c>--connect-timeout</c> ended: curl 8.24.0's
    /// <c>Connection timeout after N ms</c> (<c>lib/cf-ip-happy.c</c>), not the <c>Connection timed out after N
    /// milliseconds</c> that <c>-m</c> ending a connect prints (ADR-1641, BL-6808).
    /// </summary>
    /// <param name="milliseconds">The N of the message.</param>
    /// <param name="isEndedByMaxTime"><see langword="true" /> when <c>-m</c>, the smaller limit, ended it.</param>
    /// <returns>The message.</returns>
    internal static string ConnectionTimeoutMessage(long milliseconds, bool isEndedByMaxTime) =>
        isEndedByMaxTime
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Connection timed out after {milliseconds} milliseconds")
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Connection timeout after {milliseconds} ms");

    internal static long TimedOutMilliseconds(TimeSpan elapsed, TimeSpan connectLimit) =>
        (long)(elapsed > connectLimit ? elapsed : connectLimit).TotalMilliseconds;

    private static TimeSpan ConnectTimeoutOrDefault(TimeSpan? connectTimeout) =>
        connectTimeout is { } given && given > TimeSpan.Zero ? given : DefaultConnectTimeout;
}
