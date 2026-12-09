using System.Text;
using Curl.Core;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp;

/// <summary>Pins EXT-182 (BL-6587, ADR-1561): a <c>SEND</c> the broker refuses ends the transfer instead of exiting 0.</summary>
[TestClass]
public sealed class FitnessExt182Tests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    [TestMethod]
    public async Task ExecuteAsync_BrokerRefusesTheSend_EndsWithItsReasonAndNeverDisconnects()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "ERROR\nmessage:queue full\n\nmessage refused\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("STOMP server sent ERROR: queue full: message refused", result.ErrorMessage);
        Assert.IsFalse(connection.WrittenText.Any(frame => frame.StartsWith("DISCONNECT", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExecuteAsync_Send_AsksForAReceiptNamedSend()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "ERROR\n\n\0");

        await ExecuteAsync(connection);

        StringAssert.Contains(connection.WrittenText.Single(frame => frame.StartsWith("SEND", StringComparison.Ordinal)), "\nreceipt:send\n");
    }

    [TestMethod]
    public async Task ExecuteAsync_ReceiptForAnotherFrame_EndsWithWeirdServerReply()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Unexpected STOMP RECEIPT frame", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionEndsAfterTheSend_EndsWithRecvError()
    {
        TransferResult result = await ExecuteAsync(ScriptedStompConnection.Replaying(Connected));

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BrokerConfirmsTheSend_DisconnectsAndExitsOk()
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:send\n\n\0", "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await ExecuteAsync(connection);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    private static ValueTask<TransferResult> ExecuteAsync(ScriptedStompConnection connection) =>
        new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("stomp://broker/queue/a"),
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("hi"),
        });
}
