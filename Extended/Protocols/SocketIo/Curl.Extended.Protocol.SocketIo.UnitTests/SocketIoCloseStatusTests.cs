using System.Buffers.Binary;
using System.Text;
using Curl.Protocol.Abstractions;
using Curl.WebSocket;

namespace Curl.Extended.Protocol.SocketIo;

/// <summary>A WebSocket Close frame ends the stream normally only with status 1000, 1001 or none (EXT-250, BL-7281, ADR-1884).</summary>
[TestClass]
public sealed class SocketIoCloseStatusTests
{
    [TestMethod]
    [DataRow(1000)]
    [DataRow(1001)]
    [DataRow(null, DisplayName = "no status")]
    public async Task ExecuteAsync_ANormalCloseAfterAnEvent_Succeeds(int? status)
    {
        TransferResult result = await RunAsync(connected: true, status, new MemoryStream());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow(1011, true)]
    [DataRow(1008, true)]
    [DataRow(1002, false)]
    public async Task ExecuteAsync_AnyOtherCloseStatus_KeepsTheEventsAndFailsNamingIt(int status, bool connected)
    {
        MemoryStream output = new();

        TransferResult result = await RunAsync(connected, status, output);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual($"Socket.IO server closed the WebSocket with status {status}", result.ErrorMessage);
        Assert.AreEqual(connected ? "[\"first\",1]\n" : string.Empty, Encoding.UTF8.GetString(output.ToArray()));
    }

    private static async Task<TransferResult> RunAsync(bool connected, int? status, MemoryStream output)
    {
        byte[] payload = [];
        if (status is { } code)
        {
            payload = new byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(payload, (ushort)code);
        }

        // An unmasked, final Close frame.
        byte[] close = [0x88, (byte)payload.Length, .. payload];
        byte[] events = connected
            ? [.. ScriptedConnection.ServerFrame(WsOpcode.Text, "40{\"sid\":\"x\"}"), .. ScriptedConnection.ServerFrame(WsOpcode.Text, "42[\"first\",1]")]
            : [];
        ScriptedConnection connection = new([.. ScriptedConnection.SwitchingProtocols(), .. events, .. close]);

        return await new SocketIoProtocolHandler(new ScriptedConnector(ConnectResult.Connected(connection)), new ZeroRandomSource())
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("socketio://h/"), Output = output });
    }
}
