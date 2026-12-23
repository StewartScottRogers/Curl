using System.Text;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extended.Protocol.SocketIo;

/// <summary>A connection cut with neither a WebSocket Close frame nor a disconnect ends with exit 8, not success (EXT-250, ADR-1749).</summary>
[TestClass]
public sealed class SocketIoCutConnectionTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "the connection closes between frames")]
    [DataRow(true, DisplayName = "the connection closes half way through a frame")]
    public async Task ExecuteAsync_ConnectionCutAfterAnEvent_KeepsTheEventAndFailsWithExit8(bool halfFrame)
    {
        byte[] last = halfFrame ? ScriptedConnection.ServerFrame(WsOpcode.Text, "42[\"second\",2]")[..6] : [];
        ScriptedConnection connection = new([
            .. ScriptedConnection.SwitchingProtocols(),
            .. ScriptedConnection.ServerFrame(WsOpcode.Text, "40{\"sid\":\"x\"}"),
            .. ScriptedConnection.ServerFrame(WsOpcode.Text, "42[\"first\",1]"),
            .. last]);
        MemoryStream output = new();

        TransferResult result = await new SocketIoProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), new ZeroRandomSource())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("socketio://h/"), Output = output });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Socket.IO server closed the connection without a WebSocket Close frame", result.ErrorMessage);
        Assert.AreEqual("[\"first\",1]\n", Encoding.UTF8.GetString(output.ToArray()));
    }
}
