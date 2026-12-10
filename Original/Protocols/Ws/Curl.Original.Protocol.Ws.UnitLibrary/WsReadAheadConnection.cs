using System.Collections.Concurrent;
using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// The upgraded connection as <see cref="WsFrameReceiver" /> reads it: between <see cref="StartReadingAhead" /> and
/// <see cref="StopReadingAhead" />, while the <c>-T</c> upload goes out, it keeps reading what the server sends and
/// holds each read, as curl reads the socket while it sends. A server that echoes the upload then never stops reading
/// because its own sends are blocked on a full socket buffer, which left both sides waiting (BL-6621, STD-422).
/// <see cref="ReadAsync" /> gives the held reads first, in order and split as they came, then reads the connection
/// again; the server's close found ahead is held as a read of zero. Writes go straight to the
/// connection, so the upload and every pong go out at once.
/// </summary>
/// <remarks>
/// The reads are held in memory until the upload ends, so the frames they carry are decoded, written to the output
/// and traced after the upload, in the order the transfer wrote them before. A read ahead that fails or is cancelled
/// fails the read that reaches it, after the reads held before it.
/// </remarks>
/// <param name="connection">The upgraded connection; its owner disposes of it, not this wrapper.</param>
internal sealed class WsReadAheadConnection(IConnection connection) : IConnection
{
    private readonly ConcurrentQueue<ReadOnlyMemory<byte>> heldReads = new();

    private ReadOnlyMemory<byte> currentRead;

    private volatile bool readsAhead;

    private Task readingAhead = Task.CompletedTask;

    /// <inheritdoc />
    public bool IsSecure => connection.IsSecure;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => connection.RemoteEndPoint;

    /// <summary>Starts reading the connection ahead, holding each read until <see cref="ReadAsync" /> asks for it.</summary>
    /// <param name="cancellationToken">Cancels the reads ahead.</param>
    public void StartReadingAhead(CancellationToken cancellationToken)
    {
        readsAhead = true;
        readingAhead = ReadAheadAsync(cancellationToken);
    }

    /// <summary>Stops reading ahead once the read in progress completes; that read is held like the others.</summary>
    public void StopReadingAhead() => readsAhead = false;

    /// <summary>
    /// Waits for the read ahead in progress to end, which it does at once when the connection has failed, and gives the
    /// failure it ended with.
    /// </summary>
    /// <returns>The read failure, or <see langword="null" /> when the read ahead did not end in an <see cref="IOException" />.</returns>
    public async ValueTask<IOException?> ReadAheadFailedAsync()
    {
        await readingAhead.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return readingAhead.Exception?.InnerException as IOException;
    }

    /// <inheritdoc />
    public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (currentRead.IsEmpty && !await TakeHeldReadAsync().ConfigureAwait(false))
        {
            return await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }

        int length = Math.Min(currentRead.Length, buffer.Length);
        currentRead[..length].CopyTo(buffer);
        currentRead = currentRead[length..];
        return length;
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
        connection.WriteAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public ValueTask FlushAsync(CancellationToken cancellationToken) => connection.FlushAsync(cancellationToken);

    /// <summary>Does nothing: the connection's owner disposes of it.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// Takes the next held read as the current one, waiting for the read ahead in progress to end when none is held;
    /// a read ahead that failed throws its failure once no read is held.
    /// </summary>
    /// <returns><see langword="true" /> when a held read was taken.</returns>
    private async ValueTask<bool> TakeHeldReadAsync()
    {
        if (heldReads.TryDequeue(out currentRead))
        {
            return true;
        }

        await readingAhead.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (heldReads.TryDequeue(out currentRead))
        {
            return true;
        }

        await readingAhead.ConfigureAwait(false);
        return false;
    }

    /// <summary>Reads the connection and holds each read, until reading ahead stops or the server closes.</summary>
    private async Task ReadAheadAsync(CancellationToken cancellationToken)
    {
        int read;
        do
        {
            byte[] buffer = new byte[WsFrameReceiver.ReadBufferSize];
            read = await connection.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            heldReads.Enqueue(buffer.AsMemory(0, read));
        }
        while (readsAhead && read > 0);
    }
}
