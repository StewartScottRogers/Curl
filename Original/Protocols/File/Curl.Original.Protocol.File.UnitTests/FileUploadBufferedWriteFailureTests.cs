using Curl.Original.Protocol.File.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.File;

/// <summary>
/// Pins STD-504 (BL-6914): an upload small enough to stay in a buffered destination fails
/// when the buffer is flushed, which curl, writing every chunk at once, reports as exit 55
/// with nothing uploaded (<c>-T t.txt file:///dev/full</c>).
/// </summary>
[TestClass]
public sealed class FileUploadBufferedWriteFailureTests
{
    private static CurlUrl FileUrl => CurlUrl.Parse("file:///dir/f.txt");

    private static string OsPath => "/dir/f.txt".Replace('/', Path.DirectorySeparatorChar);

    [TestMethod]
    public async Task ExecuteAsync_UploadWhoseBufferedBytesFailToFlush_FailsWithExit55AndNothingUploaded()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new FlushFails());
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Upload = new MemoryStream(new byte[18]) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Failed sending data to the peer", result.ErrorMessage);
        Assert.AreEqual(0L, result.BytesTransferred);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    private sealed class FlushFails : MemoryStream
    {
        public override Task FlushAsync(CancellationToken cancellationToken) => throw new IOException("no space left");

        public override ValueTask DisposeAsync() => throw new IOException("no space left");
    }
}
