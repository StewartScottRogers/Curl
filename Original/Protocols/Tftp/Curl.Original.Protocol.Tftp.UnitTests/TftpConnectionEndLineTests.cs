using System.Net;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// Pins the <c>-v</c> lines a <c>tftp://</c> transfer that waits in vain ends with (BL-7546), measured with
/// curl 8.24.0 on Windows and Linux against a silent loopback server: <c>-m</c> notes its exit 28 message and
/// ends with <c>closing connection #N</c>; the retries running out and <c>-Y</c> end with <c>shutting down
/// connection #N</c>; an HTTP proxy that never answers ends at <c>--connect-timeout</c>.
/// </summary>
[TestClass]
public sealed class TftpConnectionEndLineTests
{
    private const string ClosingLineDataKey = "Curl.Engine.ClosingConnectionLine";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 69);

    private readonly ManualTimeProvider clock = new();

    private readonly RecordingTransferEvents events = new();

    [TestMethod]
    [DataRow(false, DisplayName = "download")]
    [DataRow(true, DisplayName = "upload")]
    public async Task ExecuteAsync_SilentServerUntilMaxTime_NotesTheTimeoutAndClosesTheConnection(bool isUpload)
    {
        TransferResult result = await ExecuteAsync(Context(isUpload, maxTime: TimeSpan.FromSeconds(1)));

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        CollectionAssert.AreEqual(
            new[]
            {
                "set timeouts for state 0; Total 1000, retry 1 maxtry 3",
                "Operation timed out after 1000 milliseconds with 0 bytes received",
                "closing connection #4",
            },
            events.Steps[^3..]);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "download")]
    [DataRow(true, DisplayName = "upload")]
    public async Task ExecuteAsync_SilentServerUntilTheRetriesRunOut_ShutsTheConnectionDown(bool isUpload)
    {
        TransferResult result = await ExecuteAsync(Context(isUpload, connectTimeout: TimeSpan.FromSeconds(2)));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(
            new[] { "set timeouts for state 0; Total 2000, retry 1 maxtry 3", "shutting down connection #4" },
            events.Steps[^2..]);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledBeforeMaxTime_NamesTheShuttingDownLineForTheEngine()
    {
        using CancellationTokenSource lowSpeedLimit = new(TimeSpan.FromSeconds(1), clock);

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await ExecuteAsync(Context(cancellationToken: lowSpeedLimit.Token)));

        Assert.AreEqual("shutting down connection #4", cancelled.Data[ClosingLineDataKey]);
        Assert.DoesNotContain("shutting down connection #4", events.Steps);
    }

    [TestMethod]
    [DataRow(1, 1, DisplayName = "--connect-timeout 1")]
    [DataRow(0, 300, DisplayName = "no --connect-timeout")]
    public async Task ExecuteAsync_HttpProxyNeverAnswers_FailsAtTheConnectTimeout(int connectTimeoutSeconds, int expectedSeconds)
    {
        TransferResult result = await ExecuteThroughSilentProxyAsync(connectTimeout: TimeSpan.FromSeconds(connectTimeoutSeconds));

        Assert.AreEqual(TimeSpan.FromSeconds(expectedSeconds), clock.Now);
        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual("Proxy CONNECT aborted due to timeout", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "Proxy CONNECT aborted due to timeout", "closing connection #7" }, events.Steps[^2..]);
    }

    [TestMethod]
    public async Task ExecuteAsync_HttpProxyNeverAnswersAndTheTransferIsCancelled_NamesTheClosingLineForTheEngine()
    {
        using CancellationTokenSource maxTime = new(TimeSpan.FromSeconds(1), clock);

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await ExecuteThroughSilentProxyAsync(cancellationToken: maxTime.Token));

        Assert.AreEqual("closing connection #7", cancelled.Data[ClosingLineDataKey]);
    }

    private TransferContext Context(
        bool isUpload = false,
        TimeSpan? maxTime = null,
        TimeSpan? connectTimeout = null,
        ProxyEndpoint? proxy = null,
        CancellationToken cancellationToken = default) => new()
        {
            Url = CurlUrl.Parse("tftp://127.0.0.1/x"),
            Output = new MemoryStream(),
            Upload = isUpload ? new MemoryStream([1, 2, 3]) : null,
            Events = events,
            TimeProvider = clock,
            MaxTime = maxTime,
            ConnectTimeout = connectTimeout,
            Proxy = proxy,
            CancellationToken = cancellationToken,
        };

    private async Task<TransferResult> ExecuteAsync(TransferContext context)
    {
        RecordingDatagramConnector connector = new(
            DatagramOpenResult.Opened(new FallsSilentDatagramChannel(ServerEndPoint, clock)).WithConnectionNumber(4));
        return await new TftpProtocolHandler(connector).ExecuteAsync(context);
    }

    private async Task<TransferResult> ExecuteThroughSilentProxyAsync(TimeSpan? connectTimeout = null, CancellationToken cancellationToken = default)
    {
        RecordingConnector proxy = new(ConnectResult.Connected(new SilentConnection(clock), null, connectionNumber: 7));
        RecordingDatagramConnector server = new(DatagramOpenResult.Failed(CurlExitCode.CouldntConnect, "not used"));
        return await new TftpProtocolHandler(server, proxy).ExecuteAsync(Context(
            connectTimeout: connectTimeout,
            proxy: new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 8080, null),
            cancellationToken: cancellationToken));
    }

    // Takes what is written and never answers: a read moves the clock from timer to timer until one cancels it.
    private sealed class SilentConnection(ManualTimeProvider clock) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                Assert.IsTrue(clock.AdvanceToNextTimer(), "Nothing limits the wait for the proxy's reply.");
            }

            throw new OperationCanceledException(cancellationToken);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
