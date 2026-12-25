using System.Net.Sockets;
using Curl.Http2;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Presents an <see cref="IConnection" /> as the <see cref="Stream" /> the HTTP/2 frame layer
/// reads and writes, reading ahead into a buffer so that several streams of one
/// <see cref="Http2Session" /> can wait for the connection's next frame
/// (<see cref="ReadTowardsNextFrameAsync" />) without taking its bytes, and only the one that
/// then holds the session's frame lock reads it (BL-717). A frame is read only once it is
/// buffered whole, so a wait cancelled part way through one loses none of it (BL-5976). Writes
/// go out whole and in the order they were made, and none is waited for here: whoever wants to know that one is
/// out waits for <see cref="LastWrite" />. Flushes pass straight through. Only the
/// asynchronous members work; the synchronous ones throw <see cref="NotSupportedException" />.
/// </summary>
/// <remarks>
/// One read of the connection is in flight at a time, shared by every waiter. It is not
/// cancelled when a waiter gives up, since other streams may still want its bytes; closing the
/// connection ends it. A write is not cancelled either when its caller gives up: the rest of it
/// still goes out before the next write, as curl keeps what the socket did not take in a send
/// queue, so no stream's frame lands inside another's unfinished one (BL-7234, ADR-1824). As the frame layer
/// never waits for a write, what the peer sends is read on while it takes nothing (BL-7362, ADR-1950).
/// </remarks>
/// <param name="connection">The connection; the stream does not dispose it.</param>
internal sealed class ReadAheadConnectionStream(IConnection connection) : Stream
{
    /// <summary>The most bytes buffered: one frame of the largest size this client accepts.</summary>
    internal const int BufferSize = Http2FrameCodec.HeaderLength + Http2FrameCodec.DefaultMaximumFrameSize;

    private readonly byte[] buffer = new byte[BufferSize];

    private readonly Lock gate = new();

    private int start;

    private int end;

    private bool isEnded;

    private TaskCompletionSource? filling;

    private readonly Lock writeGate = new();

    // Without a timer it holds nothing to dispose.
    private readonly CancellationTokenSource writesStopped = new();

