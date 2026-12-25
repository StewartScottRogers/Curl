using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WireGuard.Tunnel;

/// <summary>One TCP connection inside a tunnel other connections may share, holding its local port there.</summary>
/// <param name="stream">The user-space TCP connection.</param>
/// <param name="port">The connection's port in the tunnel, which keeps the tunnel open.</param>
/// <param name="remote">The server's address and port inside the tunnel.</param>
internal sealed class WireGuardConnection(Stream stream, IAsyncDisposable port, IPEndPoint remote) : IConnection
{
    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => remote;

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        stream.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        stream.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) =>
        new(stream.FlushAsync(cancellationToken));

    /// <summary>Closes the TCP connection, then gives its port and its hold on the tunnel back.</summary>
    /// <returns>A task that completes when both are done.</returns>
    public async ValueTask DisposeAsync()
    {
        await stream.DisposeAsync().ConfigureAwait(false);
        await port.DisposeAsync().ConfigureAwait(false);
    }
}
