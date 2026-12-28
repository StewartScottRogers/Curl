using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// What <c>%{num_headers}</c> counts after a tunnel was opened and the server then sent no whole status
/// line: the CONNECT reply's header lines (curl 8.24.0 measured on 2026-12-28, BL-7519).
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    [DataRow("", 2)]
    [DataRow("HTTP/1.1 200 O", 2)]
    [DataRow("HTTP/1.1 200 OK\r\n", 0)]
    [DataRow("HTTP/1.1 100 Continue\r\n\r\n", 0)]
    public async Task ExecuteAsync_ServerStopsAfterTheTunnelOpened_CountsTheConnectReplysHeadersUntilAStatusLine(string response, int expected)
    {
        Diagnostics.Arrange("connect reply headers stored", 2);
        Diagnostics.Arrange("response before the close", OneLine(response));
        QueueConnector connector = new(ConnectResult.Connected(Connection(response, 65536), null, connectReplyHeadersStored: 2));

        TransferResult result = await Handler(connector)
            .ExecuteAsync(StoredHeadersContext(new MemoryStream(), new MemoryStream(), NoTransferEvents.Instance, storedBefore: 0));

        WriteResult(result);
        Diagnostics.Assert("num_headers", expected, result.Report?.HeaderCount);
        Assert.AreEqual(expected, result.Report!.HeaderCount);
    }
}
