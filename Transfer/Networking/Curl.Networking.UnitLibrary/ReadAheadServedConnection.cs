using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The plain-text connection <see cref="SslStreamConnection.ClearTlsAsync" /> hands back when the transport was
/// reading ahead: reads first take what the read-ahead already read (the server's plain-text reply can be
/// among it, taken by a read posted before TLS ended), and every other member goes to
/// <paramref name="plaintext" /> (STD-429, BL-6622).
/// </summary>
/// <param name="plaintext">The connection under TLS.</param>
/// <param name="transport">The stream whose read-ahead may hold bytes.</param>
internal sealed class ReadAheadServedConnection(IConnection plaintext, ConnectionStream transport) : IConnection
{
    /// <inheritdoc />
    public bool IsSecure => plaintext.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => plaintext.RemoteEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => plaintext.LocalEndPoint;

    /// <inheritdoc />
    public nint? SocketHandle => plaintext.SocketHandle;

    /// <inheritdoc />
    public TlsSessionPeer? TlsSessionPeer => plaintext.TlsSessionPeer;

    /// <inheritdoc />
    public IConnectionSession? Session => plaintext.Session;

    /// <inheritdoc />
    public bool IsSharedWithAnotherTransfer => plaintext.IsSharedWithAnotherTransfer;

    /// <inheritdoc />
    public bool HasPeerClosed => plaintext.HasPeerClosed;

    /// <inheritdoc />
    public bool HasInputPending => plaintext.HasInputPending;

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        transport.ReadPlaintextAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        plaintext.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        plaintext.WriteWithoutBlockingAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => plaintext.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public void MarkReusable() => plaintext.MarkReusable();

    /// <inheritdoc />
    public bool TryHoldSession(IConnectionSession session) => plaintext.TryHoldSession(session);

    /// <inheritdoc />
    public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken) =>
        plaintext.ShutDownSendingAsync(cancellationToken);

    /// <inheritdoc />
    public ValueTask DisposeAsync() => plaintext.DisposeAsync();
}
