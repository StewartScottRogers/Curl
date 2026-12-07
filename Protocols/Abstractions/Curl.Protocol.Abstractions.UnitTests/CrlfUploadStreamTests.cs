using System.Security.Cryptography;

namespace Curl.Protocol.Abstractions;

/// <summary>Pins <see cref="CrlfUploadStream" />: every LF not already after a CR becomes CRLF (STD-335, BL-6489).</summary>
[TestClass]
public sealed class CrlfUploadStreamTests
{
    [TestMethod]
    public async Task ReadAsync_NineteenByteInput_GivesTheTwentyOneByteOutputWithTheFindingsMd5()
    {
        byte[] output = await ReadAllAsync(new CrlfUploadStream(new MemoryStream("line1\nline2\r\nline3\n"u8.ToArray())), 4096);

        Assert.AreEqual("line1\r\nline2\r\nline3\r\n", System.Text.Encoding.ASCII.GetString(output));
        Assert.HasCount(21, output);
        Assert.StartsWith("4eddda61", Convert.ToHexStringLower(MD5.HashData(output)));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(4096)]
    public async Task ReadAsync_CarriageReturnEndsOneSourceReadAndLineFeedStartsTheNext_IsOnePairWhateverTheReadSize(int readSize)
    {
        byte[] output = await ReadAllAsync(new CrlfUploadStream(new OneByteAtATimeStream("a\r\nb\n\r\nc\r"u8.ToArray())), readSize);

        Assert.AreEqual("a\r\nb\r\n\r\nc\r", System.Text.Encoding.ASCII.GetString(output));
    }

    [TestMethod]
    public async Task ReadAsync_SourceLargerThanOneBlockOfLineFeeds_DoublesEveryOne()
    {
        byte[] output = await ReadAllAsync(new CrlfUploadStream(new MemoryStream(Enumerable.Repeat((byte)'\n', 40000).ToArray())), 5000);

        Assert.HasCount(80000, output);
        Assert.IsTrue(output.Where((value, index) => value == (index % 2 == 0 ? '\r' : '\n')).Count() == 80000);
    }

    [TestMethod]
    public async Task ReadAsync_EmptyBufferOrEmptySource_GivesNothing()
    {
        CrlfUploadStream stream = new(new MemoryStream());

        Assert.AreEqual(0, await stream.ReadAsync(Memory<byte>.Empty));
        Assert.AreEqual(0, await stream.ReadAsync(new byte[8]));
    }

    [TestMethod]
    public void Read_ArrayOverloads_ConvertLikeTheMemoryOne()
    {
        CrlfUploadStream stream = new(new MemoryStream("a\nb"u8.ToArray()));
        byte[] buffer = new byte[16];

        int read = stream.Read(buffer, 0, buffer.Length);
        int readArray = stream.ReadAsync(buffer, 0, buffer.Length, CancellationToken.None).GetAwaiter().GetResult();

        Assert.AreEqual("a\r\nb", System.Text.Encoding.ASCII.GetString(buffer, 0, read));
        Assert.AreEqual(0, readArray);
    }

    [TestMethod]
    public void Members_ThatNeedASeekableOrWritableStream_AreNotSupported()
    {
        CrlfUploadStream stream = new(new MemoryStream());

        Assert.IsTrue(stream.CanRead);
        Assert.IsFalse(stream.CanSeek);
        Assert.IsFalse(stream.CanWrite);
        stream.Flush();
        Assert.ThrowsExactly<NotSupportedException>(() => _ = stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => _ = stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Write([0], 0, 1));
    }

    private static async Task<byte[]> ReadAllAsync(Stream stream, int readSize)
    {
        MemoryStream collected = new();
        byte[] buffer = new byte[readSize];
        int read;
        while ((read = await stream.ReadAsync(buffer)) > 0)
        {
            collected.Write(buffer, 0, read);
        }

        return collected.ToArray();
    }

    private sealed class OneByteAtATimeStream(byte[] content) : MemoryStream(content)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
    }
}
