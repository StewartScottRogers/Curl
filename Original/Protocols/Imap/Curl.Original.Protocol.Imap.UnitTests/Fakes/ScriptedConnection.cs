using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap.Fakes;

/// <summary>
/// An <see cref="IConnection" /> that plays one side of an IMAP server from a script:
/// each element of <paramref name="reads" /> is returned by one read, in order, and once
/// the script is exhausted every read returns zero, which is the server closing - or
/// throws an <see cref="IOException" /> when <see cref="FailReadsWhenExhausted" /> is set.
/// Every byte written is recorded in <see cref="Sent" />.
/// </summary>
/// <param name="reads">What the server sends, one non-empty read at a time.</param>
public sealed class ScriptedConnection(params byte[][] reads) : IConnection
{
    private readonly List<byte> sent = [];

    private int nextRead;

    private int writes;

    /// <summary>
    /// Gets or sets how many writes succeed before every later one throws an
    /// <see cref="IOException" />; <see cref="int.MaxValue" />, the default, for no limit.
    /// </summary>
    public int WritesBeforeFailure { get; set; } = int.MaxValue;

    /// <summary>
    /// Gets or sets the exception a write past <see cref="WritesBeforeFailure" /> throws;
    /// an <see cref="IOException" />, the default, as a reset connection does.
    /// </summary>
    public Exception WriteFailure { get; set; } = new IOException("The connection was reset.");

    /// <summary>
    /// Gets or sets a value indicating whether a read past the script throws an
    /// <see cref="IOException" /> instead of returning zero.
    /// </summary>
    public bool FailReadsWhenExhausted { get; set; }

    /// <summary>Gets or sets a value indicating whether a read past the script waits until it is cancelled, as a server that stopped answering does.</summary>
    public bool HangsWhenExhausted { get; set; }

    /// <summary>
    /// Gets or sets what runs when a read starts to wait under <see cref="HangsWhenExhausted" />, every scripted
    /// reply used up: a test passes its time limit there, so the limit never passes earlier on a busy computer.
    /// </summary>
    public Action? WhenItHangs { get; set; }

    /// <summary>Gets or sets the exception a read past the script throws when <see cref="FailReadsWhenExhausted" /> is set.</summary>
    public IOException ReadFailure { get; set; } = new("The connection was reset.");

    /// <summary>
    /// Gets or sets a value indicating whether the server still looks open once the script is
    /// exhausted; by default the connection reports <see cref="IConnection.HasPeerClosed" />
    /// then, as a socket whose server hung up after its last byte does.
    /// </summary>
    public bool PeerStaysOpen { get; set; }

    /// <inheritdoc />
    public bool HasPeerClosed => !PeerStaysOpen && nextRead == reads.Length;

    /// <inheritdoc />
    public bool IsSecure => false;

    /// <inheritdoc />
    public EndPoint? RemoteEndPoint => null;

    /// <summary>Gets a value indicating whether the connection has been disposed.</summary>
    public bool IsDisposed { get; private set; }

    /// <summary>Gets every byte written so far, in order.</summary>
    public byte[] Sent => [.. sent];

    /// <inheritdoc />
    public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
    {
        if (nextRead == reads.Length)
        {
            if (HangsWhenExhausted)
            {
                WhenItHangs?.Invoke();
                return WaitUntilCancelledAsync(cancellationToken);
            }

            return FailReadsWhenExhausted
                ? ValueTask.FromException<int>(ReadFailure)
                : ValueTask.FromResult(0);
        }

        byte[] read = reads[nextRead];
        int count = Math.Min(read.Length, buffer.Length);
        read.AsSpan(0, count).CopyTo(buffer.Span);
        if (count == read.Length)
        {
            nextRead++;
        }
        else
        {
            reads[nextRead] = read[count..];
        }

        return ValueTask.FromResult(count);
    }

    /// <inheritdoc />
    public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
    {
        if (writes++ >= WritesBeforeFailure)
        {
            return ValueTask.FromException(WriteFailure);
        }

        sent.AddRange(buffer.Span);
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

    private static async ValueTask<int> WaitUntilCancelledAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        return 0;
    }
}