    private Task lastWrite = Task.CompletedTask;

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// Gets a value indicating whether a read returns at once: bytes are buffered, or the
    /// connection has ended.
    /// </summary>
    public bool HasBytesOrEnded
    {
        get
        {
            lock (gate)
            {
                return start < end || isEnded;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a frame can be read without waiting: the next one is
    /// buffered whole - or its header alone when it is longer than the client accepts, which the
    /// frame layer refuses from the header - or the connection has ended.
    /// </summary>
    public bool HasFrameOrEnded
    {
        get
        {
            lock (gate)
            {
                return end - start >= BytesOfNextFrame() || isEnded;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a caller gave up waiting for a write, because the peer was
    /// not taking what was sent.
    /// </summary>
    public bool IsWriteGivenUp { get; private set; }

    /// <summary>Gets a value indicating whether a write has not all gone out yet, so another would wait behind it.</summary>
    public bool IsWriteUnfinished
    {
        get
        {
            lock (writeGate)
            {
                return !lastWrite.IsCompleted;
            }
        }
    }

    /// <summary>Gets the latest write, which completes once it and every write before it are out, or fails as the connection failed it.</summary>
    public Task LastWrite
    {
        get
        {
            lock (writeGate)
            {
                return lastWrite;
            }
        }
    }

    /// <summary>Gets a value indicating whether the next frame is buffered whole, so a frame can be read without waiting and without the connection having ended.</summary>
    public bool HasFrame
    {
        get
        {
            lock (gate)
            {
                return end - start >= BytesOfNextFrame();
            }
        }
    }

    /// <summary>
    /// Waits until a read would return at once (<see cref="HasBytesOrEnded" />), reading the
    /// connection when nobody is already reading it; the bytes stay buffered for whoever reads.
    /// </summary>
    /// <param name="cancellationToken">Ends this wait, not the read of the connection.</param>
    /// <returns>A task that completes when bytes are buffered or the connection has ended.</returns>
    /// <exception cref="IOException">The read of the connection failed.</exception>
    public Task WaitForBytesAsync(CancellationToken cancellationToken) => ReadUnlessBufferedAsync(static () => 1, cancellationToken);

    /// <summary>
    /// Waits for one read of the connection to add to the buffer, starting it when nobody is
    /// already reading, unless a frame can be read already (<see cref="HasFrameOrEnded" />).
    /// A frame that arrives in several pieces takes several calls.
    /// </summary>
    /// <param name="cancellationToken">Ends this wait, not the read of the connection.</param>
    /// <returns>A task that completes when the read has, or at once when none is needed.</returns>
    /// <exception cref="IOException">The read of the connection failed.</exception>
    public Task ReadTowardsNextFrameAsync(CancellationToken cancellationToken) => ReadUnlessBufferedAsync(BytesOfNextFrame, cancellationToken);

    /// <inheritdoc />
    public override async ValueTask<int> ReadAsync(Memory<byte> destination, CancellationToken cancellationToken = default)
    {
        await WaitForBytesAsync(cancellationToken).ConfigureAwait(false);
        lock (gate)
        {
            int count = Math.Min(end - start, destination.Length);
            buffer.AsSpan(start, count).CopyTo(destination.Span);
            start += count;
            return count;
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Returns once <paramref name="source" /> is in line behind the writes before it, without waiting for the peer to
    /// take it, so <paramref name="source" /> must stay unchanged until the bytes are out. Throws only the failure of a
    /// write the connection refuses at once.
    /// </remarks>
    public override ValueTask WriteAsync(ReadOnlyMemory<byte> source, CancellationToken cancellationToken = default)
    {
        lock (writeGate)
        {
            lastWrite = WriteAfterAsync(lastWrite, source);
            IsWriteGivenUp |= lastWrite.IsCanceled;
            return lastWrite.IsCompleted ? new ValueTask(lastWrite) : ValueTask.CompletedTask;
        }
    }

    /// <summary>Waits until <paramref name="write" />, a <see cref="LastWrite" />, is out.</summary>
    /// <param name="write">The write.</param>
    /// <param name="cancellationToken">Ends the wait, not the write (<see cref="IsWriteGivenUp" />).</param>
    /// <returns>A task that completes when the write has.</returns>
    /// <exception cref="IOException">The connection failed the write.</exception>
    public async Task WaitForWriteAsync(Task write, CancellationToken cancellationToken)
    {
        try
        {
            await write.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            IsWriteGivenUp = true;
            throw;
        }
    }

    /// <summary>Stops a write that has not all gone out, and every later one, for a connection about to close.</summary>
    /// <returns>Whether there was one: nothing can follow it on the connection.</returns>
    public bool StopUnfinishedWrite()
    {
        bool isUnfinished = IsWriteUnfinished;
        if (isUnfinished)
        {
            writesStopped.Cancel();
        }

        return isUnfinished;
    }

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) =>
        connection.FlushAsync(cancellationToken).AsTask();

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Flush() => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    // The earlier write's failure is its own caller's; this one meets the same connection and fails for itself.
    private async Task WriteAfterAsync(Task earlier, ReadOnlyMemory<byte> source)
    {
        await earlier.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        writesStopped.Token.ThrowIfCancellationRequested();
        await connection.WriteAsync(source, writesStopped.Token).ConfigureAwait(false);
    }

    // Called holding the gate: the next frame's length, or its header's while that is not all
    // buffered or when the frame is too long to accept.
    private int BytesOfNextFrame()
    {
        if (end - start < Http2FrameCodec.HeaderLength)
        {
            return Http2FrameCodec.HeaderLength;
        }

        int payloadLength = (buffer[start] << 16) | (buffer[start + 1] << 8) | buffer[start + 2];
        return payloadLength > Http2FrameCodec.DefaultMaximumFrameSize ? Http2FrameCodec.HeaderLength : Http2FrameCodec.HeaderLength + payloadLength;
    }

    // Waits for the read in flight, or one started here, unless the buffer holds the bytes asked
    // for or the connection has ended. A read starts with the buffered bytes moved to the front,
    // so there is room for the rest of the largest frame behind them.
    private Task ReadUnlessBufferedAsync(Func<int> bytesNeeded, CancellationToken cancellationToken)
    {
        TaskCompletionSource? started = null;
        TaskCompletionSource fill;
        lock (gate)
        {
            if (end - start >= bytesNeeded() || isEnded)
            {
                return Task.CompletedTask;
            }

            if (filling is null)
            {
                filling = started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                buffer.AsSpan(start, end - start).CopyTo(buffer);
                end -= start;
                start = 0;
            }

            fill = filling;
        }

        if (started is not null)
        {
            _ = FillAsync(started);
        }

        return WaitForFillAsync(fill, cancellationToken);
    }

    // A read that fails when its last waiter has just given up keeps its failure for the next one: the connection may not
    // tell of a reset twice.
    private async Task WaitForFillAsync(TaskCompletionSource fill, CancellationToken cancellationToken)
    {
        try
        {
            await fill.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (fill.Task.Exception?.InnerException == exception)
        {
            _ = Interlocked.CompareExchange(ref filling, null, fill);
            throw;
        }
    }

    /// <summary>
    /// Reads the connection, failing with the reset the last write found when the read finds only an end: Linux tells one
    /// call of a peer's reset, and a write held up at that moment is often the one (measured, BL-7362 Notes).
    /// </summary>
    private async ValueTask<int> ReadOrThrowResetFoundByWriteAsync(Memory<byte> destination)
    {
        int read;
        try
        {
            read = await connection.ReadAsync(destination, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException) when (ResetFoundByWrite is not null)
        {
            read = 0;
        }

        return read == 0 && ResetFoundByWrite is { } reset ? throw new IOException(reset.Message, reset.InnerException) : read;
    }

    private IOException? ResetFoundByWrite =>
        LastWrite.Exception?.InnerException is IOException { InnerException: SocketException { SocketErrorCode: SocketError.ConnectionReset } } reset ? reset : null;

    private async Task FillAsync(TaskCompletionSource started)
    {
        try
        {
            int read = await ReadOrThrowResetFoundByWriteAsync(buffer.AsMemory(end)).ConfigureAwait(false);
            lock (gate)
            {
                end += read;
                isEnded = read == 0;
                filling = null;
            }

            started.SetResult();
        }
        catch (Exception exception)
        {
            started.SetException(exception);
        }
    }
}
