using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap.Fakes;

/// <summary>
/// An <see cref="IConnector" /> for a server that stops listening: the first <paramref name="connects" /> connects
/// open <paramref name="connection" />, every later one is refused.
/// </summary>
/// <param name="connection">The connection the accepted connects return.</param>
/// <param name="connects">How many connects are accepted.</param>
public sealed class StoppingConnector(IConnection connection, int connects) : IConnector
{
    private int accepted;

    /// <inheritdoc />
    public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
        ValueTask.FromResult(accepted++ < connects
            ? ConnectResult.Connected(connection)
            : ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));
}
