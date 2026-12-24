using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

[TestClass]
public sealed class FtpCancelledProxyConnectTests
{
    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileWaitingForTheProxy_CarriesOneConnection()
    {
        // curl 8.24.0 -m 2 -x <silent proxy> ftp://h.invalid/t: %{num_connects} 1 (BL-7221).
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("ftp://h.invalid/t"),
            Output = new MemoryStream(),
            Proxy = new ProxyEndpoint(ProxyKind.Socks5Hostname, "proxy.example", 1080, null),
        };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new FtpProtocolHandler(new CancellingConnector()).ExecuteAsync(context));

        Assert.AreEqual(1, ((TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!).ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileConnectingWithoutAProxy_CarriesNoReport()
    {
        TransferContext context = new() { Url = CurlUrl.Parse("ftp://h.invalid/t"), Output = new MemoryStream() };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new FtpProtocolHandler(new CancellingConnector()).ExecuteAsync(context));

        Assert.IsNull(cancelled.Data["Curl.Engine.TransferReport"]);
    }

    private sealed class CancellingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => throw new OperationCanceledException();
    }
}
