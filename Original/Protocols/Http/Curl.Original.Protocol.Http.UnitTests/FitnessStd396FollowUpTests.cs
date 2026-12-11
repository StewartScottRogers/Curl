using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-396 follow-up (BL-6676): <c>-v</c> of an HTTP/0.9 refusal of a first line cut off before its line feed, and of
/// one after a 1xx head, writes the lines curl 8.23.0 writes (<c>Record-CurlExchange.ps1</c>, System32 curl.exe).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private async Task<(TransferResult Result, string[] Lines)> RunRefusedReplyAsync(string response, string firstLineStart)
    {
        RecordingTransferEvents events = new();
        Diagnostics.Arrange("response", OneLine(response));

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, LoopbackGet)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(LoopbackUrl), Output = new MemoryStream(), Events = events });

        WriteResult(result);
        return (result, [.. events.Events.SkipWhile(line => !line.StartsWith(firstLineStart, StringComparison.Ordinal)).Take(3)]);
    }

    [TestMethod]
    public async Task ExecuteAsync_FirstLineCutOffAndRefusedAsHttp09_ReportsRefusalAndLineWithoutLineEndingOrInvalidResponseHeader()
    {
        (TransferResult result, string[] lines) = await RunRefusedReplyAsync("HELLO", "* Received");

        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "* Received HTTP/0.9 when not allowed", "< HELLO" }, lines.Take(2).ToArray());
        Assert.IsFalse(lines.Skip(2).Any(line => line.Contains("Invalid response header", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_LineAfterInterimHeadRefusedAsHttp09_ReportsInvalidStatusLineLineAndInvalidResponseHeader()
    {
        (TransferResult result, string[] lines) = await RunRefusedReplyAsync("HTTP/1.1 100 Continue\r\n\r\nHELLO\r\n", "* Invalid status line");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "* Invalid status line", "< HELLO\r\n", "* Invalid response header" }, lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_CutOffLineAfterInterimHeadRefusedAsHttp09_ReportsInvalidStatusLineAndLineWithoutLineEnding()
    {
        (TransferResult result, string[] lines) = await RunRefusedReplyAsync("HTTP/1.1 100 Continue\r\n\r\nHELLO", "* Invalid status line");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "* Invalid status line", "< HELLO" }, lines.Take(2).ToArray());
        Assert.IsFalse(lines.Skip(2).Any(line => line.Contains("Invalid response header", StringComparison.Ordinal)));
    }
}
