using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// CGR-242 and BL-6131: a first request whose connect failed after the proxy answered the CONNECT
/// is not reported started, so the runner ends its progress meter with no newline, as curl does; a
/// retry that fails so still reports its request.
/// </summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ConnectRefusedByProxyWith403_ReportsNothing()
    {
        RecordingTransferProgress progress = new();
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403", null, 0, 403));
        TransferContext context = ProgressContext("http://example.com/", progress, new HttpRequestOptions());

        TransferResult result = await Handler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsEmpty(progress.Reports);
        Assert.AreEqual(403, result.Report!.ProxyConnectResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_RetryRefusedByProxyWith403_ReportsTheRequestRetried()
    {
        RecordingTransferProgress progress = new();
        TurnTakingConnection first = new(65536, ClosingChallengeHead + "nope");
        QueueConnector connector = new(ConnectResult.Connected(first), ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403", null, 0, 403));

        TransferResult result = await new HttpProtocolHandler(connector, new ScriptedAuthenticator(null, DigestValue))
            .ExecuteAsync(ProgressContext(AuthUrl, progress));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "started", "retried" }, progress.Reports.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_FailAndProxyRefusesConnectWith403_IsExit22()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403", null, 0, 403));
        TransferContext context = ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { Fail = HttpFailMode.Fail });

        TransferResult result = await Handler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.HttpReturnedError, result.ExitCode);
        Assert.AreEqual("The requested URL returned error: 403", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailWithBodyAndProxyRefusesConnect_StaysExit7()
    {
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "CONNECT tunnel failed, response 403", null, 0, 403));
        TransferContext context = ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions { Fail = HttpFailMode.FailWithBody });

        TransferResult result = await Handler(connector).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFailsBeforeAnyProxyAnswer_ReportsNothing()
    {
        RecordingTransferProgress progress = new();
        QueueConnector connector = new(ConnectResult.Failed(CurlExitCode.CouldntConnect, "Could not connect to server"));
        TransferContext context = ProgressContext("http://example.com/", progress, new HttpRequestOptions());

        await Handler(connector).ExecuteAsync(context);

        Assert.IsEmpty(progress.Reports);
    }
}

/// <summary>STD-145: a connect that failed after the TCP connect, or timed out after the name resolved, counts one connection.</summary>
public sealed partial class HttpProtocolHandlerTests
{
    [TestMethod]
    public async Task ExecuteAsync_ConnectFailedAfterTheTcpConnect_CountsOneConnection()
    {
        ConnectResult failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "certificate refused", new ConnectTimings(1, 2, 3, null));
        TransferResult result = await Handler(new QueueConnector(failure)).ExecuteAsync(ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions()));

        Assert.AreEqual(1, result.Report!.ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectTimedOutAfterTheNameResolved_CountsOneConnection()
    {
        ConnectResult failure = ConnectResult.Failed(CurlExitCode.OperationTimedOut, "timed out", new ConnectTimings(1, 2, null, null));
        TransferResult result = await Handler(new QueueConnector(failure)).ExecuteAsync(ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions()));

        Assert.AreEqual(1, result.Report!.ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectRefusedAfterTheNameResolved_CountsNoConnection()
    {
        ConnectResult failure = ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused", new ConnectTimings(1, 2, null, null));
        TransferResult result = await Handler(new QueueConnector(failure)).ExecuteAsync(ProgressContext("http://example.com/", new RecordingTransferProgress(), new HttpRequestOptions()));

        Assert.AreEqual(0, result.Report!.ConnectionCount);
    }
}
