using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-542: a reply that names <c>close</c> in its <c>Connection</c> header has its connection shut
/// down after the transfer, not kept for the next URL, as curl 8.24.0 does.
/// </summary>
[TestClass]
public sealed class FitnessStd542Tests
{
    [TestMethod]
    [DataRow("Connection: close")]
    [DataRow("connection:  CLOSE")]
    [DataRow("Connection: keep-alive, close")]
    public async Task ExecuteAsync_ReplyNamesConnectionClose_ShutsTheConnectionDown(string header)
    {
        ScriptedConnection server = Server(header);
        RecordingTransferEvents events = new();

        TransferResult result = await Execute(server, events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsFalse(server.IsMarkedReusable);
        CollectionAssert.Contains(events.Info.ToList(), "shutting down connection #0");
    }

    [TestMethod]
    [DataRow("Connection: keep-alive")]
    [DataRow("Connection: closed")]
    [DataRow("Proxy-Connection: close")]
    public async Task ExecuteAsync_ReplyDoesNotNameConnectionClose_KeepsTheConnection(string header)
    {
        ScriptedConnection server = Server(header);

        await Execute(server, new RecordingTransferEvents());

        Assert.IsTrue(server.IsMarkedReusable);
    }

    private static ScriptedConnection Server(string header) =>
        new(Encoding.Latin1.GetBytes($"RTSP/1.0 200 OK\r\nCSeq: 1\r\n{header}\r\nContent-Length: 5\r\n\r\nhello"));

    private static async Task<TransferResult> Execute(ScriptedConnection server, RecordingTransferEvents events)
    {
        RtspProtocolHandler handler = new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator());
        return await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("rtsp://127.0.0.1:47951/a"), Output = new MemoryStream(), Events = events });
    }
}
