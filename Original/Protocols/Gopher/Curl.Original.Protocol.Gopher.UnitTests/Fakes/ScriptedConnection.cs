using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher.Fakes;

/// <summary>
/// An <see cref="IConnection" /> that hands out scripted reads, one chunk per
/// <see cref="ReadAsync" />, then reports the peer closed; and records every byte written.
/// </summary>
/// <param name="reads">
/// The chunks the peer sends, in order. A <see langword="null" /> chunk makes that read
/// throw an <see cref="IOException" />, as a reset connection does.
/// </param>
public sealed class ScriptedConnection(params byte[]?[] reads) : IConnection
{
    private readonly Queue<byte[]?> pendingReads = new(reads);

    private readonly MemoryStream written = new();

    private int writeCount;

    /// <summary>
    /// Gets or sets a value indicating whether every write throws an <see cref="IOException" />.
    /// </summary>
    public bool FailWrites { get; set; }

    /// <summary>
    /// Gets or sets the zero-based number of the write that throws
    /// <see cref="WriteFailure" />, such as 0 for the request;
    /// <see langword="null" /> for none.
    /// </summary>
    public int? FailingWriteNumber { get; set; }

    /// <summary>
    /// Gets or sets the exception a failing write throws; <see langword="null" /> for a
    /// plain <see cref="IOException" />.
    /// </summary>
    public IOException? WriteFailure { get; set; }

    /// <summary>
    /// Gets or sets the exception a <see langword="null" /> chunk's read throws, such as a
    /// <see cref="MissingCloseNotifyException" />; <see langword="null" /> for a plain
    /// <see cref="IOException" />.
    /// </summary>
    public IOException? ReadFailure { get; set; }

    /// <summary>
    /// Gets a value indicating whether the handler disposed the connection.
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <summary>
    /// Gets every byte written to the connection, in order.
    /// </summary>
    public byte[] Written => written.ToArray();

    /// <summary>
    /// Gets the number of writes the connection accepted.
    /// </summary>
    public int WriteCount => writeCount;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>
    /// Gets the number of reads the handler made.
    /// </summary>
    public int ReadCount { get; private set; }

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReadCount++;
        if (!pendingReads.TryDequeue(out byte[]? chunk))
        {
            return ValueTask.FromResult(0);
        }

        if (chunk is null)
        {
            throw ReadFailure ?? new IOException("The scripted peer reset the connection.");
        }

        chunk.CopyTo(buffer);
        return ValueTask.FromResult(chunk.Length);
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (FailWrites || writeCount++ == FailingWriteNumber)
        {
            throw WriteFailure ?? new IOException("The scripted peer refused the write.");
        }

        written.Write(buffer.Span);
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
