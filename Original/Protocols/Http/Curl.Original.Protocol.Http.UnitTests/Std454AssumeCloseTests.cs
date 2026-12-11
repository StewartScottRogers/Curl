using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-454: a status line naming HTTP/2 or HTTP/3 over an HTTP/1.x connection is taken as HTTP/1.0 and says so with
/// <c>HTTP 1.0, assume close after body</c>, as curl 8.23.0 does (measured).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("HTTP/2.0 200 OK\r\nContent-Length: 2\r\n\r\nok", true)]
    [DataRow("HTTP/1.0 200 OK\r\nContent-Length: 2\r\n\r\nok", true)]
    [DataRow("HTTP/1.1 200 OK\r\nContent-Length: 2\r\n\r\nok", false)]
    public async Task ExecuteAsync_StatusLineTakenAsHttp10_ReportsAssumeCloseAfterBody(string response, bool reportsLine)
    {
        RecordingTransferEvents events = new();
        TransferContext context = new() { Url = CurlUrl.Parse("http://example.com/"), Output = new MemoryStream(), Events = events, Http = new HttpRequestOptions() };

        TransferResult result = await Handler(QueueConnector.For(Connection(response, 65536))).ExecuteAsync(context);

        Assert.IsTrue(result.IsSuccess, result.ErrorMessage);
        Assert.AreEqual(reportsLine, events.Info.Contains("HTTP 1.0, assume close after body"));
    }
}
