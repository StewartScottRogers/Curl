using System.Net;
using System.Net.Sockets;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7620: under <c>-Z</c> the transfers share one recorder, and each reports its own end points, connect times,
/// error numbers and status codes, also when another transfer started and connected while it ran.
/// </summary>
[TestClass]
public sealed class ConnectionEndPointRecorderParallelTransferTests
{
    private static readonly IPEndPoint FirstLocal = new(IPAddress.Loopback, 40001);
    private static readonly IPEndPoint FirstRemote = new(IPAddress.Parse("10.0.0.1"), 80);
    private static readonly IPEndPoint SecondLocal = new(IPAddress.Loopback, 40002);
    private static readonly IPEndPoint SecondRemote = new(IPAddress.Parse("10.0.0.2"), 80);

    [TestMethod]
    public async Task ExecuteAsync_AnotherTransferConnectsWhileOneRuns_EachReportsItsOwnEndPointsAndConnectTime()
    {
        ConnectionEndPointRecorder recorder = new();
        TaskCompletionSource firstMayEnd = new();

        Task<TransferResult> first = TransferAsync(recorder, Opened(FirstLocal, FirstRemote, 11), firstMayEnd.Task);
        TransferResult second = await TransferAsync(recorder, Opened(SecondLocal, SecondRemote, 22), Task.CompletedTask);
        firstMayEnd.SetResult();

        TransferReport report = (await first).Report!;
        Assert.AreEqual((FirstLocal, FirstRemote, 11L, 1), (report.LocalEndPoint, report.RemoteEndPoint, report.Timings!.Connect!.Connected!.Value, report.ConnectionCount));
        Assert.AreEqual((SecondLocal, SecondRemote, 22L, 1), (second.Report!.LocalEndPoint, second.Report.RemoteEndPoint, second.Report.Timings!.Connect!.Connected!.Value, second.Report.ConnectionCount));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherTransferFailsToConnectWhileOneRuns_EachReportsItsOwnErrorNumbers()
    {
        ConnectionEndPointRecorder recorder = new();
        TaskCompletionSource firstMayEnd = new();

        Task<TransferResult> first = TransferAsync(recorder, Refused(SocketError.ConnectionRefused, CurlProxyCode.Closed), firstMayEnd.Task);
        TransferResult second = await TransferAsync(recorder, Refused(SocketError.TimedOut, CurlProxyCode.LongHostname), Task.CompletedTask);
        firstMayEnd.SetResult();

        TransferReport report = (await first).Report!;
        Assert.AreEqual((ConnectionEndPointRecorder.OsErrnoOf(SocketError.ConnectionRefused), CurlProxyCode.Closed), (report.OsErrno, report.ProxyError));
        Assert.AreEqual((ConnectionEndPointRecorder.OsErrnoOf(SocketError.TimedOut), CurlProxyCode.LongHostname), (second.Report!.OsErrno, second.Report.ProxyError));
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherTransferRunsBetweenARedirectsHops_TheNextHopReportsItsOwnEarlierHop()
    {
        ConnectionEndPointRecorder recorder = new();
        TaskCompletionSource otherRan = new();

        Task<TransferResult> chain = RedirectedAsync(recorder, otherRan.Task);
        TransferResult second = await TransferAsync(recorder, Opened(SecondLocal, SecondRemote, 22), Task.CompletedTask, responseCode: 200);
        otherRan.SetResult();

        TransferReport report = (await chain).Report!;
        Assert.AreEqual((301, FirstLocal, FirstRemote), (report.ResponseCode, report.LocalEndPoint, report.RemoteEndPoint));
        Assert.AreEqual((200, SecondRemote), (second.Report!.ResponseCode, second.Report.RemoteEndPoint));
    }

    // One flow following a redirect: a hop answered 301, then, once it may, a hop that fails before it connects.
    private static async Task<TransferResult> RedirectedAsync(ConnectionEndPointRecorder recorder, Task mayFollow)
    {
        await TransferAsync(recorder, Opened(FirstLocal, FirstRemote, 11), Task.CompletedTask, responseCode: 301);
        await mayFollow;
        return await TransferAsync(recorder, connect: null, Task.CompletedTask, redirectsFollowed: 1);
    }

    // Not async: the caller's flow is then the one EndPointReportingProtocolHandler records into, as the redirect follower's is.
    private static Task<TransferResult> TransferAsync(ConnectionEndPointRecorder recorder, ConnectResult? connect, Task mayEnd, int responseCode = 0, int redirectsFollowed = 0)
    {
        ScriptedHandler handler = new(connect is null ? null : new EndPointRecordingConnector(new AnsweringConnector(connect), recorder), mayEnd, responseCode);
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("dict://h/x"),
            Output = Stream.Null,
            Http = new Curl.Protocol.Abstractions.HttpRequestOptions { RedirectsFollowed = redirectsFollowed },
        };
        return new EndPointReportingProtocolHandler(handler, recorder).ExecuteAsync(context).AsTask();
    }

    private static ConnectResult Opened(IPEndPoint local, IPEndPoint remote, long connected) =>
        ConnectResult.Connected(new SilentConnection(remote), new ConnectTimings(0, null, connected, null), local);

    private static ConnectResult Refused(SocketError socketError, CurlProxyCode proxyError) =>
        ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused", null, lastSocketError: socketError, proxyError: proxyError);

    /// <summary>Connects once when it has a connector, then ends once it is let to, with the status it is given.</summary>
    private sealed class ScriptedHandler(IConnector? connector, Task mayEnd, int responseCode) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => [];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            if (connector is not null)
            {
                await connector.ConnectAsync(new ConnectTarget("h", 1, false), context.CancellationToken);
            }

            await mayEnd;
            return TransferResult.Failure(CurlExitCode.RecvError, "ended") with { Report = responseCode == 0 ? null : new TransferReport { ResponseCode = responseCode } };
        }
    }

    private sealed class AnsweringConnector(ConnectResult answer) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(answer);

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            ValueTask.FromResult(answer);
    }

    private sealed class SilentConnection(IPEndPoint remote) : IConnection
    {
        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => remote;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
