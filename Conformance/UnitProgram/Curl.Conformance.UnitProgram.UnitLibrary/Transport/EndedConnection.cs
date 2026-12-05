using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// A plaintext connection whose peer has already closed it: every read is the end of the stream, writes go nowhere,
/// and it counts how often it is disposed. It sits beneath the TLS connection in the port of <c>unit4782</c>.
/// </summary>
public sealed class EndedConnection : IConnection
{
    /// <summary>Gets how many times the connection has been disposed.</summary>
    public int DisposeCount { get; private set; }

    /// <inheritdoc />
    public bool IsSecure { get; }

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint { get; }

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        DisposeCount++;
        return ValueTask.CompletedTask;
    }
}
