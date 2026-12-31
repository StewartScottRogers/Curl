using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// The data events <c>-v</c> and <c>--trace</c> show for a chunked request body (measured with curl 8.24.0
/// through <c>Record-CurlExchange.ps1</c>, BL-7669).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ChunkedBodyOfKnownLength_ReportsItsLastChunkAndTheClosingChunkAsOneEvent()
    {
        // curl -v -H "Transfer-Encoding: chunked" -d abc: "} [13 bytes data]"
        List<string> sent = await DataSentByAsync(new BytesBody("abc"u8.ToArray(), "application/x-www-form-urlencoded"));

        CollectionAssert.AreEqual(new[] { "} 3\r\nabc\r\n0\r\n\r\n" }, sent);
    }

    [TestMethod]
    public async Task ExecuteAsync_ChunkedStreamOfUnknownLength_ReportsTheClosingChunkByItself()
    {
        // echo abc| curl --trace-ascii - -T -: the piece, then 5 bytes
        List<string> sent = await DataSentByAsync(new StreamBody(new MemoryStream("abc"u8.ToArray()), null, "application/octet-stream"));

        CollectionAssert.AreEqual(new[] { "} 3\r\nabc\r\n", "} 0\r\n\r\n" }, sent);
    }

    private async Task<List<string>> DataSentByAsync(HttpRequestBody body)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse(LoopbackUrl),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions { Body = body, Headers = ["Transfer-Encoding: chunked", "Expect:"] },
        };
        ScriptedConnection connection = new("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray(), 65536);

        TransferResult result = await Handler(QueueConnector.For(connection)).ExecuteAsync(context);

        WriteResult(result);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        return [.. events.Events.Where(line => line.StartsWith("} ", StringComparison.Ordinal))];
    }
}
