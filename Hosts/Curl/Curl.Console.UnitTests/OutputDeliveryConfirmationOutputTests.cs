using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>
/// Pins how the tool's outputs answer a flush that asks for confirmed delivery (ADR-1688, EXT-218): standard output
/// and an <c>-o</c> file throw once a written byte is lost, though their ordinary flushes stay silent about it.
/// </summary>
[TestClass]
public sealed class OutputDeliveryConfirmationOutputTests
{
    [TestMethod]
    public async Task StandardOutput_WriteFailedInTheStdioBuffer_ThrowsOnlyForAConfirmingFlushThroughAWrapper()
    {
        using var standardOutput = new StandardOutputFailureDeferringStream(new ClosedStandardOutputStream());
        using var wrapper = new FlushEachWriteStream(standardOutput);

        await wrapper.WriteAsync("abc"u8.ToArray());
        await wrapper.FlushAsync(CancellationToken.None);

        await Assert.ThrowsExactlyAsync<OutputWriteFailedException>(
            () => OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(wrapper, CancellationToken.None));
    }

    [TestMethod]
    public async Task StandardOutput_NothingLost_Confirms()
    {
        using var target = new MemoryStream();
        using var standardOutput = new StandardOutputFailureDeferringStream(target);

        await standardOutput.WriteAsync("abc"u8.ToArray());
        await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(standardOutput, CancellationToken.None);

        Assert.IsFalse(standardOutput.HasWriteFailed);
    }

    [TestMethod]
    public async Task OutputFile_FlushAfterAWriteFailed_ThrowsForAConfirmingFlush()
    {
        await using var file = OutputFileOver(new FailingFirstFlushStream());

        await file.WriteAsync("abc"u8.ToArray());
        await file.FlushAsync(CancellationToken.None);

        await Assert.ThrowsExactlyAsync<IOException>(
            () => OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(file, CancellationToken.None));
    }

    [TestMethod]
    public async Task OutputFile_ClosedByAFailedFlush_ThrowsForAConfirmingFlush()
    {
        var target = new MemoryStream();
        await using var file = OutputFileOver(target);
        await file.WriteAsync("abc"u8.ToArray());
        await target.DisposeAsync();

        await file.FlushAsync(CancellationToken.None);

        await Assert.ThrowsExactlyAsync<IOException>(
            () => OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(file, CancellationToken.None));
    }

    [TestMethod]
    public async Task OutputFile_EveryByteTaken_Confirms()
    {
        var target = new MemoryStream();
        await using var file = OutputFileOver(target);

        await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(file, CancellationToken.None);
        await file.WriteAsync("abc"u8.ToArray());
        await OutputDeliveryConfirmation.FlushConfirmingDeliveryAsync(file, CancellationToken.None);

        CollectionAssert.AreEqual("abc"u8.ToArray(), target.ToArray());
    }

    // A name holding an escaped byte is opened through openUnderRawBytes, which hands the stream the target.
    private static DeferredOutputFileStream OutputFileOver(Stream target) =>
        new(new InMemoryFileSystem(), "out\uDC80", FileWriteMode.Truncate, openUnderRawBytes: (_, _, _) => FileOpenResult.Opened(target, 0, null));

    /// <summary>A file whose first flush fails and whose later ones succeed, the failed bytes gone.</summary>
    private sealed class FailingFirstFlushStream : MemoryStream
    {
        private bool hasFailed;

        public override void Flush()
        {
            if (hasFailed)
            {
                return;
            }

            hasFailed = true;
            throw new IOException("No space left on device.");
        }
    }
}
