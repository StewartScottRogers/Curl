using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-564 (BL-7047): a <c>--compressed</c> body whose coding stream ends early, though every byte its framing
/// declared arrived, fails with exit 61 and keeps the connection, as curl 8.24.0 does.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    // A gzip header and nothing after it.
    private const string CutGzip = "\x1f\x008b\x08\0\0\0\0\0\0\0";

    [TestMethod]
    [DataRow("Content-Length: 10\r\n\r\n" + CutGzip, true)]
    [DataRow("Connection: close\r\nContent-Length: 10\r\n\r\n" + CutGzip, false)]
    public async Task ExecuteAsync_GzipCutInAWholeBody_WritesCurlsLineAndKeepsAKeepAliveConnection(string rest, bool keptAlive)
    {
        ScriptedConnection connection = Connection("HTTP/1.1 200 OK\r\nContent-Encoding: gzip\r\n" + rest, 65536);
        RecordingTransferEvents events = new();

        TransferResult result = await Handler(QueueConnector.For(connection))
            .ExecuteAsync(ReuseContext(events, http: new Curl.Protocol.Abstractions.HttpRequestOptions { Compressed = true }));

        Assert.AreEqual(CurlExitCode.BadContentEncoding, result.ExitCode);
        CollectionAssert.Contains(events.Info, "Gzip stream ended before completion");
        Assert.AreEqual(
            keptAlive ? "Connection #0 to host 127.0.0.1:18977 left intact" : "closing connection #0",
            events.Info[^1]);
    }
}
