using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-487 and STD-488 (BL-6907): <c>-v</c> of a new HTTP/1.x connection writes no <c>using HTTP/1.x</c> line, a head line
/// that starts with a carriage return ends with <c>Invalid header termination</c> as a <c>-v</c> line, and bytes refused
/// as HTTP/0.9 write the refusal once, before them, as curl 8.24.0 does (<c>curlimages/curl:8.24.0</c> against a loopback mock).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    private async Task<string[]> EventsAfterRequestSentAsync(string response)
    {
        RecordingTransferEvents events = new();
        Diagnostics.Arrange("response", OneLine(response));

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536, LoopbackGet)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(LoopbackUrl), Output = new MemoryStream(), Events = events });

        WriteResult(result);
        return [.. events.Events.SkipWhile(line => line != "* Request completely sent off").Skip(1)];
    }

    [TestMethod]
    public async Task ExecuteAsync_NewHttp1Connection_WritesNoUsingHttp1Line()
    {
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QueueConnector.For(Connection("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok", 65536, LoopbackGet)))
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(LoopbackUrl), Output = new MemoryStream(), Events = events });

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.DoesNotContain("using HTTP/1.x", events.Info);
        Assert.AreEqual("* Request completely sent off", events.Events.First(line => line.StartsWith('*')));
    }

    [TestMethod]
    public async Task ExecuteAsync_FirstLineCutOffAndRefusedAsHttp09_WritesTheRefusalOnceBeforeTheBytes()
    {
        string[] lines = await EventsAfterRequestSentAsync("hello world");

        CollectionAssert.AreEqual(new[] { "* Received HTTP/0.9 when not allowed", "< hello world", "* closing connection #0" }, lines);
    }

    [TestMethod]
    public async Task ExecuteAsync_WholeLineRefusedAsHttp09_WritesTheRefusalOnceBeforeTheLine()
    {
        string[] lines = await EventsAfterRequestSentAsync("garbage\r\n\r\n");

        CollectionAssert.AreEqual(new[] { "* Received HTTP/0.9 when not allowed", "< garbage\r\n", "* Invalid response header", "* closing connection #0" }, lines);
    }

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\n\rX-Bad: 1\r\nContent-Length: 2\r\n\r\nok", new[] { "< HTTP/1.1 200 OK\r\n" }, DisplayName = "carriage return then a header")]
    [DataRow("HTTP/1.1 200 OK\r\nX-A: 1\r\n\r\r\nContent-Length: 2\r\n\r\nok", new[] { "< HTTP/1.1 200 OK\r\n", "< X-A: 1\r\n" }, DisplayName = "a lone carriage return after a header")]
    public async Task ExecuteAsync_HeaderLineStartingWithCarriageReturn_WritesInvalidHeaderTerminationBeforeTheClose(string response, string[] headLines)
    {
        string[] lines = await EventsAfterRequestSentAsync(response);

        CollectionAssert.AreEqual(headLines.Concat(new[] { "* Invalid header termination", "* closing connection #0" }).ToArray(), lines);
    }
}
