using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>Connects every transfer to a new HTTP/3 session on <paramref name="quic" />.</summary>
/// <param name="quic">The QUIC connection.</param>
public sealed class Http3SessionConnector(FakeMultiplexedConnection quic) : IConnector
{
    /// <inheritdoc />
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken)
    {
        IConnection session = openSession(quic);
        SessionHoldingConnection pooled = new(session);
        pooled.TryHoldSession((IConnectionSession)session);
        return ValueTask.FromResult(ConnectResult.Connected(pooled));
    }
}
