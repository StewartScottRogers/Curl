using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Forwards every connect to the connector <see cref="Bind" /> was given, so a transfer's extension hooks can be
/// activated - lent this connector (ADR-1039) - before the transports their resolver and datagram hooks shape are
/// built, and still connect through the pooling connector built from those transports (BL-6726).
/// </summary>
internal sealed class LateBoundConnector : IConnector
{
    private IConnector? bound;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No connector has been bound yet.</exception>
    public IReadOnlyList<string> HttpOverTlsApplicationProtocols => Bound.HttpOverTlsApplicationProtocols;

    private IConnector Bound => bound ?? throw new InvalidOperationException("No connector has been bound yet.");

    /// <summary>Gives the connector every later connect goes to.</summary>
    /// <param name="connector">The connector that connects.</param>
    public void Bind(IConnector connector) => bound = connector;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No connector has been bound yet.</exception>
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        Bound.ConnectAsync(target, cancellationToken);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No connector has been bound yet.</exception>
    public ValueTask<MultiplexedConnectResult> ConnectMultiplexedAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        Bound.ConnectMultiplexedAsync(target, cancellationToken);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No connector has been bound yet.</exception>
    public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
        Bound.ConnectMultiplexedSessionAsync(target, openSession, cancellationToken);

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No connector has been bound yet.</exception>
    public ValueTask<DatagramOpenResult> OpenUdpTunnelAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        Bound.OpenUdpTunnelAsync(target, cancellationToken);
}
