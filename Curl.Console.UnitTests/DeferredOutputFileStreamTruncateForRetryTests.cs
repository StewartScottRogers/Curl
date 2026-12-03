using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins what <see cref="DeferredOutputFileStream.TruncateForRetry" /> does to a file that is not
/// a regular one, such as <c>/dev/null</c>, which reports that it seeks but refuses
/// <c>ftruncate</c> with <c>EINVAL</c> (BL-6211, STD-251).
/// </summary>
[TestClass]
public sealed class DeferredOutputFileStreamTruncateForRetryTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task TruncateForRetry_FileThatRefusesTheCut_LeavesItAndDoesNotThrow()
    {
        DeviceFileSystem fileSystem = new(refusesCut: true);
        using DeferredOutputFileStream stream = new(fileSystem, "/dev/null", FileWriteMode.Truncate);
        await stream.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory());
        Diagnostics.Arrange("file", "a seekable device whose SetLength throws IOException, 3 bytes written");

        stream.TruncateForRetry();
        Diagnostics.Act("bytes this attempt wrote", stream.AttemptBytesWritten);

        Diagnostics.Assert("bytes this attempt wrote", 0L, stream.AttemptBytesWritten);
        Assert.AreEqual(0L, stream.AttemptBytesWritten);
        Assert.AreEqual(1, fileSystem.CutAttempts);
    }

    [TestMethod]
    public async Task TruncateForRetry_RegularFile_CutsItBackToItsLengthAtOpen()
    {
        DeviceFileSystem fileSystem = new(refusesCut: false);
        using DeferredOutputFileStream stream = new(fileSystem, "out.txt", FileWriteMode.Truncate);
        await stream.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory());
        Diagnostics.Arrange("file", "a regular file with 3 bytes written");

        stream.TruncateForRetry();
        Diagnostics.Act("file length", fileSystem.Opened!.Length);

        Diagnostics.Assert("file length", 0L, fileSystem.Opened!.Length);
        Assert.AreEqual(0L, fileSystem.Opened!.Length);
        Assert.AreEqual(0L, stream.AttemptBytesWritten);
    }

    private sealed class DeviceFileSystem(bool refusesCut) : IFileSystem
    {
        public RefusingStream? Opened { get; private set; }

        public int CutAttempts => Opened?.CutAttempts ?? 0;

        public ValueTask<FileOpenResult> OpenForReadAsync(string path, CancellationToken cancellationToken) =>
            ValueTask.FromResult(FileOpenResult.Failed(FileAccessStatus.NotFound));

        public ValueTask<FileOpenResult> OpenForWriteAsync(
            string path,
            FileWriteMode mode,
            UnixFileMode createMode,
            CancellationToken cancellationToken)
        {
            Opened = new RefusingStream(refusesCut);
            return ValueTask.FromResult(FileOpenResult.Opened(Opened, 0, null));
        }
    }

    private sealed class RefusingStream(bool refusesCut) : MemoryStream
    {
        public int CutAttempts { get; private set; }

        public override void SetLength(long value)
        {
            CutAttempts++;
            if (refusesCut)
            {
                throw new IOException("Invalid argument : '/dev/null'");
            }

            base.SetLength(value);
        }
    }
}
