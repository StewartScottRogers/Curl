using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// STD-455: a connect that failed in the CONNECT of a tunnel after reaching the proxy says so on its report, so a
/// followed redirect reports no response code, as curl 8.23.0 prints <c>000</c>.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_TunnelConnectFailsAfterReachingTheProxy_ReportsTheFailureInTheTunnel()
    {
        ProxyEndpoint proxy = new(ProxyKind.Http, "127.0.0.1", 18455, null);
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 407", null, 0, 407).WithTcpConnectedBeforeFailure(true));

        TransferResult result = await Handler(connector).ExecuteAsync(ProgressContext("https://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { ForwardProxy = proxy }));

        Assert.IsTrue(result.Report!.FailedInTunnelConnect);
    }

    [TestMethod]
    public async Task ExecuteAsync_ForwardProxyConnectFailsAfterConnecting_DoesNotReportAFailureInTheTunnel()
    {
        ProxyEndpoint proxy = new(ProxyKind.Http, "127.0.0.1", 18455, null);
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "reset").WithTcpConnectedBeforeFailure(true));

        TransferResult result = await Handler(connector).ExecuteAsync(ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { ForwardProxy = proxy }));

        Assert.IsFalse(result.Report!.FailedInTunnelConnect);
    }

    [TestMethod]
    public async Task ExecuteAsync_DirectConnectFailsAfterConnecting_DoesNotReportAFailureInTheTunnel()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.SslConnectError, "handshake").WithTcpConnectedBeforeFailure(true));

        TransferResult result = await Handler(connector).ExecuteAsync(ProgressContext("https://example.com/", new RecordingTransferProgress(), new HttpRequestOptions()));

        Assert.IsFalse(result.Report!.FailedInTunnelConnect);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFailsBeforeReachingTheProxy_DoesNotReportAFailureInTheTunnel()
    {
        ProxyEndpoint proxy = new(ProxyKind.Http, "127.0.0.1", 18455, null);
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused"));

        TransferResult result = await Handler(connector).ExecuteAsync(ProgressContext("https://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { ForwardProxy = proxy }));

        Assert.IsFalse(result.Report!.FailedInTunnelConnect);
    }
}
