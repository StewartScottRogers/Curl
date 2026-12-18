using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Conformance.LibTest;

/// <summary>
/// One in-memory <c>socketpair()</c> (<see cref="LibTestSocketPairs.Create"/>): libcurl's end is
/// <see cref="LibcurlEnd"/>, under the number <see cref="LibcurlSocket"/>, and the program plays the server on the
/// other end with <see cref="ServerWrite"/> and <see cref="ServerRead"/>. The bytes libcurl has written that the server
/// has not read are held to <see cref="BufferSize"/>, standing for <c>SO_SNDBUF</c> on libcurl's end and
/// <c>SO_RCVBUF</c> on the server's, so a write that does not wait takes only what fits, the same on every platform
/// with no kernel buffer to vary (BL-6866). A write that waits takes all of it, since nothing could drain the pair
/// while it waited. The server's writes are always taken whole.
/// </summary>
public sealed class LibTestSocketPair
{
    private readonly Lock gate = new();

    private readonly Queue<byte> toServer = new();

    private readonly Queue<byte> toLibcurl = new();

    private TaskCompletionSource? libcurlReadWaits;

    private bool isServerReadShutDown;

    internal LibTestSocketPair(nint libcurlSocket)
    {
        LibcurlSocket = libcurlSocket;
        LibcurlEnd = new LibcurlEndConnection(this);
    }

    /// <summary>Gets the number libcurl's end stands under: what the open-socket callback returns.</summary>
    public nint LibcurlSocket { get; }

    /// <summary>Gets libcurl's end, the connection the engine takes for <see cref="LibcurlSocket"/>.</summary>
    public IConnection LibcurlEnd { get; }

    /// <summary>
    /// Gets or sets how many bytes libcurl may have written that the server has not read, <c>setsockopt</c>'s
    /// <c>SO_SNDBUF</c> and <c>SO_RCVBUF</c>; 65536 until set.
    /// </summary>
    public int BufferSize { get; set; } = 65536;

    /// <summary><c>swrite(sock[1], ...)</c>: the server sends <paramref name="bytes"/> to libcurl, all of them.</summary>
    /// <param name="bytes">The bytes.</param>
    public void ServerWrite(ReadOnlySpan<byte> bytes)
    {
        TaskCompletionSource? waiting;
        lock (gate)
        {
            foreach (byte value in bytes)
            {
                toLibcurl.Enqueue(value);
            }

            waiting = libcurlReadWaits;
            libcurlReadWaits = null;
        }

        waiting?.TrySetResult();
    }

    /// <summary><c>sread(sock[1], ...)</c> while <c>select</c> finds it readable: the server takes every byte waiting, without waiting.</summary>
    /// <returns>The bytes libcurl wrote that the server had not read, oldest first; empty when none.</returns>
    public byte[] ServerRead()
    {
        lock (gate)
        {
            byte[] waiting = [.. toServer];
            toServer.Clear();
            return waiting;
        }
    }

    /// <summary><c>shutdown(sock[1], SHUT_RD)</c>: from now on every write on libcurl's end fails.</summary>
    public void ShutDownServerReading()
    {
        lock (gate)
        {
            isServerReadShutDown = true;
        }
    }

    private async ValueTask<int> LibcurlReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task waited;
            lock (gate)
            {
                if (toLibcurl.Count > 0)
                {
                    int count = Math.Min(buffer.Length, toLibcurl.Count);
                    for (int index = 0; index < count; index++)
                    {
                        buffer.Span[index] = toLibcurl.Dequeue();
                    }

                    return count;
                }

                libcurlReadWaits ??= new TaskCompletionSource();
                waited = libcurlReadWaits.Task;
            }

            await waited.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private int LibcurlWrite(ReadOnlySpan<byte> bytes, bool waits)
    {
        lock (gate)
        {
            if (isServerReadShutDown)
            {
                throw new IOException("The server end shut down reading (EPIPE).");
            }

            int taken = waits ? bytes.Length : Math.Clamp(BufferSize - toServer.Count, 0, bytes.Length);
            foreach (byte value in bytes[..taken])
            {
                toServer.Enqueue(value);
            }

            return taken;
        }
    }

    /// <summary>libcurl's end of the pair.</summary>
    private sealed class LibcurlEndConnection(LibTestSocketPair pair) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            pair.LibcurlReadAsync(buffer, cancellationToken);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            _ = pair.LibcurlWrite(buffer.Span, waits: true);
            return ValueTask.CompletedTask;
        }

        public ValueTask<int> WriteWithoutBlockingAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            ValueTask.FromResult(pair.LibcurlWrite(buffer.Span, waits: false));

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
