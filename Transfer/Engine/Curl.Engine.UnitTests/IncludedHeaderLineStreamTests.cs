using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7533: the body output is told which writes are <c>-i</c> header lines, whose failure curl 8.24.0's header
/// callback ignores, and is told so only for the schemes whose lines that callback writes.
/// </summary>
[TestClass]
public sealed class IncludedHeaderLineStreamTests
{
    private readonly MarkRecordingStream output = new();

    [TestMethod]
    public async Task Writes_AreMarkedAsHeaderLinesAndOnlyThey()
    {
        using IncludedHeaderLineStream stream = new(output);

        await stream.WriteAsync("ab"u8.ToArray());
        await output.WriteAsync("c"u8.ToArray());
        await stream.WriteAsync("_d_"u8.ToArray(), 1, 1, CancellationToken.None);
        stream.Write("_e_"u8.ToArray(), 1, 1);
        output.Write("f"u8.ToArray(), 0, 1);
        stream.Flush();

        Assert.AreEqual("abcdef", System.Text.Encoding.ASCII.GetString(output.ToArray()));
        CollectionAssert.AreEqual(new[] { true, false, true, true, false }, output.Marked);
        Assert.IsFalse(IncludedHeaderLineStream.IsWriting);
    }

    [TestMethod]
    public async Task Write_OutputThatCannotBeOpened_Throws()
    {
        using IncludedHeaderLineStream stream = new(output);
        output.Fails = true;

        await Assert.ThrowsExactlyAsync<IOException>(async () => await stream.WriteAsync("ab"u8.ToArray()));
        Assert.ThrowsExactly<IOException>(() => stream.Write("ab"u8.ToArray(), 0, 2));

        Assert.IsFalse(IncludedHeaderLineStream.IsWriting);
    }

    [TestMethod]
    public void OtherMembers_AreThoseOfAWriteOnlyStream()
    {
        using IncludedHeaderLineStream stream = new(output);

        Assert.IsFalse(stream.CanRead);
        Assert.IsFalse(stream.CanSeek);
        Assert.IsTrue(stream.CanWrite);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Read(new byte[1], 0, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
    }

    private sealed class MarkRecordingStream : MemoryStream
    {
        public List<bool> Marked { get; } = [];

        public bool Fails { get; set; }

        public override void Write(byte[] buffer, int offset, int count)
        {
            Record();
            base.Write(buffer, offset, count);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Write(buffer.ToArray(), 0, buffer.Length);
            return ValueTask.CompletedTask;
        }

        private void Record()
        {
            Marked.Add(IncludedHeaderLineStream.IsWriting);
            if (Fails)
            {
                throw new IOException("Could not create the output file.");
            }
        }
    }
}
