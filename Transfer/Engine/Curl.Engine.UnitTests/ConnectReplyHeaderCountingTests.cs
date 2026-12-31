using System.Text;

using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins until when a CONNECT reply's header lines count in <c>%{num_headers}</c> (BL-7587, ADR-2037), measured with curl
/// 8.24.0 on Windows and Linux: always for a reply that opened no tunnel, until the server sends a line for ftp, imap,
/// pop3 and smtp, until the tunnel opens for gopher, and never under <c>--suppress-connect-headers</c>.
/// </summary>
[TestClass]
public sealed class ConnectReplyHeaderCountingTests
{
    private const string ProxyLine = "Server: x\r\n";

    [TestMethod]
    [DataRow("ftp")]
    [DataRow("ftps")]
    [DataRow("gopher")]
    [DataRow("gophers")]
    [DataRow("imap")]
    [DataRow("imaps")]
    [DataRow("pop3")]
    [DataRow("pop3s")]
    [DataRow("smtp")]
    [DataRow("smtps")]
    [DataRow("dict")]
    public async Task ExecuteAsync_ConnectRefused_CountsTheReplysLines(string scheme)
    {
        TransferResult result = await TransferAsync(scheme, Refused(403, 2, 44), serverLine: null, suppresses: false);

        AssertReply(result, 403, 2, 44);
    }

    [TestMethod]
    [DataRow("ftp", null, 2)]
    [DataRow("imap", null, 2)]
    [DataRow("pop3", null, 2)]
    [DataRow("smtp", null, 2)]
    [DataRow("gopher", null, 0)]
    [DataRow("telnet", null, 2)]
    [DataRow("ftp", "220 hi\r\n", 0)]
    [DataRow("imap", "* OK hi\r\n", 0)]
    [DataRow("pop3", "+OK hi\r\n", 0)]
    [DataRow("smtp", "220 hi\r\n", 0)]
    [DataRow("dict", "220 hi\r\n", 2)]
    public async Task ExecuteAsync_TunnelOpened_CountsTheReplysLinesUntilTheSchemesServerReplies(string scheme, string? serverLine, int expected)
    {
        TransferResult result = await TransferAsync(scheme, Opened(), serverLine, suppresses: false);

        AssertReply(result, 200, expected, 36);
    }

    [TestMethod]
    public async Task ExecuteAsync_ReplyRefusedAtAFirstLineWithAColon_CountsThatLine()
    {
        TransferResult result = await TransferAsync("ftp", Refused(0, 1, 12), serverLine: null, suppresses: false);

        AssertReply(result, 0, 1, 12);
    }

    [TestMethod]
    [DataRow("ftp")]
    [DataRow("telnet")]
    [DataRow("gopher")]
    public async Task ExecuteAsync_ConnectHeadersSuppressed_CountsNoLineButTheBytes(string scheme)
    {
        TransferResult result = await TransferAsync(scheme, Refused(403, 2, 44), serverLine: null, suppresses: true);

        AssertReply(result, 403, 0, 44);
    }

    [TestMethod]
    [DataRow(true, 0)]
    [DataRow(false, 2)]
    public async Task ExecuteAsync_HandlerReportsItsOwnConnectReply_CountsItsLinesUnlessSuppressed(bool suppresses, int expected)
    {
        TransferReport own = new() { ProxyConnectResponseCode = 403, HeaderSize = 44, ConnectReplyHeaderCount = 2 };

        TransferResult result = await TransferAsync("http", Refused(403, 2, 44), serverLine: null, suppresses, own);

        AssertReply(result, 403, expected, 44);
    }

    [TestMethod]
    [DataRow(true, 4)]
    [DataRow(false, 0)]
    public async Task ExecuteAsync_HandlerSaysALaterConnectReplyReplacedTheHeaders_KeepsTheEarlierCountWhenSuppressed(bool suppresses, int expected)
    {
        TransferReport own = new() { ProxyConnectResponseCode = 403, HeaderSize = 44, FollowedHeaderCount = 4, ConnectReplyReplacedFollowedHeaders = true };

        TransferResult result = await TransferAsync("http", Refused(403, 0, 44), serverLine: null, suppresses, own);

        AssertReply(result, 403, expected, 44);
    }

    [TestMethod]
    [DataRow(0, 2)]
    [DataRow(200, 0)]
    public async Task ExecuteAsync_ServerSentAStatusLineAndNoHeader_CountsTheReplysLinesNoMore(int responseCode, int expected)
    {
        TransferResult result = await TransferAsync("ws", Opened(), serverLine: null, suppresses: false, new TransferReport { ResponseCode = responseCode });

        AssertReply(result, 200, expected, 36);
    }

    [TestMethod]
    public async Task ExecuteAsync_SuppressedAndNoConnectReply_CountsTheHandlersOwnHeaders()
    {
        TransferReport own = new() { ResponseHeaders = [new("A", "1")] };

        TransferResult result = await TransferAsync("http", ConnectResult.Connected(new SilentConnection()), serverLine: null, suppresses: true, own);

        Assert.AreEqual(1, result.Report!.HeaderCount);
    }

