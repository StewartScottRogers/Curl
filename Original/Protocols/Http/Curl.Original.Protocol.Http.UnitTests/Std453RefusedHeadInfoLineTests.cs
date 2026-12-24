using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-453: a response head, chunked trailer or content encoding curl refuses is also a <c>-v</c> line of its own,
/// written by <c>failf</c> just before the connection's end, as curl 8.23.0 prints it (measured).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nNoColonHere\r\nContent-Length: 2\r\n\r\nok", "", "Header without colon", DisplayName = "Header without colon")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nContent-Length: 3\r\n\r\nokk", "", "Invalid Content-Length: value", DisplayName = "Two Content-Length values")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: -1\r\n\r\nokk", "", "Invalid Content-Length: value", DisplayName = "Negative Content-Length")]
    [DataRow("HTTP/1.2 200 OK\r\nContent-Length: 2\r\n\r\nok", "", "Unsupported HTTP/1 subversion in response", DisplayName = "HTTP/1.2")]
    [DataRow("HTTP/1.1 099 Low\r\nContent-Length: 2\r\n\r\nok", "", "Unsupported response code in HTTP response", DisplayName = "Code below 100")]
    [DataRow("HTTP/1.1 200 OK\r\nX: a\0b\r\nContent-Length: 2\r\n\r\nok", "", "NUL byte in header", DisplayName = "NUL byte")]
    [DataRow("HTTP/1.1 301 M\r\nLocation: /a\r\nLocation: /b\r\nContent-Length: 0\r\n\r\n", "", "Multiple Location headers", DisplayName = "Two Locations")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Encoding: xx\r\nContent-Length: 2\r\n\r\nok", "--compressed", "Unrecognized content encoding type", DisplayName = "Unrecognized encoding")]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Encoding: gzip, gzip, gzip, gzip, gzip, gzip\r\nContent-Length: 2\r\n\r\nok", "--compressed", "Reject response exceeding limit of 5 content encodings", DisplayName = "Six encodings")]
    public async Task ExecuteAsync_RefusedHead_ReportsTheFailureAsAnInfoLine(string response, string option, string expectedInfoLine)
    {
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536)))
            .ExecuteAsync(InfoContext(events, compressed: option == "--compressed"));

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(expectedInfoLine, result.ErrorMessage);
        Assert.AreEqual(1, events.Info.Count(line => line == expectedInfoLine));
    }

    [TestMethod]
    public async Task ExecuteAsync_ChunkedTrailerWithoutColon_ReportsTheTrailerAndTheMalformedEncoding()
    {
        RecordingTransferEvents events = new();
        const string response = "HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n2\r\nok\r\n0\r\nT-A: x\r\n y\r\n\r\n";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536)))
            .ExecuteAsync(InfoContext(events, compressed: false));

        Assert.AreEqual("Header without colon", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Header without colon", "Malformed encoding found in chunked-encoding" },
            events.Info.Where(line => line is "Header without colon" or "Malformed encoding found in chunked-encoding").ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_HeadOverTheSizeLimit_ReportsTheLimitAsAnInfoLine()
    {
        RecordingTransferEvents events = new();
        string response = "HTTP/1.1 200 OK\r\n" + string.Concat(Enumerable.Range(0, 306).Select(index => $"X{index:D3}: {new string('a', 1000)}\r\n")) + "Content-Length: 2\r\n\r\nok";

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536)))
            .ExecuteAsync(InfoContext(events, compressed: false));

        Assert.StartsWith("Too large response headers: ", result.ErrorMessage);
        Assert.Contains(result.ErrorMessage!, events.Info);
    }

    private static TransferContext InfoContext(RecordingTransferEvents events, bool compressed) =>
        new()
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions { Compressed = compressed },
        };
}
