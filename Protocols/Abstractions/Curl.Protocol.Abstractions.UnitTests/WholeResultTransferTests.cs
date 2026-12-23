namespace Curl.Protocol.Abstractions;

/// <summary>A scheme that transfers only whole results refuses <c>-r</c> and <c>-C</c> and holds to <c>--max-filesize</c> (EXT-246).</summary>
[TestClass]
public sealed class WholeResultTransferTests
{
    private static readonly byte[] Ten = "0123456789"u8.ToArray();

    [TestMethod]
    [DataRow(true, false, "-r/--range")]
    [DataRow(false, true, "-r/--range")]
    public async Task RunAsync_ARange_IsRefusedWithExit4BeforeTheTransfer(bool parsed, bool text, string option) =>
        await AssertRefusedAsync(new TransferContext { Url = Url, Output = new MemoryStream(), Range = parsed ? ByteRange.Bounded(2, 4) : null, RangeText = text ? "2-4" : null }, option);

    [TestMethod]
    public async Task RunAsync_AResumeFromAnOffset_IsRefusedWithExit4BeforeTheTransfer() =>
        await AssertRefusedAsync(new TransferContext { Url = Url, Output = new MemoryStream(), ResumeFrom = 5 }, "-C/--continue-at");

    [TestMethod]
    public async Task RunAsync_AResumeFromAnUnknownOffset_IsRefusedWithExit4BeforeTheTransfer() =>
        await AssertRefusedAsync(new TransferContext { Url = Url, Output = new MemoryStream(), ResumeUploadFromUnknownOffset = true }, "-C/--continue-at");

    [TestMethod]
    [DataRow(null)]
    [DataRow(0L)]
    public async Task RunAsync_WithoutALimit_GivesTheTransferItsOwnOutput(long? limit)
    {
        MemoryStream output = new();
        Stream? given = null;

        TransferResult result = await WholeResultTransfer.RunAsync(
            new TransferContext { Url = Url, Output = output, MaxFileSize = limit, ResumeFrom = 0 },
            stream =>
            {
                given = stream;
                return ValueTask.FromResult(TransferResult.Success(0));
            });

        Assert.AreSame(output, given);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task RunAsync_AResultUpToTheLimit_IsWritten()
    {
        MemoryStream output = new();

        TransferResult result = await WholeResultTransfer.RunAsync(
            new TransferContext { Url = Url, Output = output, MaxFileSize = 10 },
            async stream =>
            {
                await stream.WriteAsync(Ten.AsMemory(0, 4));
                stream.Write(Ten, 4, 6);
                await stream.FlushAsync(CancellationToken.None);
                stream.Flush();
                return TransferResult.Success(10);
            });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(Ten, output.ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RunAsync_AResultPastTheLimit_EndsWithExit63AndTheRefusedWriteUnwritten(bool handlerCatches)
    {
        MemoryStream output = new();
        TransferReport report = new() { UploadSize = 3 };

        TransferResult result = await WholeResultTransfer.RunAsync(
            new TransferContext { Url = Url, Output = output, MaxFileSize = 4 },
            async stream =>
            {
                await stream.WriteAsync(Ten.AsMemory(0, 2));
                try
                {
                    await stream.WriteAsync(Ten);
                }
                catch (IOException) when (handlerCatches)
                {
                }

                return new TransferResult(CurlExitCode.WriteError, 2, "write failed") { Report = report };
            });

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual("Maximum file size exceeded", result.ErrorMessage);
        Assert.AreEqual(2L, result.BytesTransferred);
        Assert.AreEqual(2L, output.Length);
        Assert.AreEqual(handlerCatches ? report : null, result.Report);
    }

    [TestMethod]
    public async Task RunAsync_AnotherIOException_IsNotTakenForTheLimit() =>
        await Assert.ThrowsExactlyAsync<IOException>(async () =>
            await WholeResultTransfer.RunAsync(new TransferContext { Url = Url, Output = new MemoryStream(), MaxFileSize = 4 }, _ => throw new IOException("broken")));

    [TestMethod]
    public async Task RunAsync_TheLimitedOutput_IsWriteOnly()
    {
        await WholeResultTransfer.RunAsync(
            new TransferContext { Url = Url, Output = new MemoryStream(), MaxFileSize = 4 },
            stream =>
            {
                Assert.IsFalse(stream.CanRead);
                Assert.IsFalse(stream.CanSeek);
                Assert.IsTrue(stream.CanWrite);
                Assert.ThrowsExactly<NotSupportedException>(() => _ = stream.Length);
                Assert.ThrowsExactly<NotSupportedException>(() => _ = stream.Position);
                Assert.ThrowsExactly<NotSupportedException>(() => stream.Position = 0);
                Assert.ThrowsExactly<NotSupportedException>(() => _ = stream.Read(new byte[1], 0, 1));
                Assert.ThrowsExactly<NotSupportedException>(() => stream.Seek(0, SeekOrigin.Begin));
                Assert.ThrowsExactly<NotSupportedException>(() => stream.SetLength(0));
                return ValueTask.FromResult(TransferResult.Success(0));
            });
    }

    [TestMethod]
    [DataRow(5L, "11", CurlExitCode.FilesizeExceeded)]
    [DataRow(5L, "5", CurlExitCode.Ok)]
    [DataRow(5L, null, CurlExitCode.Ok)]
    [DataRow(5L, "-1", CurlExitCode.Ok)]
    [DataRow(null, "11", CurlExitCode.Ok)]
    public async Task RunWithinMaxFileSizeAsync_ADeclaredLength_IsRefusedOnlyWhenItPassesTheLimit(long? limit, string? contentLength, CurlExitCode expected)
    {
        TransferContext context = new() { Url = Url, Output = new MemoryStream(), MaxFileSize = limit, ResumeFrom = 3 };

        TransferResult result = await WholeResultTransfer.RunWithinMaxFileSizeAsync(
            context,
            context.Output,
            stream =>
            {
                WholeResultTransfer.RefuseDeclaredLength(stream, contentLength);
                return ValueTask.FromResult(TransferResult.Success(0));
            },
            failure => failure with { Report = new() { UploadSize = 7 } });

        Assert.AreEqual(expected, result.ExitCode);
        Assert.AreEqual(expected == CurlExitCode.Ok ? null : 7, result.Report?.UploadSize);
    }

    private static readonly CurlUrl Url = CurlUrl.Parse("redis://h/0/GET/k");

    private static async ValueTask AssertRefusedAsync(TransferContext context, string option)
    {
        TransferResult result = await WholeResultTransfer.RunAsync(context, _ => throw new AssertFailedException("the transfer ran"));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual($"redis:// does not support {option}; it transfers only whole results", result.ErrorMessage);
    }
}
