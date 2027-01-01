using System.Text;
using Curl.Core;
using Curl.Extended.Protocol.Stomp.Client;
using Curl.Extension.Abstractions;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp;

/// <summary>Fitness finding EXT-343: <c>-H "host: ..."</c> names the virtual host rather than being refused (ADR-2047).</summary>
[TestClass]
public sealed class FitnessExt343Tests
{
    [TestMethod]
    [DataRow("host: vh")]
    [DataRow("content-type: text/plain")]
    public async Task ExecuteAsync_HeaderStompReads_IsNotRefused(string header)
    {
        ScriptedStompConnection connection = ScriptedStompConnection.Replaying(
            "CONNECTED\nversion:1.2\n\n\0", "RECEIPT\nreceipt-id:send\n\n\0", "RECEIPT\nreceipt-id:disconnect\n\n\0");
        var handler = new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(connection)));
        TransferContext context = Context(header);

        Assert.IsNull(UnderstoodRequestOptionRefusal.RefusalOf(context, handler.UnderstoodRequestOptions));
        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    [DataRow("Accept: application/json")]
    [DataRow("HOST;")]
    public async Task ExecuteAsync_HeaderThatChangesNothing_IsAccepted(string header)
    {
        var handler = new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Refused("refused")));

        TransferResult result = await handler.ExecuteAsync(Context(header));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    [DataRow("X-Other: 1")]
    [DataRow("nocolon")]
    public async Task ExecuteAsync_HeaderStompDoesNotSend_IsRefusedBeforeConnecting(string header)
    {
        var connector = new ScriptedStompConnector(ConnectResult.Refused("refused"));

        TransferResult result = await new StompProtocolHandler(connector).ExecuteAsync(Context(header));

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual("stomp:// does not support -H/--header other than host: and content-type:", result.ErrorMessage);
        Assert.IsNull(connector.Target);
    }

    [TestMethod]
    public async Task ExecuteAsync_HeaderAnExtensionHookAdded_IsAccepted()
    {
        var handler = new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Refused("refused")));
        TransferContext context = Context("X-Hook: 1", extensionHeaderCount: 1);

        TransferResult result = await handler.ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    private static TransferContext Context(string header, int extensionHeaderCount = 0) => new()
    {
        Url = CurlUrl.Parse("stomp://broker/queue/q"),
        Output = new MemoryStream(),
        PostData = Encoding.UTF8.GetBytes("x"),
        Http = new Curl.Protocol.Abstractions.HttpRequestOptions { Headers = [header], ExtensionHeaderCount = extensionHeaderCount },
    };
}
