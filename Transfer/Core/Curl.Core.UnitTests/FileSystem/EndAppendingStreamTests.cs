using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using static Curl.Core.FileSystem.PhysicalFileSystemTests;

namespace Curl.Core.FileSystem;

/// <summary>
/// Drives the <see cref="EndAppendingStream" /> a <see cref="FileWriteMode.Append" /> open of
/// <see cref="PhysicalFileSystem" /> gives, against files in a temporary directory, and its
/// handling of a stream that cannot seek.
/// </summary>
[TestClass]
public sealed class EndAppendingStreamTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task OpenForWriteAsync_TwoAppendOpensWrittenOneAfterTheOther_KeepsBothWrites()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        using var directory = new TemporaryDirectory();
        string path = directory.Combine("headers.txt");
        diagnostics.Arrange("writes", "AAA by the first open, then BB by the second");

        Stream first = await OpenForAppendAsync(path);
        await using (Stream second = await OpenForAppendAsync(path))
        {
            await using (first)
            {
                await first.WriteAsync("AAA"u8.ToArray());
            }

            await second.WriteAsync("BB"u8.ToArray());
        }

        string written = await System.IO.File.ReadAllTextAsync(path);
        diagnostics.Assert("file content", "AAABB", written);
        Assert.AreEqual("AAABB", written);
    }

    [TestMethod]
    public async Task Write_EveryOverloadInterleavedBetweenTwoOpens_AppendsEachAtTheEnd()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        using var directory = new TemporaryDirectory();
        string path = directory.Combine("headers.txt");
        diagnostics.Arrange("writes", "1 to 4, alternating between two opens");

        await using (Stream first = await OpenForAppendAsync(path))
        await using (Stream second = await OpenForAppendAsync(path))
        {
            first.Write("1"u8.ToArray(), 0, 1);
            second.Write("2"u8);
#pragma warning disable CA1835 // The array overload is the one under test.
            await first.WriteAsync("3"u8.ToArray(), 0, 1, CancellationToken.None);
#pragma warning restore CA1835
            await second.WriteAsync("4"u8.ToArray().AsMemory());
            first.Flush();
            await first.FlushAsync(CancellationToken.None);
        }

        string written = await System.IO.File.ReadAllTextAsync(path);
        diagnostics.Assert("file content", "1234", written);
        Assert.AreEqual("1234", written);
    }

    [TestMethod]
    public async Task Write_AfterTheFileIsCutBack_AppendsAtTheNewEnd()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        using var directory = new TemporaryDirectory();
        string path = directory.Combine("body.txt");
        await System.IO.File.WriteAllTextAsync(path, "Hello");
        diagnostics.Arrange("existing content", "Hello");

        using (Stream content = await OpenForAppendAsync(path))
        {
            Assert.IsTrue(content.CanSeek);
            Assert.IsTrue(content.CanWrite);
            Assert.IsFalse(content.CanRead);
            content.SetLength(2);
            Assert.AreEqual(2L, content.Length);
            Assert.AreEqual(0L, content.Seek(0, SeekOrigin.Begin));
            content.Position = 1;
            Assert.AreEqual(1L, content.Position);
            content.Write("y"u8);
            Assert.AreEqual(3L, content.Position);
            Assert.ThrowsExactly<NotSupportedException>(() => content.ReadByte());
        }

        string written = await System.IO.File.ReadAllTextAsync(path);
        diagnostics.Assert("file content", "Hey", written);
        Assert.AreEqual("Hey", written);
    }

    [TestMethod]
    public async Task WriteAsync_CancelledToken_WritesNothing()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        using var directory = new TemporaryDirectory();
        string path = directory.Combine("body.txt");
        diagnostics.Arrange("token", "cancelled");

        await using (Stream content = await OpenForAppendAsync(path))
        {
            await Assert.ThrowsExactlyAsync<TaskCanceledException>(
                () => content.WriteAsync("x"u8.ToArray().AsMemory(), new CancellationToken(canceled: true)).AsTask());
        }

        long length = new FileInfo(path).Length;
        diagnostics.Assert("file length", 0L, length);
        Assert.AreEqual(0L, length);
    }

    [TestMethod]
    public async Task Write_StreamThatCannotSeek_PassesEachWriteThrough()
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        var pipe = new UnseekableStream();
        diagnostics.Arrange("stream", "cannot seek");

        await using (var content = new EndAppendingStream(pipe))
        {
            Assert.IsFalse(content.CanSeek);
            content.Write("a"u8);
            await content.WriteAsync("b"u8.ToArray().AsMemory());
        }

        string written = Encoding.ASCII.GetString(pipe.Written.ToArray());
        diagnostics.Assert("written", "ab", written);
        Assert.AreEqual("ab", written);
    }

    private static async Task<Stream> OpenForAppendAsync(string path)
    {
        FileOpenResult opened = await new PhysicalFileSystem()
            .OpenForWriteAsync(path, FileWriteMode.Append, TransferContext.DefaultCreateFileMode, CancellationToken.None);

        Assert.AreEqual(FileAccessStatus.Ok, opened.Status);
        return opened.Content!;
    }

    private sealed class UnseekableStream : Stream
    {
        public MemoryStream Written { get; } = new();

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => Written.Write(buffer, offset, count);
    }
}
