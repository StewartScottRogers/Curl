using Curl.Conformance.UnitProgram.Transport;

namespace Curl.Conformance.UnitProgram.UnitTests.Transport;

[TestClass]
public sealed class ScriptedWriteStreamTests
{
    [TestMethod]
    public async Task WriteAsync_NotRecording_PassesThroughAndRecordsNothing()
    {
        using MemoryStream inner = new();
        ScriptedWriteStream stream = new(inner);

        await stream.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, inner.ToArray());
        Assert.IsEmpty(stream.Recorded);
    }

    [TestMethod]
    public async Task WriteAsync_RecordingWithHeldTurnsAndASplit_WritesTheWholeBufferInTwoPieces()
    {
        using MemoryStream inner = new();
        ScriptedWriteStream stream = new(inner) { Recording = true, TurnsToHoldWrites = 2, SplitsFirstWrite = true };

        await stream.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);
        await stream.WriteAsync(new byte[] { 4 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, inner.ToArray());
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4 }, stream.Recorded);
        Assert.AreEqual(0, stream.TurnsToHoldWrites);
        Assert.IsFalse(stream.SplitsFirstWrite);
    }

    [TestMethod]
    public async Task WriteAsync_SplitAskedForAOneByteBuffer_WritesItWhole()
    {
        using MemoryStream inner = new();
        ScriptedWriteStream stream = new(inner) { Recording = true, SplitsFirstWrite = true };

        await stream.WriteAsync(new byte[] { 7 }, CancellationToken.None);

        CollectionAssert.AreEqual(new byte[] { 7 }, inner.ToArray());
        Assert.IsFalse(stream.SplitsFirstWrite);
    }

    [TestMethod]
    public async Task WriteAsync_RecordingAndFailing_ThrowsAnIoExceptionAndWritesNothing()
    {
        using MemoryStream inner = new();
        ScriptedWriteStream stream = new(inner) { Recording = true, FailsWrites = true };

        await Assert.ThrowsExactlyAsync<IOException>(async () => await stream.WriteAsync(new byte[] { 1 }, CancellationToken.None));

        Assert.AreEqual(0, inner.Length);
    }

    [TestMethod]
    public async Task WriteAsync_RecordingAndNeverCompleting_WaitsForItsCancellation()
    {
        using MemoryStream inner = new();
        ScriptedWriteStream stream = new(inner) { Recording = true, NeverCompletesWrites = true };
        using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(async () => await stream.WriteAsync(new byte[] { 1 }, cancellation.Token));

        Assert.AreEqual(0, inner.Length);
    }

    [TestMethod]
    public async Task ReadAsync_AndFlushAsync_GoToTheInnerStream()
    {
        using MemoryStream inner = new([9, 8]);
        ScriptedWriteStream stream = new(inner);
        byte[] buffer = new byte[2];

        int read = await stream.ReadAsync(buffer, CancellationToken.None);
        await stream.FlushAsync(CancellationToken.None);

        Assert.AreEqual(2, read);
        CollectionAssert.AreEqual(new byte[] { 9, 8 }, buffer);
        Assert.IsTrue(stream.CanRead);
        Assert.IsTrue(stream.CanWrite);
        Assert.IsFalse(stream.CanSeek);
    }

    [TestMethod]
    public void SynchronousAndSeekingMembers_AreNotSupported()
    {
        ScriptedWriteStream stream = new(Stream.Null);

        Assert.ThrowsExactly<NotSupportedException>(() => stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 1);
        Assert.ThrowsExactly<NotSupportedException>(stream.Flush);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Read(new byte[1], 0, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
    }
}
