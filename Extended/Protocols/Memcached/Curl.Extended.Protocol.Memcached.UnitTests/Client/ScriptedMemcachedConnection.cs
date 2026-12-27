using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Memcached.Client;

/// <summary>A fake <see cref="IConnection"/> that hands out a server's bytes and records what is written and kept.</summary>
internal sealed class ScriptedMemcachedConnection(string reply) : IConnection
{
    private readonly byte[] bytes = Encoding.UTF8.GetBytes(reply);

    private int offset;

    public bool IsSecure => false;

    public EndPoint? RemoteEndPoint => null;

    public bool FailsReads { get; init; }

    public bool FailsWrites { get; init; }

    public MemoryStream Written { get; } = new();

    public string WrittenText => Encoding.UTF8.GetString(Written.ToArray());

    public bool IsMarkedReusable { get; private set; }

    public bool IsDisposed { get; private set; }

    public void MarkReusable() => IsMarkedReusable = true;

    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (FailsReads)
        {
            throw new IOException("reset");
        }

        int length = Math.Min(bytes.Length - offset, buffer.Length);
        bytes.AsSpan(offset, length).CopyTo(buffer.Span);
        offset += length;
        return ValueTask.FromResult(length);
    }

    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (FailsWrites)
        {
            throw new IOException("reset");
        }

        Written.Write(buffer.Span);
        return ValueTask.CompletedTask;
    }

    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
