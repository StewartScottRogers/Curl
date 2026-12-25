using Curl.Protocol.Abstractions;

namespace Curl.Core.Multipart;

/// <summary>
/// Pins that a file segment is bounded to the size it declared when the stream was made: a file that grew
/// sends only that many bytes, one that shrank or cannot be read fails the read, as curl 8.24.0's
/// <c>read_part_content</c> does (BL-6822).
/// </summary>
[TestClass]
public sealed class ConcatenatedReadStreamFileSizeTests
{
    [TestMethod]
    public void Read_FileGrewAfterItsLengthWasTaken_YieldsOnlyTheDeclaredBytesThenTheEnd()
    {
        MemoryStream file = ExpandableFile();
        using ConcatenatedReadStream stream = new([new MemoryStream([9], writable: false), file], fileSegments: [1]);
        file.Seek(0, SeekOrigin.End);
        file.Write([4, 5, 6]);
        file.Position = 0;
        byte[] buffer = new byte[16];

        int first = stream.Read(buffer, 0, buffer.Length);
        int second = stream.Read(buffer, 0, buffer.Length);

        Assert.AreEqual(4, first);
        CollectionAssert.AreEqual(new byte[] { 9, 1, 2, 3 }, buffer[..first]);
        Assert.AreEqual(0, second);
    }

    [TestMethod]
    public async Task ReadAsync_FileGrewAfterItsLengthWasTaken_YieldsOnlyTheDeclaredBytesThenTheEnd()
    {
        MemoryStream file = ExpandableFile();
        await using ConcatenatedReadStream stream = new([file], fileSegments: [0]);
        file.Seek(0, SeekOrigin.End);
        file.Write([4, 5, 6]);
        file.Position = 0;
        byte[] buffer = new byte[16];

        int first = await stream.ReadAsync(buffer, CancellationToken.None);
        int second = await stream.ReadAsync(buffer, CancellationToken.None);

        Assert.AreEqual(3, first);
        Assert.AreEqual(0, second);
    }

    [TestMethod]
    public void Read_FileShrankAfterItsLengthWasTaken_ThrowsAnIOException()
    {
        MemoryStream file = new([1, 2, 3]);
        using ConcatenatedReadStream stream = new([file], fileSegments: [0]);
        file.SetLength(1);
        byte[] buffer = new byte[16];

        Assert.AreEqual(1, stream.Read(buffer, 0, 1));
        Assert.ThrowsExactly<RequestBodyReadFailedException>(() => stream.Read(buffer, 0, buffer.Length));
    }

    [TestMethod]
    public async Task ReadAsync_FileShrankAfterItsLengthWasTaken_ThrowsAnIOException()
    {
        MemoryStream file = new([1, 2, 3]);
        await using ConcatenatedReadStream stream = new([file], fileSegments: [0]);
        file.SetLength(0);
        byte[] buffer = new byte[16];

        await Assert.ThrowsExactlyAsync<RequestBodyReadFailedException>(async () =>
        {
            int read = await stream.ReadAsync(buffer, CancellationToken.None);
            Assert.Fail($"Read {read} bytes instead of failing.");
        });
    }

    [TestMethod]
    public void Read_FileShrankAfterBytesOfThePartWereGiven_GivesThoseBytesThenTheIOException()
    {
        MemoryStream file = new([1, 2, 3]);
        using ConcatenatedReadStream stream = new([new MemoryStream([9], writable: false), file], fileSegments: [1]);
        file.SetLength(0);
        byte[] buffer = new byte[16];

        Assert.AreEqual(1, stream.Read(buffer, 0, buffer.Length));
        Assert.ThrowsExactly<RequestBodyReadFailedException>(() => stream.Read(buffer, 0, buffer.Length));
    }

    [TestMethod]
    public void Read_FileReadThrowsIOException_IsAReadErrorNotTheEndOfData()
    {
        using ConcatenatedReadStream stream = new([new UnreadableFile()], fileSegments: [0]);
        byte[] buffer = new byte[16];

        Assert.ThrowsExactly<RequestBodyReadFailedException>(() => stream.Read(buffer, 0, buffer.Length));
    }

    [TestMethod]
    public async Task ReadAsync_FileReadThrowsIOException_IsAReadErrorNotTheEndOfData()
    {
        await using ConcatenatedReadStream stream = new([new UnreadableFile()], fileSegments: [0]);
        byte[] buffer = new byte[16];

        await Assert.ThrowsExactlyAsync<RequestBodyReadFailedException>(async () =>
        {
            int read = await stream.ReadAsync(buffer, CancellationToken.None);
            Assert.Fail($"Read {read} bytes instead of failing.");
        });
    }

    [TestMethod]
    public void Read_EmptyFile_PassesToTheNextSegment()
    {
        using ConcatenatedReadStream stream = new([new MemoryStream([], writable: false), new MemoryStream([7], writable: false)], fileSegments: [0]);
        byte[] buffer = new byte[16];

        Assert.AreEqual(1, stream.Read(buffer, 0, buffer.Length));
        Assert.AreEqual(7, buffer[0]);
    }

    [TestMethod]
    public void Read_AfterSeekToStart_ReadsTheDeclaredBytesAgain()
    {
        MemoryStream file = new([1, 2, 3]);
        using ConcatenatedReadStream stream = new([file], fileSegments: [0]);
        byte[] buffer = new byte[16];
        Assert.AreEqual(3, stream.Read(buffer, 0, buffer.Length));

        stream.Position = 0;

        Assert.AreEqual(3, stream.Read(buffer, 0, buffer.Length));
    }

    private static MemoryStream ExpandableFile()
    {
        MemoryStream file = new();
        file.Write([1, 2, 3]);
        file.Position = 0;
        return file;
    }

    private sealed class UnreadableFile : MemoryStream
    {
        public UnreadableFile()
            : base([1, 2, 3], writable: false)
        {
        }

        public override int Read(Span<byte> buffer) => throw new IOException("The device is not ready.");

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("The device is not ready.");
    }
}
