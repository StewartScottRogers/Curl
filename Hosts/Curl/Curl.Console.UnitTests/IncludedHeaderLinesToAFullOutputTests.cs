using System.Text;
using Curl.Core;
using Curl.Engine;
using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins BL-7533, as measured with curl 8.24.0 and <c>/dev/full</c>: a <c>-i</c> header line the open output refuses does
/// not stop the transfer, which then fails at its body or when the output is closed.
/// </summary>
[TestClass]
public sealed class IncludedHeaderLinesToAFullOutputTests
{
    private static readonly byte[] LongLine = Encoding.ASCII.GetBytes(new string('b', 5000) + "\r\n");

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task OutputFile_LineRefused_FailsWhenTheFileIsClosed(bool opensOnAnEarlierWrite)
    {
        await using DeferredOutputFileStream file = OutputFileOver(new FullStream { AcceptedWrites = opensOnAnEarlierWrite ? 1 : 0 });
        using IncludedHeaderLineStream headerLines = new(file);
        if (opensOnAnEarlierWrite)
        {
            await headerLines.WriteAsync("HTTP/1.1 200 OK\r\n"u8.ToArray());
        }

        await headerLines.WriteAsync(LongLine);
        TransferResult completed = await file.CompleteAsync(TransferResult.Success(0));

        Assert.AreEqual(CurlExitCode.WriteError, completed.ExitCode);
        Assert.AreSame(DeferredOutputFileStream.CloseFailureMessage, completed.ErrorMessage);
    }

    [TestMethod]
    public async Task OutputFile_ClosedByAFailedFlush_TakesNoNoticeOfALongLine()
    {
        MemoryStream closed = new();
        await using DeferredOutputFileStream file = OutputFileOver(closed);
        using IncludedHeaderLineStream headerLines = new(file);
        await headerLines.WriteAsync("HTTP/1.1 200 OK\r\n"u8.ToArray());
        await closed.DisposeAsync();

        await headerLines.WriteAsync(LongLine);

        Assert.AreEqual(CurlExitCode.WriteError, (await file.CompleteAsync(TransferResult.Success(0))).ExitCode);
    }

