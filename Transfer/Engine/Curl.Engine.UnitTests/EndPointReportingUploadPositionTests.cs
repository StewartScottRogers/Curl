using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Checks that an upload read from an unseekable stream, standard input as <c>-T -</c>, reports the bytes
/// the handler read as <c>%{size_upload}</c> (EXT-139).
/// </summary>
[TestClass]
public sealed class EndPointReportingUploadPositionTests
{
    [TestMethod]
    public async Task ExecuteAsync_UnseekableUploadRead_ReportsTheBytesRead()
    {
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("redis", async context =>
            {
                byte[] buffer = new byte[64];
                _ = await context.Upload!.ReadAsync(buffer);
                return TransferResult.Success(0);
            }),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(new ReadCountingStream(new UnseekableStream(new byte[20]))));

        Assert.AreEqual(20, result.Report!.UploadSize);
    }

    [TestMethod]
    public void Read_EveryOverload_CountsTheBytesAndPassesThemOn()
    {
        using ReadCountingStream stream = new(new UnseekableStream([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]));
        byte[] buffer = new byte[4];

        Assert.AreEqual(4, stream.Read(buffer, 0, 4));
        Assert.AreEqual(2, stream.Read(buffer.AsSpan(0, 2)));
        Assert.AreEqual(3, stream.ReadAsync(buffer, 0, 3, CancellationToken.None).GetAwaiter().GetResult());
        Assert.AreEqual(1, stream.ReadAsync(buffer.AsMemory(0, 1)).AsTask().GetAwaiter().GetResult());
        Assert.AreEqual(0, stream.Read(buffer, 0, 4));

        Assert.AreEqual(10, stream.BytesRead);
        Assert.AreEqual(10, buffer[0]);
    }

    [TestMethod]
    public void Stream_Properties_ReflectTheInnerStream()
    {
        using ReadCountingStream unseekable = new(new UnseekableStream(new byte[3]));
        using ReadCountingStream seekable = new(new MemoryStream([1, 2, 3, 4]));

        Assert.IsTrue(unseekable.CanRead);
        Assert.IsFalse(unseekable.CanSeek);
        Assert.IsFalse(unseekable.CanWrite);
        Assert.IsTrue(seekable.CanSeek);
        Assert.AreEqual(4, seekable.Length);
        Assert.AreEqual(1, seekable.Seek(1, SeekOrigin.Begin));
        Assert.AreEqual(1, seekable.Position);
        seekable.Position = 2;
        Assert.AreEqual(2, seekable.Position);
        seekable.Flush();
        Assert.ThrowsExactly<NotSupportedException>(() => seekable.SetLength(1));
        Assert.ThrowsExactly<NotSupportedException>(() => seekable.Write([1], 0, 1));
    }

    private static TransferContext ContextOf(Stream upload) => new()
    {
        Url = CurlUrl.Parse("redis://127.0.0.1/SET/k"),
        Output = new MemoryStream(),
        TimeProvider = new ManualTimeProvider(),
        Upload = upload,
    };

    /// <summary>A stream that cannot seek, as standard input piped in is.</summary>
    private sealed class UnseekableStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override bool CanSeek => false;
    }
}
