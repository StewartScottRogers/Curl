using System.Net;
using System.Text;
using Curl.Original.Protocol.Pop3.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Pop3;

/// <summary>
/// Pins STD-324 for Pop3: <c>%{num_headers}</c> counts every status line and <c>CAPA</c> line holding a colon,
/// as curl 8.23.0 does (measured against <c>Record-CurlExchange.ps1 -Pop3</c>): never a multi-line body, and
/// never the reply to <c>QUIT</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd324Tests
{
    [TestMethod]
    public async Task ExecuteAsync_NoReplyHoldsAColon_CountsNoHeaders()
    {
        TransferResult result = await RunAsync("+OK hi\r\n", "+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.Report!.HeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingAndListStatusHoldColons_CountsTwoHeadersNotTheBodyOrQuit()
    {
        TransferResult result = await RunAsync("+OK hi: there\r\n", "+OK Capability list follows\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 4 messages:\r\n1 100\r\nk: v\r\n.\r\n", "+OK bye: now\r\n");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(2, result.Report!.HeaderCount);
        CollectionAssert.AreEqual(
            new KeyValuePair<string, string>[] { new("+OK hi", "there"), new("+OK 4 messages", string.Empty) },
            result.Report.PseudoHeaders.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_CapabilityLineHoldsAColon_CountsIt()
    {
        TransferResult result = await RunAsync("+OK hi\r\n", "+OK Capability list follows\r\nIMPLEMENTATION: x\r\nUSER\r\n.\r\n", "+OK\r\n", "+OK logged in\r\n", "+OK 2 messages\r\n1 52\r\n.\r\n", "+OK Bye\r\n");

        Assert.AreEqual(1, result.Report!.HeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailedTransferWhoseGreetingHoldsAColon_StillCountsIt()
    {
        TransferResult result = await RunAsync("-ERR no: service\r\n");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.HeaderCount);
    }

    private static async Task<TransferResult> RunAsync(params string[] reads)
    {
        var connection = new ScriptedConnection([.. reads.Select(Encoding.Latin1.GetBytes)]);
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("pop3://127.0.0.1:18110/"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
        };

        return await new Pop3ProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(context);
    }
}
