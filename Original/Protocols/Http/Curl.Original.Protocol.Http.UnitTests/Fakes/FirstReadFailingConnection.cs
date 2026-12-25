using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http.Fakes;

/// <summary>An <see cref="IConnection" /> whose first read waits until it is made to fail, and whose later reads give one byte each.</summary>
public sealed class FirstReadFailingConnection : IConnection
{
    // Its continuations run at once, so the reader has seen the failure by the time FailFirstRead returns.
    private readonly TaskCompletionSource<int> firstRead = new();

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Gets how many reads have been asked for.</summary>
    public int ReadCount { get; private set; }

    /// <summary>Makes the first read fail with <paramref name="failure" />.</summary>
    /// <param name="failure">What the read throws.</param>
    public void FailFirstRead(IOException failure) => firstRead.SetException(failure);

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
        ++ReadCount == 1 ? new ValueTask<int>(firstRead.Task) : ValueTask.FromResult(1);

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
