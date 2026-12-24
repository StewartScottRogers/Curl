using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// A plaintext connection as a TLS provider is given it when the protocol needs it after a failed
/// handshake: disposing this leaves <see cref="Plaintext" /> open. <c>ldap</c> StartTLS uses it to
/// unbind in plaintext.
/// </summary>
/// <param name="plaintext">The connection to pass everything through to.</param>
public sealed class KeptOpenConnection(IConnection plaintext) : IConnection
{
    /// <summary>Gets the connection this one passes through to, which the certificate checks know by its port (ADR-1751).</summary>
    public IConnection Plaintext => plaintext;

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
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        plaintext.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        plaintext.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => plaintext.FlushAsync(cancellationToken);

    /// <summary>Leaves <see cref="Plaintext" /> open; its owner closes it.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
