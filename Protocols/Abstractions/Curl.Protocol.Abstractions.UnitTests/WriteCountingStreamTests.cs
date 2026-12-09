namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="WriteCountingStream"/> (EXT-184, BL-6589).</summary>
[TestClass]
public sealed class WriteCountingStreamTests
{
    [TestMethod]
    public async Task WriteAsync_CountsTheBytesAndPassesThemOn()
    {
        MemoryStream destination = new();
        WriteCountingStream counted = new(destination);

        await counted.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory());
        await counted.WriteAsync(new byte[] { 4, 5 }.AsMemory());

        Assert.AreEqual(5, counted.BytesWritten);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, destination.ToArray());
    }

    [TestMethod]
    public async Task Write_CountsTheBytesAndFlushPassesOn()
    {
        MemoryStream destination = new();
        WriteCountingStream counted = new(destination);

        counted.Write([9, 8, 7], 1, 2);
        counted.Flush();
        await counted.FlushAsync(CancellationToken.None);

        Assert.AreEqual(2, counted.BytesWritten);
        CollectionAssert.AreEqual(new byte[] { 8, 7 }, destination.ToArray());
    }

    [TestMethod]
    public void Capabilities_AreWriteOnly()
    {
        WriteCountingStream counted = new(new MemoryStream());

        Assert.IsTrue(counted.CanWrite);
        Assert.IsFalse(counted.CanRead);
        Assert.IsFalse(counted.CanSeek);
    }

    [TestMethod]
    public void ReadingSeekingAndSizing_AreNotSupported()
    {
        WriteCountingStream counted = new(new MemoryStream());

        Assert.ThrowsExactly<NotSupportedException>(() => counted.Read(new byte[1], 0, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => counted.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => counted.SetLength(0));
        Assert.ThrowsExactly<NotSupportedException>(() => _ = counted.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = counted.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => counted.Position = 1);
    }
}
