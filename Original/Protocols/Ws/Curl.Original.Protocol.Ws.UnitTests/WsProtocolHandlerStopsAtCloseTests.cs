using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Original.Protocol.Ws.Fakes;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins BL-6884 (fitness finding STD-477): curl 8.24.0 stops receiving once a close frame is decoded, so a server
/// that sends CLOSE and keeps the connection open no longer leaves the transfer waiting for the TCP close.
/// </summary>
[TestClass]
public sealed class WsProtocolHandlerStopsAtCloseTests
{
    private const string Head101 =
        "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: x\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ExecuteAsync_CloseInALaterRead_EndsWithoutReadingOnAndWritesNothingAfterIt()
    {
        var diagnostics = Curl.Testing.TestDiagnostics.For(TestContext);
        var connection = new ScriptedConnection(
            Encoding.Latin1.GetBytes(Head101 + "\x81\x02hi"),
            Encoding.Latin1.GetBytes("\x88\x02\x03\xe8"),
            Encoding.Latin1.GetBytes("\x81\x05later"));
        var output = new MemoryStream();
        diagnostics.Arrange("script", "101 + text, then close, then a text frame that must stay unread");

        TransferResult result = await new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection)), new RecordingAuthenticator(), new FixedRandomSource())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("ws://127.0.0.1:47901/chat"), Output = output });

        int unread = await connection.ReadAsync(new byte[16], CancellationToken.None);
        diagnostics.Act("result", $"{result.ExitCode} output {Encoding.Latin1.GetString(output.ToArray())}; unread {unread}");
        diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hi\x03\xe8", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(7, unread);
    }
}
