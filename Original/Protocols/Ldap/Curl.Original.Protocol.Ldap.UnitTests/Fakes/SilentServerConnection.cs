using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ldap.Fakes;

/// <summary>
/// An <see cref="IConnection" /> to a server that can stay silent: each element of <paramref name="reads" /> is one read's
/// bytes, or <see langword="null" /> for a read the server answers nothing to, which calls <paramref name="onSilence" /> and
/// then honours the read's cancellation. Once the script is exhausted every read returns zero, the server closing.
/// </summary>
/// <param name="onSilence">What happens while the server is silent, such as the reader's wait ending.</param>
/// <param name="reads">What the server sends, one read at a time.</param>
public sealed class SilentServerConnection(Action onSilence, params byte[]?[] reads) : IConnection
{
    private readonly List<byte> sent = [];

    private int nextRead;

    private int offset;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Gets every byte written so far, in order.</summary>
    public byte[] Sent => [.. sent];

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (nextRead == reads.Length)
        {
            return ValueTask.FromResult(0);
        }

        if (reads[nextRead] is not { } read)
        {
            nextRead++;
            onSilence();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Nothing ends the wait for a silent server.");
        }

        int length = Math.Min(buffer.Length, read.Length - offset);
        read.AsMemory(offset, length).CopyTo(buffer);
        offset += length;
        if (offset == read.Length)
        {
            nextRead++;
            offset = 0;
        }

        return ValueTask.FromResult(length);
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        sent.AddRange(buffer.Span);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
