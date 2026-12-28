using System.Text;

namespace Curl.Extension.Abstractions.Transfer;

/// <summary>Pins the stream that holds every extended protocol's upload to its length at the start (BL-7511, ADR-2004).</summary>
[TestClass]
public sealed class StartLengthUploadStreamTests
{
    [TestMethod]
    public async Task ReadAsync_ASourceThatGrew_EndsAtTheLengthItStartedWith()
    {
        MemoryStream source = Growable("0123456789");
        source.Position = 2;
        StartLengthUploadStream upload = StartLengthUploadStream.Around(source)!;
        source.SetLength(20);

        using MemoryStream read = new();
        await upload.CopyToAsync(read);

        Assert.AreEqual("23456789", Encoding.ASCII.GetString(read.ToArray()));
        Assert.IsNull(upload.Shortfall);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ReadAsync_ASourceThatShrank_FailsAndTellsTheShortfall(bool asArray)
    {
        MemoryStream source = Growable("0123456789");
        source.Position = 1;
        StartLengthUploadStream upload = StartLengthUploadStream.Around(source)!;
        source.SetLength(4);
        byte[] buffer = new byte[8];

        int first = asArray ? await upload.ReadAsync(buffer, 0, 8, CancellationToken.None) : await upload.ReadAsync(buffer.AsMemory());
        IOException failure = await Assert.ThrowsExactlyAsync<IOException>(() => upload.ReadAsync(buffer.AsMemory()).AsTask());

        Assert.AreEqual(3, first);
        Assert.AreEqual("client read function EOF fail, only 3/9 of needed bytes read", upload.Shortfall);
        Assert.AreEqual(upload.Shortfall, failure.Message);
    }

    [TestMethod]
    public void Read_ToTheEndAndPastIt_GivesTheBytesThenNone()
    {
        StartLengthUploadStream upload = StartLengthUploadStream.Around(Growable("0123"))!;
        byte[] buffer = new byte[8];

        Assert.AreEqual(4, upload.Read(buffer, 0, 8));
        Assert.AreEqual(0, upload.Read(buffer, 0, 8));
        Assert.AreEqual(0, upload.Read(buffer, 0, 0));
        Assert.IsNull(upload.Shortfall);
    }

    [TestMethod]
    [DataRow(1L, SeekOrigin.Begin, 1L)]
    [DataRow(1L, SeekOrigin.Current, 3L)]
    [DataRow(-1L, SeekOrigin.End, 9L)]
    public void Seek_FromEachOrigin_MovesTheSourceWithinTheLengthAtTheStart(long offset, SeekOrigin origin, long expected)
    {
        MemoryStream source = Growable("0123456789");
        StartLengthUploadStream upload = StartLengthUploadStream.Around(source)!;
        source.SetLength(30);
        upload.Position = 2;

        Assert.AreEqual(expected, upload.Seek(offset, origin));
        Assert.AreEqual((expected, expected, 10L), (upload.Position, source.Position, upload.Length));
    }

    [TestMethod]
    public void Stream_IsReadOnlyAndSeekable()
    {
        StartLengthUploadStream upload = StartLengthUploadStream.Around(Growable("0"))!;
        upload.Flush();

        Assert.AreEqual((true, true, false), (upload.CanRead, upload.CanSeek, upload.CanWrite));
        Assert.ThrowsExactly<NotSupportedException>(() => upload.SetLength(1));
        Assert.ThrowsExactly<NotSupportedException>(() => upload.Write([1], 0, 1));
    }

    [TestMethod]
    public void Around_AnUploadWithNoLengthToHoldItTo_GivesNone()
    {
        Assert.IsNull(StartLengthUploadStream.Around(null));
        Assert.IsNull(StartLengthUploadStream.Around(new MemoryStream()));
        Assert.IsNull(StartLengthUploadStream.Around(new UnseekableStream()));
    }

    [TestMethod]
    public void FilePathOf_AFileItselfOrHeld_GivesItsPath()
    {
        string path = Path.Combine(Path.GetTempPath(), "curl-upload-" + Guid.NewGuid().ToString("N"));
        using FileStream file = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        file.WriteByte(1);
        file.Position = 0;

        Assert.AreEqual(path, StartLengthUploadStream.FilePathOf(file));
        Assert.AreEqual(path, StartLengthUploadStream.FilePathOf(StartLengthUploadStream.Around(file)));
        Assert.IsNull(StartLengthUploadStream.FilePathOf(StartLengthUploadStream.Around(Growable("0"))));
        Assert.IsNull(StartLengthUploadStream.FilePathOf(null));
    }

    private static MemoryStream Growable(string content)
    {
        MemoryStream stream = new();
        stream.Write(Encoding.ASCII.GetBytes(content));
        stream.Position = 0;
        return stream;
    }

    private sealed class UnseekableStream() : MemoryStream([1])
    {
        public override bool CanSeek => false;
    }
}
