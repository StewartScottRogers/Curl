namespace Curl.Tls;

/// <summary>
/// A transport whose reads can be made to give a number of bytes and then wait, as a socket's do when only part of a record has
/// arrived.
/// </summary>
internal sealed class PartlyArrivedTransport(Stream inner) : Stream
{
    private TaskCompletionSource restArrived = new();
    private int? bytesArrived;

    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>Lets the next <paramref name="count" /> bytes be read; a read past them waits.</summary>
    public void LetArrive(int count)
    {
        restArrived = new TaskCompletionSource();
        bytesArrived = count;
    }

    /// <summary>Lets everything be read again.</summary>
    public void LetTheRestArrive()
    {
        bytesArrived = null;
        restArrived.SetResult();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (bytesArrived == 0)
        {
            await restArrived.Task.WaitAsync(cancellationToken);
        }

        int read = await inner.ReadAsync(buffer[..Math.Min(buffer.Length, bytesArrived ?? buffer.Length)], cancellationToken);
        bytesArrived -= read;
        return read;
    }

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => inner.WriteAsync(buffer, cancellationToken);

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        inner.Dispose();
        base.Dispose(disposing);
    }
}