    [TestMethod]
    public async Task OutputFile_BodyRefused_StillThrows()
    {
        await using DeferredOutputFileStream file = OutputFileOver(new FullStream());

        OutputWriteFailedException failure = await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () => await file.WriteAsync(LongLine));
        Assert.AreEqual(0, failure.BytesAccepted);
    }

    [TestMethod]
    public async Task OutputFile_LongLineRefusedThenAShortBody_FailsWhenTheFileIsClosed()
    {
        await using DeferredOutputFileStream file = OutputFileOver(new FullStream());
        using IncludedHeaderLineStream headerLines = new(file);

        await headerLines.WriteAsync(LongLine);
        await file.WriteAsync("hi"u8.ToArray());

        Assert.AreSame(DeferredOutputFileStream.CloseFailureMessage, (await file.CompleteAsync(TransferResult.Success(2))).ErrorMessage);
    }

    [TestMethod]
    public async Task OutputFile_ShortLinesRefusedThenALongBody_TakesTheRoomLeft()
    {
        await using DeferredOutputFileStream file = OutputFileOver(new FullStream());
        using IncludedHeaderLineStream headerLines = new(file);

        await headerLines.WriteAsync(new byte[10]);
        OutputWriteFailedException failure = await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () => await file.WriteAsync(new byte[5000]));

        Assert.AreEqual(4086, failure.BytesAccepted);
    }

    [TestMethod]
    public async Task OutputFile_NoBufferAndABodyRefused_FailsTheWriteAndSaysClientReturnedError()
    {
        await using DeferredOutputFileStream file = OutputFileOver(new FullStream());
        file.StdioBuffer.IsUnbuffered = true;
        TransferResult handlersFailure = TransferResult.Failure(CurlExitCode.WriteError, "Failure writing output to destination, passed 2 returned 0");

        await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () => await file.WriteAsync("hi"u8.ToArray()));
        (TransferResult retried, _) = file.SettleRetriedAttempt(handlersFailure);

        Assert.AreEqual("client returned ERROR on write of 2 bytes", retried.ErrorMessage);
        Assert.AreEqual(handlersFailure, await file.CompleteAsync(handlersFailure));

        await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () => await file.WriteAsync("hey"u8.ToArray()));
        TransferResult completed = await file.CompleteAsync(handlersFailure);

        Assert.AreEqual(CurlExitCode.WriteError, completed.ExitCode);
        Assert.AreEqual("client returned ERROR on write of 3 bytes", completed.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OutputFile_RetriedAfterARefusedWrite_IsWholeOnlyWhenItCouldBeCutBack(bool canBeCut)
    {
        FullStream disk = new() { RefusesSetLength = !canBeCut };
        await using DeferredOutputFileStream file = OutputFileOver(disk);
        await file.WriteAsync("lost"u8.ToArray());

        disk.AcceptedWrites = 1;
        file.TruncateForRetry();
        await file.WriteAsync("kept"u8.ToArray());

        Assert.AreEqual(canBeCut, (await file.CompleteAsync(TransferResult.Success(4))).IsSuccess);
        Assert.AreEqual(canBeCut ? "kept" : string.Empty, Encoding.ASCII.GetString(disk.ToArray()));
    }

    [TestMethod]
    public async Task OutputFile_LineTakenAndFileClosed_Succeeds()
    {
        await using DeferredOutputFileStream file = OutputFileOver(new MemoryStream());
        using IncludedHeaderLineStream headerLines = new(file);

        await headerLines.WriteAsync(LongLine);

        Assert.IsTrue((await file.CompleteAsync(TransferResult.Success(0))).IsSuccess);
    }

    [TestMethod]
    public async Task StandardOutput_LongLineRefused_LeavesTheBufferEmptyForTheBody()
    {
        using StandardOutputFailureDeferringStream standardOutput = new(new FullStream());
        using IncludedHeaderLineStream headerLines = new(standardOutput);

        await headerLines.WriteAsync("HTTP/1.1 200 OK\r\n"u8.ToArray());
        await headerLines.WriteAsync(LongLine);
        await standardOutput.WriteAsync(new byte[4000]);

        Assert.IsTrue(standardOutput.HasWriteFailed);
    }

    [TestMethod]
    public async Task StandardOutput_ShortLinesRefused_TakeRoomInTheBuffer()
    {
        using StandardOutputFailureDeferringStream standardOutput = new(new FullStream());
        using IncludedHeaderLineStream headerLines = new(standardOutput);

        await headerLines.WriteAsync(new byte[96]);
        OutputWriteFailedException failure = await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(async () => await standardOutput.WriteAsync(new byte[5000]));

        Assert.AreEqual(4000, failure.BytesAccepted);
        standardOutput.ClearWriteFailure();
        Assert.IsFalse(standardOutput.HasWriteFailed);
    }

    [TestMethod]
    public async Task NoBuffer_FlushesAfterTheBodyAndNotAfterAHeaderLine()
    {
        WriteAndFlushRecordingStream inner = new();
        using FlushEachWriteStream noBuffer = new(inner);
        using IncludedHeaderLineStream headerLines = new(noBuffer);

        await headerLines.WriteAsync("a"u8.ToArray());
        headerLines.Write("b"u8.ToArray(), 0, 1);
        await noBuffer.WriteAsync("c"u8.ToArray());

        CollectionAssert.AreEqual(new[] { "write:a", "write:b", "write:c", "flush" }, inner.Events);
    }

    // A name holding an escaped byte is opened through openUnderRawBytes, which hands the stream the target.
    private static DeferredOutputFileStream OutputFileOver(Stream target) =>
        new(new InMemoryFileSystem(), "out\uDC80", FileWriteMode.Truncate, openUnderRawBytes: (_, _, _) => FileOpenResult.Opened(target, 0, null));
}
