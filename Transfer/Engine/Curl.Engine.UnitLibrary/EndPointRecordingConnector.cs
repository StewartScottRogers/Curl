using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Connects through <paramref name="connector" /> and records each connection it opens with
/// <paramref name="recorder" />: the connect's <see cref="ConnectResult.LocalEndPoint" /> and
/// the connection's <see cref="IConnection.RemoteEndPoint" /> (ADR-0119), and whether each
/// connect's target names a proxy (BL-7050).
/// </summary>
/// <param name="connector">Opens the connections.</param>
/// <param name="recorder">Remembers the first connection the transfer opens.</param>
internal sealed class EndPointRecordingConnector(IConnector connector, ConnectionEndPointRecorder recorder) : IConnector
{
    /// <summary>
    /// Connects as the wrapped connector does and records the connection it opened; a connect that
    /// succeeds after an earlier address failed also records that address's last socket error, and
    /// a failed connect records its last socket error and proxy error (BL-2374, BL-3328); either records the proxy
    /// CONNECT reply, the source of <c>%{http_connect}</c> and of the tunnel's part of <c>%{size_header}</c> and <c>%{num_headers}</c> (BL-5893, BL-6019);
    /// a connect that failed, or was cancelled, after its TCP connection opened is counted for <c>%{num_connects}</c> (STD-231),
    /// a cancelled one records the CONNECT reply its cancellation carries, a handshake's inside a tunnel (STD-238),
    /// and one whose TLS handshake failed with exit 35 or 60 also keeps its timings (BL-6100).
    /// </summary>
    /// <param name="target">Where to connect.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>The connect's result, unchanged.</returns>
    public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        recorder.RecordProxyOf(target);
        ConnectResult connect;
        try
        {
            connect = await connector.ConnectAsync(target, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled) when (canceled.Data.Contains(ConnectResult.TcpConnectedOnCancellationKey))
        {
            RecordCancelledHandshake(canceled);
            throw;
        }

        // A failure carrying a peer had its TCP connection open, so curl counts it whatever failed it: a client
        // certificate that cannot be loaded and --cert-status included (measured with curl 8.24.0, STD-590).
        if (!recorder.RecordFailedHandshake(connect) && (connect.IsTcpConnectedBeforeFailure || connect.RemoteEndPointBeforeFailure is not null))
        {
            recorder.RecordFailedAfterOpening(connect.LocalEndPointBeforeFailure, connect.RemoteEndPointBeforeFailure);
        }

        recorder.RecordProxyConnect(connect);
        if (connect.Connection is { } connection)
        {
            recorder.Record(connect.LocalEndPoint, connection.RemoteEndPoint, connect.IsReused, connect.Timings);
            recorder.RecordFailedConnect(connect.LastSocketError);
        }
        else
        {
            recorder.RecordFailedConnect(connect.LastSocketError, connect.ProxyError);
        }

        return connect;
    }

    // -m ended a TLS handshake over an open TCP connection, which curl counts in %{num_connects} (STD-231).
    private void RecordCancelledHandshake(OperationCanceledException canceled)
    {
        ConnectResult? carried = ConnectResult.CarriedBy(canceled);
        recorder.RecordFailedAfterOpening(carried?.LocalEndPointBeforeFailure, carried?.RemoteEndPointBeforeFailure);
        if (carried is not null)
        {
            // The handshake ran inside a proxy's tunnel, whose CONNECT reply %{http_connect} reports (STD-238).
            recorder.RecordProxyConnect(carried);
        }
    }

    /// <summary>
    /// Opens a QUIC connection as the wrapped connector does and records its end points;
    /// a failed connect records nothing.
    /// </summary>
    /// <param name="target">Where to connect.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>The connect's result, unchanged.</returns>
    public async ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        recorder.RecordProxyOf(target);
        MultiplexedConnectResult connect = await connector.ConnectMultiplexedAsync(target, cancellationToken).ConfigureAwait(false);
        if (connect.Connection is { } connection)
        {
            recorder.Record(connection.LocalEndPoint as IPEndPoint, connection.RemoteEndPoint as IPEndPoint);
        }

        return connect;
    }

    /// <summary>
    /// Opens a CONNECT-UDP tunnel as the wrapped connector does; the protocol that reads the channel reports its end points.
    /// </summary>
    /// <param name="target">The UDP server's host and port, with the proxy to tunnel through.</param>
    /// <param name="cancellationToken">Cancels the tunnel's opening.</param>
    /// <returns>The wrapped connector's result, unchanged.</returns>
    public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken)
    {
        recorder.RecordProxyOf(target);
        return connector.OpenUdpTunnelAsync(target, cancellationToken);
    }

    /// <summary>
    /// Opens the QUIC session through the wrapped connector, so its pool shares it, recording
    /// the endpoints of a new or reused one, or a failure's last socket error, as <see cref="ConnectAsync" /> does (BL-735),
    /// and the proxy's replies to a CONNECT-UDP, those a cancellation carries included (BL-7587).
    /// </summary>
    /// <param name="target">What to connect to.</param>
    /// <param name="openSession">Builds the session over a new QUIC connection.</param>
    /// <param name="cancellationToken">Cancels the connect.</param>
    /// <returns>The wrapped connector's result.</returns>
    public async ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(
        ConnectTarget target,
        Func<IMultiplexedConnection, IConnection> openSession,
        CancellationToken cancellationToken)
    {
        recorder.RecordProxyOf(target);
        ConnectResult connect;
        try
        {
            connect = await connector.ConnectMultiplexedSessionAsync(target, openSession, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException canceled) when (canceled.Data.Contains(ConnectResult.TcpConnectedOnCancellationKey))
        {
            RecordCancelledHandshake(canceled);
            throw;
        }

        // A connect that failed once the TCP connection to its proxy was open counts in %{num_connects}, whatever the
        // proxy replied to the CONNECT-UDP (measured with curl 8.24.0, BL-7598).
        if (connect.IsTcpConnectedBeforeFailure)
        {
            recorder.RecordFailedAfterOpening();
        }

        recorder.RecordProxyConnect(connect);
        if (connect.Connection is { } connection)
        {
            recorder.Record(connect.LocalEndPoint, connection.RemoteEndPoint, connect.IsReused, connect.Timings);
        }
        else
        {
            recorder.RecordFailedConnect(connect.LastSocketError, connect.ProxyError);
        }

        return connect;
    }
}
