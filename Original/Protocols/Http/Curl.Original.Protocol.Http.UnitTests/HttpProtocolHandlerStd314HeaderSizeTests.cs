using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The header size and response code <c>-w</c> reports for a chunked body's trailers, a status line with a
/// carriage return in it, and empty lines before bytes refused as HTTP/0.9, as curl 8.23.0 measured
/// (outside review STD-314, BL-6448).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ChunkedBodyWithATrailer_CountsTheTrailerLineInTheHeaderSize()
    {
        TransferReport report = await ReportOfAsync("HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n4;ext=1\r\nbody\r\n0;x\r\nTrail: y\r\n\r\n", CurlExitCode.Ok);

        Assert.AreEqual(200, report.ResponseCode);
        Assert.AreEqual(4L, report.DownloadSize);
        Assert.AreEqual(57L, report.HeaderSize);
        Assert.AreEqual(1, report.TrailerCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_StatusLineWithACarriageReturn_FailsWithExit8AndReportsItsCode()
    {
        TransferReport report = await ReportOfAsync("HTTP/1.1 200 OK\rContent-Length: 4\r\r\nbody", CurlExitCode.WeirdServerReply);

        Assert.AreEqual(200, report.ResponseCode);
        Assert.AreEqual(0L, report.HeaderSize);
        Assert.IsEmpty(report.ResponseHeaders);
    }

    [TestMethod]
    public async Task ExecuteAsync_EmptyLinesBeforeTheStatusLine_FailsWithExit1AndCountsTheFirstOneInTheHeaderSize()
    {
        TransferReport report = await ReportOfAsync("\r\n\r\nHTTP/1.1 200 OK\r\nContent-Length: 4\r\n\r\nbody", CurlExitCode.UnsupportedProtocol, WholeLineChunkSizes);

        Assert.AreEqual(0, report.ResponseCode);
        Assert.AreEqual(2L, report.HeaderSize);
    }

    // Pinned for reads that bring the whole empty line; a one-byte read stops at the CR as HTTP/0.9 before the line is whole (not measured against curl).
    private static IEnumerable<int> WholeLineChunkSizes => ChunkSizes.Where(size => size >= 2);

    private async Task<TransferReport> ReportOfAsync(string response, CurlExitCode expectedExitCode, IEnumerable<int>? chunkSizes = null)
    {
        TransferReport? first = null;
        foreach (int chunkSize in chunkSizes ?? ChunkSizes)
        {
            MemoryStream output = new();
            TransferResult result = await Handler(QueueConnector.For(Connection(response, chunkSize)))
                .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("http://example.com/"), Output = output });

            Assert.AreEqual(expectedExitCode, result.ExitCode, $"Chunk size {chunkSize}");
            first ??= result.Report;
            Assert.AreEqual(first!.HeaderSize, result.Report!.HeaderSize, $"Chunk size {chunkSize}");
            Assert.AreEqual(first.ResponseCode, result.Report.ResponseCode, $"Chunk size {chunkSize}");
        }

        return first!;
    }
}
