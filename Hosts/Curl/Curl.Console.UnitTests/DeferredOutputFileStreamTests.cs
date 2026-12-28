using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins the <c>-o</c> stream: it opens its file on the first write, is write-only and
/// asynchronous-only, and settles the transfer's result the way curl 8.21.0 reports it.
/// </summary>
[TestClass]
public sealed class DeferredOutputFileStreamTests
{
    private readonly InMemoryFileSystem fileSystem = new();

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void Construct_DoesNotOpenTheFile()
    {
        Diagnostics.Arrange("file", "a.txt, truncate");

        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
    }

    [TestMethod]
    public void Capabilities_AreWriteOnly()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, truncate");

        Diagnostics.Act("capabilities", $"read {stream.CanRead}, seek {stream.CanSeek}, write {stream.CanWrite}");

        Diagnostics.Assert("capabilities", "read False, seek False, write True", $"read {stream.CanRead}, seek {stream.CanSeek}, write {stream.CanWrite}");
        Assert.IsFalse(stream.CanRead);
        Assert.IsFalse(stream.CanSeek);
        Assert.IsTrue(stream.CanWrite);
    }

    [TestMethod]
    public void UnsupportedMembers_Throw()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("members tried", "Length, Position get and set, Read, Seek, SetLength, Write");

        Diagnostics.Act("expected exception", nameof(NotSupportedException));

        Diagnostics.Assert("each member throws", nameof(NotSupportedException), nameof(NotSupportedException));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Length);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Read(new byte[1], 0, 1));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
        Assert.ThrowsExactly<NotSupportedException>(() => stream.Write(new byte[1], 0, 1));
    }

    [TestMethod]
    public async Task WriteAsync_ArrayOverload_WritesTheSliceToTheFile()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("writes", "bytes 1..2 of 01 02 03 04, then 05");

        await stream.WriteAsync([1, 2, 3, 4], 1, 2, CancellationToken.None);
        await stream.WriteAsync(new byte[] { 5 }.AsMemory());
        stream.Flush();
        Diagnostics.Bytes("file bytes", fileSystem.Written["a.txt"].ToArray());
        Diagnostics.Act("file length", fileSystem.Written["a.txt"].Length);

        Diagnostics.Diff("file bytes", new byte[] { 2, 3, 5 }, fileSystem.Written["a.txt"].ToArray());
        CollectionAssert.AreEqual(new byte[] { 2, 3, 5 }, fileSystem.Written["a.txt"].ToArray());
    }

    [TestMethod]
    public void Flush_BeforeAnyWrite_DoesNotOpenTheFile()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, truncate");

        stream.Flush();
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
    }

    [TestMethod]
    public async Task WriteAsync_UncreatableFile_ThrowsIOExceptionAndCompleteReportsTheWriteSize()
    {
        fileSystem.UnwritablePaths.Add("x");
        using DeferredOutputFileStream stream = new(fileSystem, "x", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "x, which cannot be created");
        Diagnostics.Arrange("write", "7 bytes");

        await Assert.ThrowsExactlyAsync<IOException>(() => stream.WriteAsync(new byte[7].AsMemory()).AsTask());
        TransferResult result = await stream.CompleteAsync(TransferResult.Failure(CurlExitCode.WriteError, "passed"));
        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Act("error message", result.ErrorMessage);

        Diagnostics.Assert("exit code", CurlExitCode.WriteError, result.ExitCode);
        Diagnostics.Assert("error message", "client returned ERROR on write of 7 bytes", result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreEqual("client returned ERROR on write of 7 bytes", result.ErrorMessage);
    }

    [TestMethod]
    public async Task WriteAsync_UncreatableFileTwice_CompleteReportsTheFirstWriteSize()
    {
        fileSystem.UnwritablePaths.Add("x");
        using DeferredOutputFileStream stream = new(fileSystem, "x", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "x, which cannot be created");
        Diagnostics.Arrange("writes", "7 bytes, then 3 bytes");

        await Assert.ThrowsExactlyAsync<IOException>(() => stream.WriteAsync(new byte[7].AsMemory()).AsTask());
        await Assert.ThrowsExactlyAsync<IOException>(() => stream.WriteAsync(new byte[3].AsMemory()).AsTask());
        TransferResult result = await stream.CompleteAsync(TransferResult.Failure(CurlExitCode.WriteError, "passed"));
        Diagnostics.Act("error message", result.ErrorMessage);

        Diagnostics.Assert("error message", "client returned ERROR on write of 7 bytes", result.ErrorMessage);
        Assert.AreEqual("client returned ERROR on write of 7 bytes", result.ErrorMessage);
    }

    [TestMethod]
    public async Task WriteAsync_OpenFileWhoseWriteFails_ReturnsAFaultedTaskWhenTheStdioBufferCannotHoldTheWrite()
    {
        fileSystem.WriteFailingPaths.Add("x");
        using DeferredOutputFileStream stream = new(fileSystem, "x", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "x, opened before the transfer, whose writes fail");
        Diagnostics.Arrange("write", $"{FailedOutputStdioBuffer.Size} bytes");

        Assert.IsTrue(await stream.TryOpenNowAsync());
        ValueTask write = stream.WriteAsync(new byte[FailedOutputStdioBuffer.Size].AsMemory());
        Diagnostics.Act("task faulted", write.IsFaulted);

        Diagnostics.Assert("task faulted", true, write.IsFaulted);
        Assert.IsTrue(write.IsFaulted);
        await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(() => write.AsTask());
    }

    [TestMethod]
    public async Task WriteAsync_OpenFileAndCancelledToken_ReturnsACancelledTaskAndWritesNothing()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        using CancellationTokenSource cancellation = new();
        await cancellation.CancelAsync();
        Diagnostics.Arrange("file", "a.txt, written once with 01");
        Diagnostics.Arrange("second write", "02 with a cancelled token");

        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        ValueTask write = stream.WriteAsync(new byte[] { 2 }.AsMemory(), cancellation.Token);
        Diagnostics.Act("task cancelled", write.IsCanceled);
        Diagnostics.Bytes("file bytes", fileSystem.Written["a.txt"].ToArray());

        Diagnostics.Assert("task cancelled", true, write.IsCanceled);
        Assert.IsTrue(write.IsCanceled);
        await Assert.ThrowsAsync<OperationCanceledException>(() => write.AsTask());
        CollectionAssert.AreEqual(new byte[] { 1 }, fileSystem.Written["a.txt"].ToArray());
    }

    [TestMethod]
    public async Task OpenFailureWarning_BeforeAndAfterAFailedOpen_IsNullThenCurlsWarning()
    {
        InMemoryFileSystem files = new() { UnwritableStatus = FileAccessStatus.AccessDenied };
        files.UnwritablePaths.Add("C:/Windows/System32/x");
        using DeferredOutputFileStream stream = new(files, "C:/Windows/System32/x", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "C:/Windows/System32/x, access denied");

        Diagnostics.Act("warning before the write", stream.OpenFailureWarning ?? "null");
        Diagnostics.Assert("warning before the write", "null", stream.OpenFailureWarning ?? "null");
        Assert.IsNull(stream.OpenFailureWarning);
        await Assert.ThrowsExactlyAsync<IOException>(() => stream.WriteAsync(new byte[1].AsMemory()).AsTask());
        Diagnostics.Act("warning after the write", stream.OpenFailureWarning);

        Diagnostics.Assert("warning after the write", "Warning: Failed to open the file C:/Windows/System32/x: Permission denied", stream.OpenFailureWarning);
        Assert.AreEqual("Warning: Failed to open the file C:/Windows/System32/x: Permission denied", stream.OpenFailureWarning);
    }

    [TestMethod]
    public async Task OpenFailureWarning_SuccessfulOpen_IsNull()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, writable");

        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        Diagnostics.Act("warning", stream.OpenFailureWarning ?? "null");

        Diagnostics.Assert("warning", "null", stream.OpenFailureWarning ?? "null");
        Assert.IsNull(stream.OpenFailureWarning);
    }

    [TestMethod]
    public async Task WriteAsync_CreatesTheFileWithFopensMode0666()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, truncate");

        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        Diagnostics.Act("create modes", string.Join(", ", fileSystem.CreateModes.Select(mode => Convert.ToString((int)mode, 8))));

        Diagnostics.Assert("create mode (octal)", "666", Convert.ToString((int)fileSystem.CreateModes.Single(), 8));
        Assert.AreEqual(Convert.ToInt32("666", 8), (int)fileSystem.CreateModes.Single());
    }

    [TestMethod]
    public async Task FlushAsync_BeforeAndAfterTheFirstWrite_Succeeds()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("calls", "FlushAsync, WriteAsync 01, FlushAsync");

        await stream.FlushAsync();
        Diagnostics.Act("file opened after the first flush", fileSystem.Written.ContainsKey("a.txt"));
        Diagnostics.Assert("file opened after the first flush", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        await stream.FlushAsync();
        Diagnostics.Bytes("file bytes", fileSystem.Written["a.txt"].ToArray());

        Diagnostics.Diff("file bytes", new byte[] { 1 }, fileSystem.Written["a.txt"].ToArray());
        CollectionAssert.AreEqual(new byte[] { 1 }, fileSystem.Written["a.txt"].ToArray());
    }

    [TestMethod]
    public async Task DisposeAsync_OpenFile_ClosesIt()
    {
        DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        Diagnostics.Arrange("file", "a.txt, opened by a write");

        await stream.DisposeAsync();
        Diagnostics.Act("file can write", fileSystem.Written["a.txt"].CanWrite);

        Diagnostics.Assert("file can write", false, fileSystem.Written["a.txt"].CanWrite);
        Assert.IsFalse(fileSystem.Written["a.txt"].CanWrite);
    }

    [TestMethod]
    public async Task DisposeAsync_NoFile_OpensNothing()
    {
        DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, never written");

        await stream.DisposeAsync();
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
    }

    [TestMethod]
    public void TruncateForRetry_FileNotYetOpened_OpensNothing()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        Diagnostics.Arrange("file", "a.txt, never written");

        stream.TruncateForRetry();
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
    }

    [TestMethod]
    public async Task TruncateForRetry_FileThatCannotSeek_LeavesItAsItIs()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        await stream.WriteAsync(new byte[] { 1, 2, 3 }.AsMemory());
        MemoryStream opened = fileSystem.Written["a.txt"];
        opened.Dispose();
        Diagnostics.Arrange("file", "a.txt, closed under the stream so it cannot seek");

        stream.TruncateForRetry();
        Diagnostics.Act("file can seek", opened.CanSeek);

        Diagnostics.Assert("file can seek", false, opened.CanSeek);
        Assert.IsFalse(opened.CanSeek);
    }

    [TestMethod]
    public async Task CompleteAsync_AfterWrites_ReturnsTheHandlersResult()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        await stream.WriteAsync(new byte[] { 1 }.AsMemory());
        TransferResult handlerResult = TransferResult.Success(1);
        Diagnostics.Arrange("handler result", handlerResult.ExitCode);

        TransferResult result = await stream.CompleteAsync(handlerResult);
        Diagnostics.Act("result is the handler's", ReferenceEquals(handlerResult, result));

        Diagnostics.Assert("result is the handler's", true, ReferenceEquals(handlerResult, result));
        Assert.AreSame(handlerResult, result);
    }

    [TestMethod]
    public async Task CompleteAsync_NothingWrittenAfterA304_LeavesTheFileUnopened()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        TransferResult handlerResult = TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 304 } };
        Diagnostics.Arrange("response code", 304);

        TransferResult result = await stream.CompleteAsync(handlerResult);
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", false, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsFalse(stream.CreatedEmptyAfterTransfer);
        Assert.AreSame(handlerResult, result);
    }

    [TestMethod]
    public async Task CompleteAsync_NothingWrittenAfterA204_CreatesTheEmptyFile()
    {
        using DeferredOutputFileStream stream = new(fileSystem, "a.txt", FileWriteMode.Truncate);
        TransferResult handlerResult = TransferResult.Success(0) with { Report = new TransferReport { ResponseCode = 204 } };
        Diagnostics.Arrange("response code", 204);

        await stream.CompleteAsync(handlerResult);
        Diagnostics.Act("file opened", fileSystem.Written.ContainsKey("a.txt"));

        Diagnostics.Assert("file opened", true, fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsTrue(fileSystem.Written.ContainsKey("a.txt"));
        Assert.IsTrue(stream.CreatedEmptyAfterTransfer);
    }

    [TestMethod]
    public async Task CompleteAsync_JNamedFileClosedByAFailedFlush_ReportsTheCloseFailure()
    {
        using DeferredOutputFileStream stream = OverFileClosedByItsFirstFlush();
        Diagnostics.Arrange("file", "a raw-byte name whose first flush fails and closes it, as conin$ does on Windows (STD-209)");
        Diagnostics.Arrange("writes", "5 bytes, then 5 bytes, then Flush and FlushAsync");

        await stream.WriteAsync(new byte[5].AsMemory());
        await stream.WriteAsync(new byte[5].AsMemory());
        stream.Flush();
        await stream.FlushAsync();
        TransferResult result = await stream.CompleteAsync(TransferResult.Success(10));
        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Act("error message", result.ErrorMessage);

        Diagnostics.Assert("exit code", CurlExitCode.WriteError, result.ExitCode);
        Diagnostics.Assert("error message", DeferredOutputFileStream.CloseFailureMessage, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode);
        Assert.AreSame(DeferredOutputFileStream.CloseFailureMessage, result.ErrorMessage);
    }

    [TestMethod]
    public async Task WriteAsync_FileClosedByAFailedFlush_FailsAWriteTheStdioBufferCannotHold()
    {
        using DeferredOutputFileStream stream = OverFileClosedByItsFirstFlush();
        Diagnostics.Arrange("file", "a raw-byte name whose first flush fails and closes it");
        Diagnostics.Arrange("writes", $"5 bytes, then {FailedOutputStdioBuffer.Size} bytes");

        await stream.WriteAsync(new byte[5].AsMemory());
        ValueTask write = stream.WriteAsync(new byte[FailedOutputStdioBuffer.Size].AsMemory());
        Diagnostics.Act("task faulted", write.IsFaulted);

        Diagnostics.Assert("task faulted", true, write.IsFaulted);
        Assert.IsTrue(write.IsFaulted);
        OutputWriteFailedException failure = await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(() => write.AsTask());
        Assert.AreEqual(FailedOutputStdioBuffer.Size - 5, failure.BytesAccepted);
    }

    /// <summary>
    /// Builds a stream whose raw-byte name opens a <see cref="ClosedByFailedFlushStream" />.
    /// </summary>
    private DeferredOutputFileStream OverFileClosedByItsFirstFlush() =>
        new(fileSystem, "conin\uDC80", FileWriteMode.Truncate, openUnderRawBytes: (_, _, _) => FileOpenResult.Opened(new ClosedByFailedFlushStream(), 0, null));

    /// <summary>
    /// A file whose first flush fails with an <see cref="IOException" /> and closes it, as .NET's
    /// <see cref="FileStream" /> does over Windows' <c>conin$</c>; any later use throws
    /// <see cref="ObjectDisposedException" />.
    /// </summary>
    private sealed class ClosedByFailedFlushStream : MemoryStream
    {
        public override void Flush()
        {
            ObjectDisposedException.ThrowIf(!CanWrite, this);
            Dispose();
            throw new IOException("The handle is invalid.");
        }
    }
}
