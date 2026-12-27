using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Wire;

/// <summary>A fake <see cref="IConnection"/> that hands out a server's bytes, at most <c>readSize</c> of them a read; a short read completes later, as a socket's does.</summary>
internal sealed class ScriptedReplyConnection(string reply, int readSize = int.MaxValue) : IConnection
{
    private readonly byte[] bytes = Encoding.UTF8.GetBytes(reply);

    private int offset;

    public bool IsSecure => false;

    public EndPoint? RemoteEndPoint => null;

    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (readSize != int.MaxValue)
        {
            await Task.Yield();
        }

        int length = Math.Min(Math.Min(bytes.Length - offset, buffer.Length), readSize);
        bytes.AsSpan(offset, length).CopyTo(buffer.Span);
        offset += length;
        return length;
    }

    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
