using System.Net;
using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Networking.Fakes;

/// <summary>
/// A proxy connection that answers a CONNECT-UDP request with <c>reply</c> and then echoes every byte written after the
/// request's head, so each <c>DATAGRAM</c> capsule sent through the tunnel comes back as the far end's answer.
/// </summary>
/// <param name="reply">The proxy's reply head, sent before anything else.</param>
internal sealed class EchoingUdpTunnelProxyConnection(string reply) : IConnection
{
    private readonly Queue<byte> _toRead = new(Encoding.Latin1.GetBytes(reply));
    private readonly SemaphoreSlim _readable = new(0);

    /// <summary>Gets every byte written, the request's head first.</summary>
    public List<byte> Written { get; } = [];

    /// <summary>Gets a value indicating whether the connection was disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => new IPEndPoint(IPAddress.Loopback, 50001);

    /// <summary>Gets the request's head as written, up to and including its empty line.</summary>
    public string RequestHead
    {
        get
        {
            var text = Encoding.Latin1.GetString([.. Written]);
            return text[..(text.IndexOf("\r\n\r\n", StringComparison.Ordinal) + 4)];
        }
    }

    /// <summary>Gets the bytes written after the request's head.</summary>
    public byte[] WrittenAfterHead => [.. Written.Skip(RequestHead.Length)];

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (true)
        {
            lock (_toRead)
            {
                if (_toRead.Count > 0)
                {
                    var count = Math.Min(buffer.Length, _toRead.Count);
                    for (var index = 0; index < count; index++)
                    {
                        buffer.Span[index] = _toRead.Dequeue();
                    }

                    return count;
                }
            }

            await _readable.WaitAsync(cancellationToken);
        }
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        lock (_toRead)
        {
            var headWritten = Encoding.Latin1.GetString([.. Written]).Contains("\r\n\r\n", StringComparison.Ordinal);
            Written.AddRange(buffer.ToArray());
            if (headWritten)
            {
                foreach (var written in buffer.ToArray())
                {
                    _toRead.Enqueue(written);
                }

                _readable.Release();
            }
        }

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
