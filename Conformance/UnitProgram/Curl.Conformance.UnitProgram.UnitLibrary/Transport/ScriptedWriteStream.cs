namespace Curl.Conformance.UnitProgram.Transport;

/// <summary>
/// A stream that passes everything through to <paramref name="inner" /> until <see cref="Recording" /> is set, and then
/// records each byte written and writes as scripted: held back for a number of turns, split in two, never completing, or
/// failing. It is the transport a TLS stream's <c>close_notify</c> goes down in the port of <c>unit4782</c>.
/// </summary>
/// <param name="inner">The stream underneath, which the scripted writes finally go to.</param>
public sealed class ScriptedWriteStream(Stream inner) : Stream
{
    private readonly List<byte> recorded = [];

    /// <summary>Gets or sets a value indicating whether writes are recorded and follow the script, rather than passing straight through.</summary>
    public bool Recording { get; set; }

    /// <summary>Gets or sets how many turns a recorded write is held back before it goes on.</summary>
    public int TurnsToHoldWrites { get; set; }

    /// <summary>Gets or sets a value indicating whether the first recorded write goes down as one byte, then the rest.</summary>
    public bool SplitsFirstWrite { get; set; }

    /// <summary>Gets or sets a value indicating whether a recorded write waits for its cancellation, as one into a full send buffer does.</summary>
    public bool NeverCompletesWrites { get; set; }

    /// <summary>Gets or sets a value indicating whether a recorded write fails with an <see cref="IOException" />.</summary>
    public bool FailsWrites { get; set; }

    /// <summary>Gets the bytes written while <see cref="Recording" /> was set and the write was not failed or held for good.</summary>
    public byte[] Recorded => [.. recorded];

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanWrite => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
        inner.ReadAsync(buffer, cancellationToken);

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!Recording)
        {
            await inner.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);
            return;
        }

        await HoldBackAsync(cancellationToken).ConfigureAwait(false);
        int firstPiece = SplitsFirstWrite && buffer.Length > 1 ? 1 : buffer.Length;
        SplitsFirstWrite = false;
        await WriteRecordedAsync(buffer[..firstPiece], cancellationToken).ConfigureAwait(false);
        await WriteRecordedAsync(buffer[firstPiece..], cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

    /// <inheritdoc />
    public override void Flush() => throw new NotSupportedException();

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private async ValueTask HoldBackAsync(CancellationToken cancellationToken)
    {
        if (FailsWrites)
        {
            throw new IOException("The scripted transport failed the write.");
        }

        await (NeverCompletesWrites ? WaitForCancellationAsync(cancellationToken) : Task.CompletedTask).ConfigureAwait(false);

        for (; TurnsToHoldWrites > 0; TurnsToHoldWrites--)
        {
            await Task.Yield();
        }
    }

    private static Task WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        TaskCompletionSource never = new(TaskCreationOptions.RunContinuationsAsynchronously);
        cancellationToken.Register(static state => ((TaskCompletionSource)state!).TrySetCanceled(), never);
        return never.Task;
    }

    private async ValueTask WriteRecordedAsync(ReadOnlyMemory<byte> piece, CancellationToken cancellationToken)
    {
        recorded.AddRange(piece.ToArray());
        await inner.WriteAsync(piece, cancellationToken).ConfigureAwait(false);
        await inner.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
