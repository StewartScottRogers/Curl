using System.Net;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>Passes every call on to <paramref name="inner" /> and tells <paramref name="progress" /> when a read gives a byte (BL-7297).</summary>
/// <param name="inner">The dialled connection.</param>
/// <param name="progress">The race's view of the TCP connect.</param>
internal sealed class FirstByteReportingConnection(IConnection inner, TcpConnectProgress progress) : IConnection
{
    public bool IsSecure => inner.IsSecure;

    public EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

    public EndPoint? LocalEndPoint => inner.LocalEndPoint;

    public nint? SocketHandle => inner.SocketHandle;

    public TlsSessionPeer? TlsSessionPeer => inner.TlsSessionPeer;

    public IConnectionSession? Session => inner.Session;

    public HttpNegotiateConnectionState? NegotiateState => inner.NegotiateState;

    public bool IsSharedWithAnotherTransfer => inner.IsSharedWithAnotherTransfer;

    public bool HasPeerClosed => inner.HasPeerClosed;

    public bool HasInputPending => inner.HasInputPending;

    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var read = await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        if (read > 0)
        {
            progress.ReportDataReceived();
        }

        return read;
    }

    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

    public ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteWithoutBlockingAsync(buffer, cancellationToken);

    public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    public void MarkReusable() => inner.MarkReusable();

    public bool TryHoldSession(IConnectionSession session) => inner.TryHoldSession(session);

    public void MarkAuthenticatedAs(HttpRequestIdentity identity, HttpAuthSchemes scheme) => inner.MarkAuthenticatedAs(identity, scheme);

    public void MarkProxyAuthenticatedWithNegotiate() => inner.MarkProxyAuthenticatedWithNegotiate();

    public ValueTask<IConnection?> ClearTlsAsync(bool sendCloseNotifyFirst, CancellationToken cancellationToken) => inner.ClearTlsAsync(sendCloseNotifyFirst, cancellationToken);

    public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken) => inner.ShutDownSendingAsync(cancellationToken);

    public ValueTask DisposeAsync() => inner.DisposeAsync();
}
