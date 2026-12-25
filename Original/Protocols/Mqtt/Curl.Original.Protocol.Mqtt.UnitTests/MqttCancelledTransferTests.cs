using System.Net;
using Curl.Original.Protocol.Mqtt.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Mqtt;

[TestClass]
public sealed class MqttCancelledTransferTests
{
    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileWaitingForTheProxy_CarriesOneConnection()
    {
        // curl 8.24.0 -m 2 -x http://<silent proxy> mqtt://h.invalid/t: %{num_connects} 1 (STD-578).
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("mqtt://h.invalid/t"),
            Output = new MemoryStream(),
            Proxy = new ProxyEndpoint(ProxyKind.Http, "proxy.example", 3128, null),
        };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new MqttProtocolHandler(new CancellingConnector()).ExecuteAsync(context));

        Assert.AreEqual(1, ((TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!).ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWhileConnectingWithoutAProxy_CarriesNoReport()
    {
        TransferContext context = new() { Url = CurlUrl.Parse("mqtt://h.invalid/t"), Output = new MemoryStream() };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await new MqttProtocolHandler(new CancellingConnector()).ExecuteAsync(context));

        Assert.IsNull(cancelled.Data["Curl.Engine.TransferReport"]);
    }

    private sealed class CancellingConnector : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => throw new OperationCanceledException();
    }
}
