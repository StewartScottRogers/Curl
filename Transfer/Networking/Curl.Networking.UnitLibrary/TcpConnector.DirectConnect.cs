using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class TcpConnector
{
    private async ValueTask<ConnectResult> ConnectDirectlyAsync(
        ConnectTarget target,
        ConnectDestination destination,
        long started,
        CancellationToken cancellationToken)
    {
        (target, var trace, var httpsConnect, var attempt) = TracingConnectionFilters(target, destination);
        var result = await ConnectDirectlyTracedAsync(target, destination, started, trace, cancellationToken).ConfigureAwait(false);
        ReportHttpsConnectFailure(httpsConnect, result, attempt);
        return result;
    }

    private static void ReportHttpsConnectFailure(HttpsConnectFilterTraceEvents? httpsConnect, ConnectResult result, FirstHttpsConnectAttempt? attempt = null)
    {
        if (result.ExitCode != CurlExitCode.Ok)
        {
            ReportHttpsConnectAttemptFailure(httpsConnect, attempt, result.ExitCode);
        }
    }

    private ValueTask<ConnectResult> ConnectDirectlyTracedAsync(
        ConnectTarget target,
        ConnectDestination destination,
        long started,
        ConnectAttemptTraceEvents? trace,
        CancellationToken cancellationToken)
    {
        if (OnionAddress.IsRefused(destination.Host))
        {
            ReportOnionRefused(target.Events, destination);
            return ValueTask.FromResult(ConnectResult.Failed(CurlExitCode.CouldntResolveHost, OnionAddress.RefusalMessage));
        }

        return ResolveAndDialDirectlyAsync(target, destination, started, trace, cancellationToken);
    }

    // The host:port a failed dial names: the target's, or for a forward proxy asked to tunnel
    // elsewhere (tftp:// through an HTTP proxy) the destination it was given (BL-6223).
    private static string NamedInConnectFailure(ConnectTarget target) =>
        AsksForUdpTunnel(target)
            ? target.ConnectFailureDestination!
            : $"{HostWithoutZoneId(target.Host)}:{target.Port}";

    // A forward proxy that is asked to tunnel UDP to the destination the failure names.
    private static bool AsksForUdpTunnel(ConnectTarget target) =>
        target.IsForwardProxy && target.ConnectFailureDestination is not null;

    // curl's closing line of a connect that dialled the destination (or the forward proxy) itself, whatever ended it.
    private static string FailedToConnectDirectly(ConnectTarget target, ConnectDestination destination, long elapsedMilliseconds, string reason)
    {
        var via = destination.IsMapped ? $" via {destination.Host}:{destination.Port}" : string.Empty;
        var overProxy = target.IsForwardProxy ? $" over proxy {target.Host}" : string.Empty;
        return $"Failed to connect to {NamedInConnectFailure(target)}{via}{overProxy} after {elapsedMilliseconds} ms: {reason}";
    }

    private async ValueTask<ConnectResult> ResolveAndDialDirectlyAsync(
        ConnectTarget target,
        ConnectDestination destination,
        long started,
        ConnectAttemptTraceEvents? trace,
        CancellationToken cancellationToken)
    {
        var ((addresses, failure), fromCache) = await ResolveNotingCacheAsync(destination.Host, destination.Port, target, cancellationToken).ConfigureAwait(false);
        if (addresses.Count == 0)
        {
            return NothingToDial(target, destination, failure, fromCache);
        }

        var nameResolved = timeProvider.GetTimestamp();
        var (dialed, lastDialError, lastBindFailure) = await DialFirstReachableAsync(addresses, destination.Port, destination.Host, target, cancellationToken, trace).ConfigureAwait(false);
        if (dialed is null)
        {
            var elapsedMilliseconds = (long)timeProvider.GetElapsedTime(target.RaceStarted ?? nameResolved).TotalMilliseconds;
            return DialFailure(
                target.Events,
                lastDialError,
                lastBindFailure,
                new ConnectTimings(started, nameResolved, null, null),
                FailedToConnectDirectly(target, destination, elapsedMilliseconds, DialFailureText(lastBindFailure)));
        }

        var timings = new ConnectTimings(started, nameResolved, timeProvider.GetTimestamp(), null);
        var named = destination.IsMapped ? dialed with { MappedDestination = destination } : dialed;
        var secured = await SecureWhenAskedAsync(named, target, timings, 0, cancellationToken, WritesSslFilterAddedFor(target)).ConfigureAwait(false);
        return WithTimingsWhenFailedWithout(secured, timings);
    }
}
