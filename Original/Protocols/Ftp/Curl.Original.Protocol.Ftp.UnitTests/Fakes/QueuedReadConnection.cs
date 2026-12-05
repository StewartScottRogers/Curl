using System.Net;
using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp.Fakes;

/// <summary>
/// A control connection whose reads are served as a socket serves them: a read takes the next
/// delivered bytes, or waits behind every read already waiting until <see cref="Deliver" />
/// hands it some. It accepts being held for the connection cache.
/// </summary>
/// <param name="replies">The replies the server has sent before anything is read, one read each.</param>
public sealed class QueuedReadConnection(params string[] replies) : IConnection
{
    private readonly Queue<byte[]> delivered = new(replies.Select(Encoding.Latin1.GetBytes));

    private readonly Queue<(Memory<byte> Buffer, TaskCompletionSource<int> Completion)> waiting = new();

    private readonly List<byte> sent = [];

    /// <summary>Gets everything the client wrote, in order.</summary>
    public string Sent => Encoding.Latin1.GetString([.. sent]);

    /// <summary>Gets the session the client had this connection hold.</summary>
    public IConnectionSession? Session { get; private set; }

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <inheritdoc />
    public EndPoint? LocalEndPoint => new IPEndPoint(IPAddress.Loopback, 51000);

    /// <summary>Sends <paramref name="reply" /> from the server: the read waiting longest takes it.</summary>
    /// <param name="reply">The bytes, as Latin-1 text.</param>
    public void Deliver(string reply)
    {
        byte[] bytes = Encoding.Latin1.GetBytes(reply);
        while (waiting.TryDequeue(out (Memory<byte> Buffer, TaskCompletionSource<int> Completion) read))
        {
            // A cancelled read takes nothing.
            if (read.Completion.Task.IsCompleted)
            {
                continue;
            }

            bytes.CopyTo(read.Buffer);
            read.Completion.SetResult(bytes.Length);
            return;
        }

        delivered.Enqueue(bytes);
    }

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (delivered.TryDequeue(out byte[]? bytes))
        {
            bytes.CopyTo(buffer);
            return ValueTask.FromResult(bytes.Length);
        }

        TaskCompletionSource<int> completion = new();
        cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
        waiting.Enqueue((buffer, completion));
        return new ValueTask<int>(completion.Task);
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
    public bool TryHoldSession(IConnectionSession session)
    {
        Session = session;
        return true;
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
