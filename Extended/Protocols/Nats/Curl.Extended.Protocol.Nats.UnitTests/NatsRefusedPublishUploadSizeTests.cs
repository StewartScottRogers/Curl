using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Nats;

/// <summary>EXT-198 (BL-6669): a refused NATS publish reports the payload bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>, and a payload over max_payload sent none.</summary>
[TestClass]
public sealed class NatsRefusedPublishUploadSizeTests
{
    private const string SmallLimitInfo = "INFO {\"server_id\":\"x\",\"max_payload\":4}\r\n";

    [TestMethod]
    public async Task ExecuteAsync_PostDataOverMaxPayload_ReportsNoBytesUploaded()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("nats://example.com/foo"), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("toolarge") }, SmallLimitInfo);

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadOverMaxPayload_ReportsNoBytesUploadedLikePostData()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("nats://example.com/foo"), Output = new MemoryStream(), Upload = new MemoryStream("toolarge"u8.ToArray()) }, SmallLimitInfo);

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_PublishRefusedByTheServerAfterTheSend_ReportsThePayloadBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("nats://example.com/foo"), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("abc") }, "INFO {\"server_id\":\"x\",\"max_payload\":64}\r\n", "-ERR 'Permissions Violation'\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(3L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    private static ValueTask<TransferResult> RunAsync(TransferContext context, params string[] serverLines) =>
        new NatsProtocolHandler(new ScriptedConnector(ConnectResult.Connected(ScriptedConnection.Of(serverLines))), () => "_INBOX.t").ExecuteAsync(context);
}
