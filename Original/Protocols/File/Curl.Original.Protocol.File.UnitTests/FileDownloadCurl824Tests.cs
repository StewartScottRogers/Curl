using System.Text;
using Curl.Original.Protocol.File.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.File;

/// <summary>
/// Pins the <c>file://</c> download behaviour curl 8.24.0 added (BL-6768): a suffix range
/// longer than the file, a source that shrank after it was opened, a read that fails, and
/// <c>-m</c> running out between chunks.
/// </summary>
[TestClass]
public sealed class FileDownloadCurl824Tests
{
    private static CurlUrl FileUrl => CurlUrl.Parse("file:///dir/f.txt");

    private static string OsPath => "/dir/f.txt".Replace('/', Path.DirectorySeparatorChar);

    [TestMethod]
    public async Task ExecuteAsync_SuffixRangeLongerThanTheFile_FailsWithExit36AndNoBody()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, Encoding.ASCII.GetBytes("1234567890\n1234567890\n"));
        var output = new MemoryStream();
        var context = new TransferContext { Url = FileUrl, Output = output, Range = ByteRange.Suffix(23) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.BadDownloadResume, result.ExitCode);
        Assert.AreEqual("Offset (-23) was beyond file size (22)", result.ErrorMessage);
        Assert.AreEqual(0L, output.Length);
    }

    [TestMethod]
    public async Task ExecuteAsync_SuffixRangeOnASourceOfUnknownSize_FailsWithExit36()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFileReadingFrom(OsPath, new MemoryStream([1, 2, 3]), 0);
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Range = ByteRange.Suffix(1) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.BadDownloadResume, result.ExitCode);
        Assert.AreEqual("Offset (-1) was beyond file size (0)", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeEndingPastTheFile_IsCutAtTheFileEnd()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, Encoding.ASCII.GetBytes("hello\n"));
        var output = new MemoryStream();
        var context = new TransferContext { Url = FileUrl, Output = output, Range = ByteRange.Bounded(2, 99) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("llo\n", Encoding.ASCII.GetString(output.ToArray()));
        Assert.AreEqual(4L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeStartingAtTheFileEnd_SucceedsWithNoBytes()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, Encoding.ASCII.GetBytes("hello\n"));
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Range = ByteRange.Bounded(6, 99) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(0L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceShrunkAfterItWasOpened_FailsWithExit18()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFileReadingFrom(OsPath, new MemoryStream(Encoding.ASCII.GetBytes("hel")), 6);
        var output = new MemoryStream();
        var context = new TransferContext { Url = FileUrl, Output = output };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual("File ended before the expected size", result.ErrorMessage);
        Assert.AreEqual(3L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceEndingWithoutShrinking_Succeeds()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFileReadingFrom(OsPath, new MemoryStream(Encoding.ASCII.GetBytes("hel")), 3);
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Range = ByteRange.FromOffset(0) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(3L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimePassingDuringTheBody_FailsWithExit28()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, new byte[40000]);
        var output = new MemoryStream();
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = output,
            MaxTime = TimeSpan.FromSeconds(1),
            TimeProvider = new SecondPerTimestampClock(),
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("File transfer timed out", result.ErrorMessage);
        Assert.IsGreaterThan(0L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeNotPassed_Succeeds()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, new byte[40000]);
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            MaxTime = TimeSpan.FromHours(1),
            TimeProvider = new SecondPerTimestampClock(),
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(40000L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeZero_NeverTimesOut()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, new byte[40000]);
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            MaxTime = TimeSpan.Zero,
            TimeProvider = new SecondPerTimestampClock(),
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RangeOnAKnownSizeFile_ReportsTheWindowAsTheExpectedDownloadSize()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, Encoding.ASCII.GetBytes("hello\n"));
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Range = ByteRange.Bounded(2, 99) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(4L, result.Report?.ExpectedDownloadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_SourceOfUnknownSize_ReportsNoExpectedDownloadSize()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFileReadingFrom(OsPath, new MemoryStream([1, 2, 3]), 0);
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream() };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.IsNull(result.Report?.ExpectedDownloadSize);
    }

    [TestMethod]
    [DataRow(4096L, 4095)]
    [DataRow(1L, 1023)]
    [DataRow(long.MaxValue, 10000)]
    public async Task ExecuteAsync_ReceiveBufferSize_SetsTheReadSizeToOneByteLessClampedTo1024And10Megabytes(long bufferSize, int expectedFirstReadSize)
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, new byte[10000]);
        var output = new ChunkRecordingStream();
        var context = new TransferContext { Url = FileUrl, Output = output, ReceiveBufferSize = bufferSize };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(expectedFirstReadSize, output.WriteLengths[0]);
        Assert.AreEqual(10000, output.WriteLengths.Sum());
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWhoseDestinationFailsToClose_FailsWithExit23()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new ClosingFails());
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Upload = new MemoryStream([1, 2, 3]) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("Failure writing output to destination", result.ErrorMessage);
        Assert.AreEqual(3L, result.BytesTransferred);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadThatFailedAndWhoseDestinationFailsToClose_KeepsTheFirstFailure()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new ClosingFails());
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            Upload = new MemoryStream([1, 2, 3]),
            MaxTime = TimeSpan.FromSeconds(1),
            TimeProvider = new SecondPerTimestampClock(),
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("File transfer timed out", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWithAMaxTimeNotPassed_Succeeds()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new MemoryStream());
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            Upload = new MemoryStream([1, 2, 3]),
            MaxTime = TimeSpan.FromHours(1),
            TimeProvider = new SecondPerTimestampClock(),
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_MaxTimeCountedFromTheOperationsStart_FailsWithExit28()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.AddFile(OsPath, new byte[10]);
        var clock = new SecondPerTimestampClock();
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            MaxTime = TimeSpan.FromSeconds(5),
            OperationStarted = clock.GetTimestamp() - 100,
            TimeProvider = clock,
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadMaxTimeCountedFromTheOperationsStart_FailsWithExit28()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new MemoryStream());
        var clock = new SecondPerTimestampClock();
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            Upload = new MemoryStream([1, 2, 3]),
            MaxTime = TimeSpan.FromSeconds(5),
            OperationStarted = clock.GetTimestamp() - 100,
            TimeProvider = clock,
        };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadThroughStreamsThatCompleteAsynchronously_Succeeds()
    {
        var fileSystem = new FakeFileSystem();
        var destination = new AsynchronousStream();
        fileSystem.WriteInto(OsPath, destination);
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Upload = new AsynchronousStream([1, 2, 3]) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(3L, result.BytesTransferred);
        Assert.IsTrue(destination.Closed);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadThroughStreamsThatCompleteAsynchronouslyAndFailToClose_FailsWithExit23()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new AsynchronousStream { CloseFails = true });
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Upload = new AsynchronousStream([1, 2, 3]) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
    }

    private sealed class AsynchronousStream : MemoryStream
    {
        public AsynchronousStream()
        {
        }

        public AsynchronousStream(byte[] content)
            : base(content)
        {
        }

        public bool Closed { get; private set; }

        public bool CloseFails { get; init; }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return await base.ReadAsync(buffer, cancellationToken);
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            await base.WriteAsync(buffer, cancellationToken);
        }

        public override async ValueTask DisposeAsync()
        {
            await Task.Yield();
            Closed = true;
            if (CloseFails)
            {
                throw new IOException("close failed");
            }
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_UploadCancelledWhileWritingWhoseDestinationFailsToClose_KeepsTheCancellation(bool closesAsynchronously)
    {
        using var cancellation = new CancellationTokenSource();
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new CancellingThenClosingFails(cancellation, closesAsynchronously));
        var context = new TransferContext
        {
            Url = FileUrl,
            Output = new MemoryStream(),
            Upload = new MemoryStream([1, 2, 3]),
            CancellationToken = cancellation.Token,
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await new FileProtocolHandler(fileSystem).ExecuteAsync(context));
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadWhoseWriteFailsAndWhoseDestinationFailsToClose_EndsWithAnExitCodeAndThrowsNothing()
    {
        var fileSystem = new FakeFileSystem();
        fileSystem.WriteInto(OsPath, new WriteFailsThenClosingFails());
        var context = new TransferContext { Url = FileUrl, Output = new MemoryStream(), Upload = new MemoryStream([1, 2, 3]) };

        TransferResult result = await new FileProtocolHandler(fileSystem).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
    }

    private sealed class CancellingThenClosingFails(CancellationTokenSource cancellation, bool closesAsynchronously) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            throw new OperationCanceledException(cancellationToken);
        }

        public override async ValueTask DisposeAsync()
        {
            if (closesAsynchronously)
            {
                await Task.Yield();
            }

            throw new IOException("close failed");
        }
    }

    private sealed class WriteFailsThenClosingFails : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new IOException("write failed");

        public override ValueTask DisposeAsync() => throw new IOException("close failed");
    }

    private sealed class ClosingFails : MemoryStream
    {
        public override ValueTask DisposeAsync() => throw new IOException("close failed");
    }

    private sealed class SecondPerTimestampClock : TimeProvider
    {
        private long now;

        public override long TimestampFrequency => 1;

        public override long GetTimestamp() => now++;
    }
}
