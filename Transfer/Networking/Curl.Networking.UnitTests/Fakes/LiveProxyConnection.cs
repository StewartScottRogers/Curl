using System.Net;
using System.Threading.Channels;

using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Networking.Fakes;

/// <summary>
/// The connection to an HTTP/2 proxy that a test plays while the tunnel over it is in use: reads wait until the test sends
/// something, and writes wait while the test holds them. Like <see cref="System.Net.Security.SslStream" />, it refuses a
/// read while another is pending, and a write while another is.
/// </summary>
internal sealed class LiveProxyConnection : IConnection
{
    private readonly Channel<ReadOnlyMemory<byte>> _incoming = Channel.CreateUnbounded<ReadOnlyMemory<byte>>();
    private readonly List<byte> _written = [];
    private ReadOnlyMemory<byte> _unread;
    private TaskCompletionSource _writesAllowed = CompletedSource();
    private int _pendingReads;
    private int _pendingWrites;

    /// <summary>Gets a value indicating whether the connection was disposed, and nothing was using it then.</summary>
    public bool IsDisposedWhileIdle { get; private set; }

    /// <summary>Gets what a write throws, or <see langword="null" /> to accept it.</summary>
    public IOException? ExceptionOnWrite { get; set; }

    /// <inheritdoc />
    public bool IsSecure => true;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint { get; } = new IPEndPoint(IPAddress.Loopback, 3128);

    /// <summary>Sends <paramref name="frames" /> from the proxy.</summary>
    public void Send(params Http2Frame[] frames) => SendBytes((byte[])[.. frames.SelectMany(Http2FrameCodec.Serialize)]);

    /// <summary>Sends <paramref name="bytes" /> from the proxy.</summary>
    public void SendBytes(ReadOnlyMemory<byte> bytes) => Assert.IsTrue(_incoming.Writer.TryWrite(bytes));

    /// <summary>Ends what the proxy sends: with <paramref name="failure" />, or by closing.</summary>
    public void End(IOException? failure = null) => _incoming.Writer.Complete(failure);

    /// <summary>Makes writes wait, as when the proxy no longer reads.</summary>
    public void HoldWrites() => _writesAllowed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Lets writes through again.</summary>
    public void ReleaseWrites() => _writesAllowed.SetResult();

    /// <summary>Reads the frames written after the connection preface.</summary>
    public async Task<List<Http2Frame>> WrittenFramesAsync()
    {
        List<byte> written;
        lock (_written)
        {
            written = [.. _written];
        }

        return await TcpConnectorTests.ReadClientFramesAsync(written);
    }

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _pendingReads) > 1)
        {
            throw new NotSupportedException("This method may not be called when another read operation is pending.");
        }

        try
        {
            while (_unread.IsEmpty)
            {
                if (!await _incoming.Reader.WaitToReadAsync(cancellationToken))
                {
                    return 0;
                }

                _unread = await _incoming.Reader.ReadAsync(cancellationToken);
            }

            var count = Math.Min(buffer.Length, _unread.Length);
            _unread[..count].CopyTo(buffer);
            _unread = _unread[count..];
            return count;
        }
        finally
        {
            Interlocked.Decrement(ref _pendingReads);
        }
    }

    /// <inheritdoc />
    public async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _pendingWrites) > 1)
        {
            throw new NotSupportedException("This method may not be called when another write operation is pending.");
        }

        try
        {
            await _writesAllowed.Task.WaitAsync(cancellationToken);
            if (ExceptionOnWrite is not null)
            {
                throw ExceptionOnWrite;
            }

            lock (_written)
            {
                _written.AddRange(buffer.Span);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _pendingWrites);
        }
    }

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        IsDisposedWhileIdle = Volatile.Read(ref _pendingReads) == 0 && Volatile.Read(ref _pendingWrites) == 0;
        return ValueTask.CompletedTask;
    }

    private static TaskCompletionSource CompletedSource()
    {
        var source = new TaskCompletionSource();
        source.SetResult();
        return source;
    }
}