    [TestMethod]
    [DataRow(true, 1, DisplayName = "the proxy was connected and sent no reply")]
    [DataRow(false, 0, DisplayName = "the proxy was not reached")]
    public async Task ConnectMultiplexedSessionAsync_FailedWithNoConnectUdpReply_CountsTheConnectionToTheProxyItOpened(bool connected, int count)
    {
        ConnectionEndPointRecorder recorder = new();
        ConnectResult failed = ConnectResult.Failed(CurlExitCode.RecvError, "Proxy CONNECT aborted").WithTcpConnectedBeforeFailure(connected);
        EndPointRecordingConnector connector = new(new AnsweringConnector(() => failed), recorder);

        await connector.ConnectMultiplexedSessionAsync(new ConnectTarget("h", 443, true), _ => throw new AssertFailedException("opened"), CancellationToken.None);

        TransferResult result = recorder.ReportOn(TransferResult.Failure(CurlExitCode.RecvError, "Proxy CONNECT aborted"));
        Assert.AreEqual(count, result.Report?.ConnectionCount ?? 0);
    }

    [TestMethod]
    public async Task ConnectMultiplexedSessionAsync_CancelledAfterAConnectUdpReply_RecordsTheReply()
    {
        ConnectionEndPointRecorder recorder = new();
        OperationCanceledException canceled = new();
        canceled.Data[ConnectResult.TcpConnectedOnCancellationKey] = Refused(200, 2, 52);
        EndPointRecordingConnector connector = new(new AnsweringConnector(() => throw canceled), recorder);

        await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await connector.ConnectMultiplexedSessionAsync(new ConnectTarget("h", 443, true), _ => throw new AssertFailedException("opened"), CancellationToken.None));

        AssertReply(recorder.ReportOn(TransferResult.Failure(CurlExitCode.OperationTimedOut, "timed out")), 200, 2, 52);
    }

    [TestMethod]
    [DataRow("ftp", ProxyKind.Http, "--proxytunnel", true)]
    [DataRow("ftp", ProxyKind.Http, "--silent", false, DisplayName = "ftp without -p goes to the proxy as an HTTP request")]
    [DataRow("smtps", ProxyKind.Https, "--silent", true)]
    [DataRow("ftp", ProxyKind.Socks5, "--proxytunnel", false)]
    [DataRow("telnet", ProxyKind.Http, "--silent", false)]
    [DataRow("telnet", ProxyKind.Http, "--suppress-connect-headers", true)]
    [DataRow("telnet", ProxyKind.Socks5, "--suppress-connect-headers", false)]
    public void Create_EventsCountConnectRepliesOnlyWhereTheCountTurnsOnThem(string scheme, ProxyKind kind, string option, bool expected)
    {
        string url = $"{scheme}://h/";

        TransferContext context = TransferContextFactoryConnectReplyHeadTests.ContextOf([option, url], new ProxyEndpoint(kind, "proxy", 3128, null), null, url, Stream.Null);

        ConnectReplyCountingTransferEvents? counting = context.Events as ConnectReplyCountingTransferEvents;
        Assert.AreEqual(expected, counting is not null);
        Assert.AreEqual(expected && option == "--suppress-connect-headers", counting?.SuppressesConnectHeaders ?? false);
    }

    // Runs one transfer whose connect ends as connect says, the proxy's line reported during it and the server's after it.
    private static async Task<TransferResult> TransferAsync(string scheme, ConnectResult connect, string? serverLine, bool suppresses, TransferReport? own = null)
    {
        ConnectionEndPointRecorder recorder = new();
        ConnectReplyCountingTransferEvents events = new(NoTransferEvents.Instance) { SuppressesConnectHeaders = suppresses };
        AnsweringConnector proxy = new(() =>
        {
            events.ReportResponseHeader(Encoding.Latin1.GetBytes(ProxyLine));
            return connect;
        });
        ConnectingHandler handler = new(new EndPointRecordingConnector(proxy, recorder), serverLine, own);
        TransferContext context = new() { Url = CurlUrl.Parse($"{scheme}://h/x"), Output = Stream.Null, Events = events };
        return await new EndPointReportingProtocolHandler(handler, recorder).ExecuteAsync(context);
    }

    private static void AssertReply(TransferResult result, int status, int headers, long bytes)
    {
        Assert.AreEqual(status, result.Report!.ProxyConnectResponseCode);
        Assert.AreEqual(headers, result.Report.HeaderCount);
        Assert.AreEqual(bytes, result.Report.HeaderSize);
    }

    private static ConnectResult Opened() =>
        ConnectResult.Connected(new SilentConnection(), null, proxyConnectResponseCode: 200, connectReplyHeadersStored: 2, proxyConnectHeaderBytes: 36);

    private static ConnectResult Refused(int status, int headers, long bytes) =>
        ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused", null, 0, status, connectReplyHeadersStored: headers, proxyConnectHeaderBytes: bytes);

    /// <summary>Connects once, reports the server's line when there is one, and fails with the report it is given.</summary>
    private sealed class ConnectingHandler(IConnector connector, string? serverLine, TransferReport? report) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => [];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            await connector.ConnectAsync(new ConnectTarget("h", 1, false), context.CancellationToken);
            if (serverLine is not null)
            {
                context.Events.ReportResponseHeader(Encoding.Latin1.GetBytes(serverLine));
            }

            return TransferResult.Failure(CurlExitCode.RecvError, "ended") with { Report = report };
        }
    }

    private sealed class AnsweringConnector(Func<ConnectResult> answer) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(answer());

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            ValueTask.FromResult(answer());
    }

    private sealed class SilentConnection : IConnection
    {
        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
