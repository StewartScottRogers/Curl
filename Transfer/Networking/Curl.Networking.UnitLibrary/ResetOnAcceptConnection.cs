using System.Net;
using System.Net.Sockets;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// A connection the server reset as soon as it accepted it: every read fails with the reset, and so does
/// the write that opens a TLS handshake. Any other write is taken, as curl 8.24.0's is, so a cleartext
/// request fails at the read behind it: <c>Recv failure</c>, where TLS is <c>Send failure</c>
/// (measured on Linux, BL-7388, ADR-1978).
/// </summary>
/// <param name="remoteEndPoint">The address connected to.</param>
/// <param name="localEndPoint">The local end of the connect.</param>
internal sealed class ResetOnAcceptConnection(EndPoint remoteEndPoint, EndPoint localEndPoint) : IConnection
{
    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => remoteEndPoint;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => localEndPoint;

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        ValueTask.FromException<int>(Reset("read data from"));

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        OpensTlsHandshake(buffer.Span) ? ValueTask.FromException(Reset("write data to")) : ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // A TLS record of type handshake (22) and major version 3: the ClientHello, which curl sends after the
    // reset has arrived, having loaded its trust anchors first.
    private static bool OpensTlsHandshake(ReadOnlySpan<byte> bytes) => bytes is [0x16, 0x03, ..];

    // What NetworkStream throws on such a socket, the SocketException inside carrying the platform's words.
    private static IOException Reset(string operation)
    {
        var reset = new SocketException((int)SocketError.ConnectionReset);
        return new IOException($"Unable to {operation} the transport connection: {reset.Message}.", reset);
    }
}
