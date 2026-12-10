using System.Text.Json;
using Curl.Api.Info;
using Curl.Api.Options.Protocols;
using Curl.Mcp.Protocol.Model;

namespace Curl.Mcp.Tools;

/// <summary>The <c>transfer</c> tool on an <c>rtsp://</c> URL sends the RTSP request its <c>method</c> names (ADR-1592, BL-6611).</summary>
[TestClass]
public sealed class TransferMcpToolRtspTests
{
    private const string Url = "rtsp://127.0.0.1:18556/hello.txt";

    [TestMethod]
    public async Task CallAsync_DescribeWithAnAcceptHeader_SetsTheDescribeRequestForTheUrlAndReportsItAsTheEffectiveMethod()
    {
        FakeEasyTransfer transfer = new() { InfoToReport = new TransferInfo { ResponseCode = 200, EffectiveMethod = "DESCRIBE" } };

        McpToolCallResult result = await CallAsync(transfer, $$"""{"url":"{{Url}}","method":"DESCRIBE","headers":[{"name":"Accept","value":"application/sdp"}]}""");

        Assert.IsFalse(result.IsError);
        Assert.AreEqual(RtspRequest.Describe, transfer.Options.Protocols.Rtsp.Request);
        Assert.AreEqual(Url, transfer.Options.Protocols.Rtsp.StreamUri);
        Assert.IsNull(transfer.Options.Transfer.CustomRequest);
        CollectionAssert.AreEqual(new[] { "Accept: application/sdp" }, transfer.Options.Http.HttpHeaders.ToArray());
        using JsonDocument json = JsonDocument.Parse(result.Content.Single().Text);
        Assert.AreEqual("DESCRIBE", json.RootElement.GetProperty("info").GetProperty("effectiveMethod").GetString());
    }

    [TestMethod]
    public async Task CallAsync_SetupWithATransportHeader_SetsTheSetupRequestAndKeepsTheHeader()
    {
        FakeEasyTransfer transfer = new() { InfoToReport = new TransferInfo { ResponseCode = 200, EffectiveMethod = "SETUP" } };

        McpToolCallResult result = await CallAsync(transfer, $$"""{"url":"{{Url}}","method":"SETUP","headers":[{"name":"Transport","value":"RTP/AVP;unicast;client_port=4588-4589"}]}""");

        Assert.IsFalse(result.IsError);
        Assert.AreEqual(RtspRequest.Setup, transfer.Options.Protocols.Rtsp.Request);
        Assert.AreEqual(Url, transfer.Options.Protocols.Rtsp.StreamUri);
        CollectionAssert.AreEqual(new[] { "Transport: RTP/AVP;unicast;client_port=4588-4589" }, transfer.Options.Http.HttpHeaders.ToArray());
        using JsonDocument json = JsonDocument.Parse(result.Content.Single().Text);
        Assert.AreEqual("SETUP", json.RootElement.GetProperty("info").GetProperty("effectiveMethod").GetString());
    }

    [TestMethod]
    [DataRow("ANNOUNCE", RtspRequest.Announce)]
    [DataRow("GET_PARAMETER", RtspRequest.GetParameter)]
    [DataRow("SET_PARAMETER", RtspRequest.SetParameter)]
    public async Task CallAsync_OtherSendableMethods_SetTheirRequestForTheUrl(string method, RtspRequest expected)
    {
        FakeEasyTransfer transfer = new();

        McpToolCallResult result = await CallAsync(transfer, $$$"""{"url":"{{{Url}}}","method":"{{{method}}}","body":{"content":"a: b","isBase64":false}}""");

        Assert.IsFalse(result.IsError);
        Assert.AreEqual(expected, transfer.Options.Protocols.Rtsp.Request);
        Assert.AreEqual(Url, transfer.Options.Protocols.Rtsp.StreamUri);
        Assert.IsNull(transfer.Options.Transfer.CustomRequest);
        CollectionAssert.AreEqual(System.Text.Encoding.UTF8.GetBytes("a: b"), transfer.Options.Http.PostFields!.Value.ToArray());
    }

    [TestMethod]
    [DataRow("""{"url":"rtsp://127.0.0.1:18556/hello.txt"}""")]
    [DataRow("""{"url":"RTSP://127.0.0.1:18556/hello.txt","method":"GET"}""")]
    [DataRow("""{"url":"rtsp://127.0.0.1:18556/hello.txt","method":"OPTIONS"}""")]
    public async Task CallAsync_NoMethodGetOrOptions_SendsOptionsToTheServerAsAnRtspUrlAlwaysHas(string arguments)
    {
        FakeEasyTransfer transfer = new();

        McpToolCallResult result = await CallAsync(transfer, arguments);

        Assert.IsFalse(result.IsError);
        Assert.AreEqual(RtspRequest.Options, transfer.Options.Protocols.Rtsp.Request);
        Assert.AreEqual(new EasyRtspOptions().StreamUri, transfer.Options.Protocols.Rtsp.StreamUri);
        Assert.IsNull(transfer.Options.Transfer.CustomRequest);
    }

    [TestMethod]
    [DataRow("FOO", "is not an RTSP request")]
    [DataRow("POST", "is not an RTSP request")]
    [DataRow("HEAD", "is not an RTSP request")]
    [DataRow("PLAY", "session ID")]
    [DataRow("PAUSE", "session ID")]
    [DataRow("TEARDOWN", "session ID")]
    [DataRow("RECORD", "session ID")]
    public async Task CallAsync_AMethodAnRtspUrlCannotSend_IsAToolErrorAndSendsNothing(string method, string reason)
    {
        FakeEasyTransfer transfer = new();

        McpToolCallResult result = await CallAsync(transfer, $$"""{"url":"{{Url}}","method":"{{method}}"}""");

        Assert.IsTrue(result.IsError);
        using JsonDocument json = JsonDocument.Parse(result.Content.Single().Text);
        string text = json.RootElement.GetProperty("failure").GetProperty("text").GetString()!;
        StringAssert.Contains(text, $"'{method}'");
        StringAssert.Contains(text, reason);
        Assert.AreEqual(0, transfer.Performs);
    }

    [TestMethod]
    public async Task CallAsync_AnHttpUrlWithAnRtspMethodName_StaysACustomRequestWithNoRtspOptions()
    {
        FakeEasyTransfer transfer = new();

        McpToolCallResult result = await CallAsync(transfer, """{"url":"http://example.test/","method":"DESCRIBE"}""");

        Assert.IsFalse(result.IsError);
        Assert.AreEqual("DESCRIBE", transfer.Options.Transfer.CustomRequest);
        Assert.AreEqual(new EasyRtspOptions(), transfer.Options.Protocols.Rtsp);
    }

    [TestMethod]
    public void Build_AnUncheckedMethodOnAnRtspUrl_FallsBackToOptions()
    {
        Curl.Api.Options.EasyOptions options = McpTransferOptions.Build(new McpTransferRequest(Url) { Method = "FOO" }, null);

        Assert.AreEqual(RtspRequest.Options, options.Protocols.Rtsp.Request);
    }

    private static async Task<McpToolCallResult> CallAsync(FakeEasyTransfer transfer, string arguments)
    {
        using JsonDocument document = JsonDocument.Parse(arguments);
        TransferMcpTool tool = new(new McpTransferTool(new FakeTransferEngine(transfer), new McpResponseCap(1024)));
        return await tool.CallAsync(document.RootElement, CancellationToken.None);
    }
}
