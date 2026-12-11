using System.Text;
using Curl.Core;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp;

/// <summary>Pins EXT-195 (BL-6666, ADR-1593): a one-segment URL path names a slashless destination.</summary>
[TestClass]
public sealed class FitnessExt195Tests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    [TestMethod]
    [DataRow("/sq", "sq")]
    [DataRow("//sq", "/sq")]
    [DataRow("/queue/sq", "/queue/sq")]
    [DataRow("/%2Fsq", "/sq")]
    [DataRow("//queue/sq", "/queue/sq")]
    public async Task ExecuteAsync_Send_NamesTheDestinationAsTheDocumentationSays(string path, string destination)
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(Connected, "RECEIPT\nreceipt-id:send\n\n\0", "RECEIPT\nreceipt-id:disconnect\n\n\0");

        TransferResult result = await new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection))).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("stomp://broker" + path),
            Output = new MemoryStream(),
            PostData = Encoding.UTF8.GetBytes("hi"),
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        StringAssert.StartsWith(connection.WrittenText.Single(frame => frame.StartsWith("SEND", StringComparison.Ordinal)), $"SEND\ndestination:{destination}\n");
    }
}
