namespace Curl.Core.Multipart;

[TestClass]
public sealed class FillingPipeReadStreamTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task Read_PipeDeliveringInPieces_FillsTheBufferThenReportsTheEnd(bool asynchronously)
    {
        TwoByteStream pipe = new("hello"u8.ToArray());
        using FillingPipeReadStream stream = new(pipe);
        byte[] buffer = new byte[4];

        int first = asynchronously
            ? await stream.ReadAsync(buffer.AsMemory(), TestContext.CancellationToken)
            : stream.Read(buffer.AsSpan());

        Assert.AreEqual(4, first);
        Assert.IsFalse(stream.IsAtItsEnd);
        int second = asynchronously
            ? await stream.ReadAsync(buffer, 0, buffer.Length, TestContext.CancellationToken)
            : stream.Read(buffer, 0, buffer.Length);
        Assert.AreEqual(1, second);
        Assert.IsTrue(stream.IsAtItsEnd);
    }

    [TestMethod]
    public void Stream_IsReadOnlyAndForwardOnly_AndDisposesThePipe()
    {
        TwoByteStream pipe = new([]);
        FillingPipeReadStream stream = new(pipe);

        Assert.IsTrue(stream.CanRead);
        Assert.IsFalse(stream.CanSeek);
        Assert.IsFalse(stream.CanWrite);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Write([], 0, 0));
        stream.Flush();
        stream.Dispose();
        Assert.IsFalse(pipe.CanRead);
    }

    /// <summary>A stream that gives at most two bytes a read, as a pipe gives what has arrived.</summary>
    private sealed class TwoByteStream(byte[] content) : MemoryStream(content)
    {
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 2)]);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(Read(buffer.Span));
    }
}
