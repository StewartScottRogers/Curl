using System.Net;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A UDP-based protocol's datagrams through a SOCKS5 or SOCKS5h proxy (BL-6469, ADR-1546): a UDP ASSOCIATE request on
/// a TCP control connection to the proxy, then every datagram to the relay its reply names, behind the RFC 1928
/// section 7 header (<see cref="Socks5UdpRelayChannel" />).
/// </summary>
public sealed partial class TcpConnector
{
    /// <summary>
    /// Gets what opens the UDP socket a SOCKS5 relay's datagrams go through, given the relay's address and port: a
    /// <see cref="UdpChannelOpener" />'s by default, so a test can put a channel of its own in its place.
    /// </summary>
    internal Func<IPEndPoint, IDatagramChannel> OpenSocks5RelayChannel { get; init; } = new UdpChannelOpener().Open;

    /// <summary>
    /// Opens a channel to <paramref name="target" />'s host and port through the SOCKS5 or SOCKS5h proxy
    /// <paramref name="socks" />: the <c>--resolve</c> entries and <c>--connect-to</c> mapping as for a CONNECT-UDP
    /// tunnel, the proxy resolved and dialled, the greeting and authentication a SOCKS5 tunnel runs, the UDP ASSOCIATE
    /// request and its reply, then a UDP socket to the relay, all bounded by <c>--connect-timeout</c>. The channel takes
    /// the connection's number; <c>-v</c> shows <c>Opened SOCKS5 UDP association to &lt;host&gt; port &lt;port&gt; (via
    /// relay &lt;address&gt; port &lt;port&gt;)</c>.
    /// </summary>
    private async ValueTask<DatagramOpenResult> OpenSocks5UdpAssociationAsync(ConnectTarget target, ProxyEndpoint socks, CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        LoadResolveEntriesUnlessLoaded(target.Events);
        var destination = DestinationOf(target);
        if ((_resolveOverrides.ParseError ?? destination.ParseError) is { } parseError)
        {
            return DatagramOpenResult.Failed(_resolveOverrides.ParseFailureCodeWith(destination), parseError);
        }

        var connectLimit = ConnectTimeoutOrDefault(connectTimeout);
        using var timeout = new CancellationTokenSource(connectLimit, timeProvider);
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var opened = await AssociateThroughSocks5Async(target, destination, socks, started, limited.Token).ConfigureAwait(false);
            return opened.Channel is null ? opened : opened.WithConnectionNumber(TakeConnectionNumber());
        }
        catch (OperationCanceledException) when (IsEndedByConnectLimit(timeout, started, connectLimit))
        {
            var message = ConnectionTimeoutMessage(TimedOutMilliseconds(started, connectLimit), IsConnectLimitMaxTime);
            target.Events.ReportInfo(message);
            return DatagramOpenResult.Failed(CurlExitCode.OperationTimedOut, message);
        }
    }

    // Resolves and dials the proxy, runs the UDP ASSOCIATE handshake, and opens the relay's socket.
    private async ValueTask<DatagramOpenResult> AssociateThroughSocks5Async(
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint socks,
        long started,
        CancellationToken cancellationToken)
    {
        var (addresses, exitCode, message) = await ResolveProxyAsync(socks, target, target.Events, cancellationToken).ConfigureAwait(false);
        if (message is not null)
        {
            return DatagramOpenResult.Failed(exitCode, message);
        }

        var nameResolved = timeProvider.GetTimestamp();
        var (dialed, lastDialError, lastBindFailure) = await DialFirstHopAsync(addresses, socks, target, cancellationToken).ConfigureAwait(false);
        if (dialed is null)
        {
            var elapsedMilliseconds = (long)timeProvider.GetElapsedTime(nameResolved).TotalMilliseconds;
            var failed = DialFailure(
                target.Events,
                lastDialError,
                lastBindFailure,
                new ConnectTimings(started, nameResolved, null, null),
                FailedToConnectOverProxy(target, socks, socks, elapsedMilliseconds, DialFailureText(lastBindFailure)));
            return DatagramOpenResult.Failed(failed.ExitCode, failed.ErrorMessage!);
        }

        return await OpenSocks5RelayAsync(dialed, target, destination, socks, cancellationToken).ConfigureAwait(false);
    }

    // The UDP ASSOCIATE handshake on the dialled control connection, and the relay's socket once it is granted; the
    // control connection is disposed when the handshake fails or throws.
    private async ValueTask<DatagramOpenResult> OpenSocks5RelayAsync(
        DialedSocket dialed,
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint socks,
        CancellationToken cancellationToken)
    {
        var (association, failure, exception) = await RunSocks5UdpAssociateAsync(dialed.Connection, target, destination, socks, cancellationToken).ConfigureAwait(false);
        if (association is null)
        {
            await dialed.Connection.DisposeAsync().ConfigureAwait(false);
            exception?.Throw();
            return DatagramOpenResult.Failed(failure!.ExitCode, failure.ErrorMessage!);
        }

        var relay = ReachableRelay(association.Relay, dialed.RemoteEndPoint?.Address);
        IDatagramChannel relayChannel;
        try
        {
            relayChannel = OpenSocks5RelayChannel(relay);
        }
        catch (SocketException socketFailure)
        {
            await dialed.Connection.DisposeAsync().ConfigureAwait(false);
            return DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, $"Failed to open a UDP socket to the SOCKS5 relay {relay.Address} port {relay.Port}: {socketFailure.SocketErrorCode}");
        }

        target.Events.ReportInfo($"Opened SOCKS5 UDP association to {destination.Host} port {destination.Port} (via relay {relay.Address} port {relay.Port})");
        return DatagramOpenResult.Opened(new Socks5UdpRelayChannel(dialed.Connection, relayChannel, association.DatagramHeader));
    }

    // RFC 1928 section 6: a relay bound to an unspecified address is reached at the proxy's own address, which for a proxy
    // behind a Unix domain socket (no address) is this machine's loopback one.
    private static IPEndPoint ReachableRelay(IPEndPoint relay, IPAddress? proxyAddress)
    {
        if (relay.Address.Equals(IPAddress.Any))
        {
            return new IPEndPoint(proxyAddress ?? IPAddress.Loopback, relay.Port);
        }

        return relay.Address.Equals(IPAddress.IPv6Any) ? new IPEndPoint(proxyAddress ?? IPAddress.IPv6Loopback, relay.Port) : relay;
    }

    private async ValueTask<(Socks5UdpAssociation? Association, ConnectResult? Failure, ExceptionDispatchInfo? Exception)> RunSocks5UdpAssociateAsync(
        IConnection connection,
        ConnectTarget target,
        ConnectDestination destination,
        ProxyEndpoint socks,
        CancellationToken cancellationToken)
    {
        try
        {
            var (association, failure) = await SocksProxyTunnel.AssociateUdpAsync(
                connection,
                socks,
                destination.Host,
                destination.Port,
                (host, port, token) => ResolveForSocksAsync(host, port, socks.Kind, target, token),
                Socks5Authentication,
                target.Events,
                TracesSocksFilter ? target.Events : null,
                cancellationToken).ConfigureAwait(false);
            return (association, failure, null);
        }
        catch (Exception exception)
        {
            return (null, null, ExceptionDispatchInfo.Capture(exception));
        }
    }
}
