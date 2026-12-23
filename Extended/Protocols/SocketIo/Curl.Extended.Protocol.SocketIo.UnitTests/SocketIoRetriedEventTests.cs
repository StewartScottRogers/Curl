using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extended.Protocol.SocketIo;

/// <summary>Events received are declared unrepeatable, so <c>--retry</c> keeps them and the repeat appends (ADR-1750).</summary>
[TestClass]
public sealed class SocketIoRetriedEventTests
{
    [TestMethod]
    public async Task ExecuteAsync_RetriedAfterAnEvent_KeepsItAndAppendsTheRepeatsEvents()
    {
        using RetriedOutputStream output = new();

        await ExecuteAsync(output, "42[\"first\"]");
        output.CutBackForRetry();
        await ExecuteAsync(output, "42[\"second\"]");

        Assert.AreEqual("[\"first\"]\n[\"second\"]\n", output.Text);
    }

    private static ValueTask<TransferResult> ExecuteAsync(Stream output, string eventPacket)
    {
        ScriptedConnection connection = new([
            .. ScriptedConnection.SwitchingProtocols(),
            .. ScriptedConnection.ServerFrame(WsOpcode.Text, "40{\"sid\":\"x\"}"),
            .. ScriptedConnection.ServerFrame(WsOpcode.Text, eventPacket)]);
        return new SocketIoProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), new ZeroRandomSource())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("socketio://h/"), Output = output });
    }
}
