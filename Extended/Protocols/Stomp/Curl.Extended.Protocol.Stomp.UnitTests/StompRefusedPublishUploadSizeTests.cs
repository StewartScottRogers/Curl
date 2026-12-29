using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Stomp.Client;

/// <summary>EXT-198 (BL-6715, ADR-1610): a refused STOMP publish reports the body bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>.</summary>
[TestClass]
public sealed class StompRefusedPublishUploadSizeTests
{
    private const string Connected = "CONNECTED\nversion:1.2\n\n\0";

    private const string Refusal = "ERROR\nmessage:denied\n\n\0";

    [TestMethod]
    public async Task ExecuteAsync_PostDataRefusedByTheBroker_ReportsTheBodyBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("stomp://broker/queue/a"), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("hello1") }, Connected, Refusal);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadRefusedByTheBroker_ReportsTheBodyBytesSentLikePostData()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("stomp://broker/queue/a"), Output = new MemoryStream(), Upload = new MemoryStream(Encoding.UTF8.GetBytes("hello1")) }, Connected, Refusal);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_RefusedBeforeTheSend_ReportsNoBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("stomp://broker/queue/a"), Output = new MemoryStream(), Upload = new MemoryStream(Encoding.UTF8.GetBytes("hello1")) }, Refusal);

        Assert.AreEqual(CurlExitCode.LoginDenied, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    private static ValueTask<TransferResult> RunAsync(TransferContext context, params string[] serverFrames) =>
        new StompProtocolHandler(new ScriptedStompConnector(ConnectResult.Connected(ScriptedStompConnection.Replaying(serverFrames)))).ExecuteAsync(context);
}
