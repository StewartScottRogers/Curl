using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// The headers <c>%header{}</c> and <c>%{header_json}</c> show for a ws upgrade, measured with curl 8.24.0 on
/// 2026-12-27 (BL-7505): those of a refused reply's final head, whole or cut short, and none of a <c>101</c>'s,
/// which count only towards <c>%{num_headers}</c>.
/// </summary>
[TestClass]
public sealed class WsRefusedUpgradeHeaderTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow("HTTP/1.1 200 OK\r\nX: ab\r\nContent-Length: 0\r\n\r\n", "X,Content-Length", 2)]
    [DataRow("HTTP/1.1 100 Continue\r\nI: i\r\n\r\nHTTP/1.1 404 No\r\nX: ab\r\n\r\n", "X", 1)]
    [DataRow("HTTP/1.1 200 OK\r\nX: ab\r\n", "X", 1)]
    [DataRow("HTTP/1.1 200 OK\r\nX: ab\r\nbad\r\n\r\n", "X", 1)]
    [DataRow("HTTP/1.1 200 OK\r\nX: ab\r\nContent-Length: z\r\n\r\n", "X", 1)]
    [DataRow("HTTP/1.1 101 Switching Protocols\r\nX: ab\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n", "", 3)]
    public async Task ExecuteAsync_UpgradeReply_ReportsTheHeadersCurlShows(string reply, string names, int headerCount)
    {
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply)), null, connectionNumber: 0)),
            new RecordingAuthenticator(),
            new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47933/a"),
            Output = new MemoryStream(),
            HeaderOutput = new MemoryStream(),
            Events = new RecordingTransferEvents(),
        });

        string shown = string.Join(',', result.Report!.ResponseHeaders.Select(header => header.Key));
        Diagnostics.Assert("header names", names, shown);
        Assert.AreEqual(names, shown);
        Assert.AreEqual(headerCount, result.Report.HeaderCount);
    }
}
