using System.Text;
using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// A header continued on further lines is one header everywhere: <c>-D</c>, <c>-v</c> and
/// <c>%{size_header}</c> (measured with curl 8.24.0, BL-7051, fitness finding STD-573).
/// </summary>
[TestClass]
public sealed class WsFoldedHeaderTests
{
    private const string Upgrade = "HTTP/1.1 101 S\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(Upgrade + "X: a\r\n b\r\n\r\n", Upgrade + "X: a b\r\n\r\n")]
    [DataRow(Upgrade + "X: a\r\n\tb  \r\n  c\r\nY:\r\n d\r\n\r\n", Upgrade + "X: a b c\r\nY: d\r\n\r\n")]
    [DataRow("HTTP/1.1 103 E\r\nX: a\r\n b\r\n\r\nHTTP/1.1 101 S\r\nZ: 1\r\n \r\n\r\n", "HTTP/1.1 103 E\r\nX: a b\r\n\r\nHTTP/1.1 101 S\r\nZ: 1 \r\n\r\n")]
    public async Task ExecuteAsync_ContinuationLines_WriteTheHeadUnfolded(string reply, string written)
    {
        var diagnostics = TestDiagnostics.For(TestContext);
        diagnostics.Arrange("server reply", reply.Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal));
        var headers = new MemoryStream();
        var handler = new WsProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Encoding.Latin1.GetBytes(reply + "\x88\x00")), null)),
            new RecordingAuthenticator(),
            new FixedRandomSource());

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("ws://127.0.0.1:47932/p"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
        });

        string actual = Encoding.Latin1.GetString(headers.ToArray());
        diagnostics.Assert("headers", written, actual);
        Assert.AreEqual(written, actual);
        Assert.AreEqual(written.Length, result.Report!.HeaderSize);
    }
}
