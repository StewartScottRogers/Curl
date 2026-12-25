using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketExtendedConnect.Http2;
using Curl.Extension.WebSocketExtendedConnect.UnitTests.Http3;
using Curl.Http2;
using Curl.Protocol.Abstractions;
using static Curl.Extension.WebSocketExtendedConnect.Http2.ScriptedServerFrames;
using InMemoryMultiplexedConnection = Curl.Extension.WebSocketExtendedConnect.UnitTests.Http3.InMemoryMultiplexedConnection;

namespace Curl.Extension.WebSocketExtendedConnect.Option;

/// <summary>
/// Fitness finding EXT-292 (BL-7184): <c>--ws-extended-connect</c> fails with exit 56 when the server ends its stream inside a
/// message (inside a frame, or between the fragments of one), and still succeeds when it ends between messages.
/// </summary>
[TestClass]
public sealed class FitnessExt292Tests
{
    [TestMethod]
    [DataRow("h2", new byte[] { 0x82, 50, 1 }, 1, DisplayName = "h2, payload cut short")]
    [DataRow("h2", new byte[] { 0x82, 50 }, 0, DisplayName = "h2, no payload after the head")]
    [DataRow("h2", new byte[] { 0x82 }, 0, DisplayName = "h2, head cut short")]
    [DataRow("h2", new byte[] { 0x01, 1, 65, 0x89, 0 }, 1, DisplayName = "h2, fragmented message with no final fragment")]
    [DataRow("h3", new byte[] { 0x82, 50, 1 }, 1, DisplayName = "h3, payload cut short")]
    [DataRow("h3", new byte[] { 0x82 }, 0, DisplayName = "h3, head cut short")]
    [DataRow("h3", new byte[] { 0x01, 1, 65 }, 1, DisplayName = "h3, fragmented message with no final fragment")]
    public async Task ExecuteAsync_StreamEndsInsideAMessage_FailsWithReceiveErrorAfterWritingWhatArrived(string version, byte[] received, int written)
    {
        (TransferResult result, byte[] output) = await ReceiveThenEndAsync(version, received);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("[WS] the stream ended inside a message", result.ErrorMessage);
        Assert.HasCount(written, output);
    }

    [TestMethod]
    [DataRow("h2", new byte[] { 0x82, 1, 65 }, DisplayName = "h2, whole message")]
    [DataRow("h2", new byte[] { 0x01, 0, 0x89, 0, 0x80, 1, 65 }, DisplayName = "h2, finished fragmented message")]
    [DataRow("h3", new byte[] { 0x82, 1, 65 }, DisplayName = "h3, whole message")]
    public async Task ExecuteAsync_StreamEndsBetweenMessages_Succeeds(string version, byte[] received)
    {
        (TransferResult result, byte[] output) = await ReceiveThenEndAsync(version, received);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.HasCount(1, output);
    }

    private static async Task<(TransferResult Result, byte[] Output)> ReceiveThenEndAsync(string version, byte[] received)
    {
        ScriptedConnector connector;
        if (version == "h2")
        {
            ScriptedServerStream server = new(ServerSettings(EnableConnectProtocol), Response("200"), ServerData(received, isEndStream: true));
            connector = new(ConnectResult.Connected(new StreamConnection(server), null, applicationProtocol: "h2"));
        }
        else
        {
            InMemoryMultiplexedConnection connection = new();
            connection.AddPeerStream(Http3ServerBytes.EnablingControlStream());
            connection.RequestStream.Receive([.. Http3ServerBytes.Headers(new HeaderField(":status", "200")), .. Http3ServerBytes.Data(received)]);
            connection.RequestStream.EndReceiving();
            connector = new(multiplexed: MultiplexedConnectResult.Connected(connection, null));
        }

        MemoryStream output = new();
        TransferResult result = await new ExtendedConnectTransferHook(version, Http3ServerBytes.FixedRandomSource).ExecuteAsync(
            new TransferContext { Url = CurlUrl.Parse("wss://example.com/"), Output = output },
            new TransferHookServices(connector, new NoListener()),
            _ => throw new AssertFailedException("The transfer went on to the next handler."));
        return (result, output.ToArray());
    }

    private sealed class NoListener : IConnectionListener
    {
        public ValueTask<ListenResult> ListenAsync(ListenTarget target, CancellationToken cancellationToken) => throw new AssertFailedException("The hook listened.");
    }
}
