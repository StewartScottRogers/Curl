using System.Text;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Redis.Client;

/// <summary>EXT-198 (BL-6715, ADR-1610): a refused Redis command reports the body bytes it sent as the upload size, the same for <c>-d</c> and <c>-T</c>.</summary>
[TestClass]
public sealed class RedisRefusedPublishUploadSizeTests
{
    private const string Hello = "%1\r\n$5\r\nproto\r\n:3\r\n";

    private const string NoPermission = "-NOPERM this user has no permissions to run the 'set' command\r\n";

    [TestMethod]
    public async Task ExecuteAsync_PostDataRefusedWithNoPerm_ReportsTheBodyBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("redis://cache/SET/kk"), Output = new MemoryStream(), PostData = Encoding.UTF8.GetBytes("hello1") }, Hello, NoPermission);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadRefusedWithNoPerm_ReportsTheBodyBytesSentLikePostData()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("redis://cache/SET/kk"), Output = new MemoryStream(), Upload = new MemoryStream(Encoding.UTF8.GetBytes("hello1")) }, Hello, NoPermission);

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(6L, result.Report!.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_CommandWithNoBody_ReportsNoBytesSent()
    {
        TransferResult result = await RunAsync(new TransferContext { Url = CurlUrl.Parse("redis://cache/GET/kk"), Output = new MemoryStream() }, Hello, "-NOPERM denied\r\n");

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(0L, result.Report!.UploadSize);
    }

    private static ValueTask<TransferResult> RunAsync(TransferContext context, params string[] serverReplies) =>
        new RedisProtocolHandler(new ScriptedRedisConnector(ConnectResult.Connected(ScriptedRedisConnection.Replaying(serverReplies)))).ExecuteAsync(context);
}
