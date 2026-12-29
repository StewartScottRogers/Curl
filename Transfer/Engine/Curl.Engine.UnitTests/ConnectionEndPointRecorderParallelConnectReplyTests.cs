using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7615: under <c>-Z</c> the transfers share one recorder, and each reports its own proxy's CONNECT reply,
/// also when another transfer started and connected while it ran.
/// </summary>
[TestClass]
public sealed class ConnectionEndPointRecorderParallelConnectReplyTests
{
    [TestMethod]
    public async Task ExecuteAsync_AnHttpTransferConnectsWhileAnFtpTransferRuns_EachReportsItsOwnReply()
    {
        ConnectionEndPointRecorder recorder = new();
        TaskCompletionSource ftpMayEnd = new();
        TaskCompletionSource httpMayEnd = new();
        httpMayEnd.SetResult();
        ConnectResult ftpReply = ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused", null, 0, 403, connectReplyHeadersStored: 2, proxyConnectHeaderBytes: 40);
        ConnectResult httpReply = ConnectResult.Connected(new SilentConnection(), null, proxyConnectResponseCode: 200, connectReplyHeadersStored: 5, proxyConnectHeaderBytes: 90);

        Task<TransferResult> ftp = TransferAsync(recorder, "ftp", ftpReply, ftpMayEnd.Task);
        TransferResult http = await TransferAsync(recorder, "http", httpReply, httpMayEnd.Task);
        ftpMayEnd.SetResult();

        TransferReport ftpReport = (await ftp).Report!;
        Assert.AreEqual((403, 2, 40L), (ftpReport.ProxyConnectResponseCode, ftpReport.HeaderCount, ftpReport.HeaderSize));
        Assert.AreEqual((200, 5, 90L), (http.Report!.ProxyConnectResponseCode, http.Report.HeaderCount, http.Report.HeaderSize));
    }

    private static async Task<TransferResult> TransferAsync(ConnectionEndPointRecorder recorder, string scheme, ConnectResult reply, Task mayEnd)
    {
        ConnectingHandler handler = new(new EndPointRecordingConnector(new AnsweringConnector(reply), recorder), mayEnd);
        TransferContext context = new() { Url = CurlUrl.Parse($"{scheme}://h/x"), Output = Stream.Null };
        return await new EndPointReportingProtocolHandler(handler, recorder).ExecuteAsync(context);
    }

    /// <summary>Connects once, then fails once it is let to.</summary>
    private sealed class ConnectingHandler(IConnector connector, Task mayEnd) : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes => [];

        public async ValueTask<TransferResult> ExecuteAsync(ITransferContext context)
        {
            await connector.ConnectAsync(new ConnectTarget("h", 1, false), context.CancellationToken);
            await mayEnd;
            return TransferResult.Failure(CurlExitCode.RecvError, "ended");
        }
    }

    private sealed class AnsweringConnector(ConnectResult reply) : IConnector
    {
        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(reply);

        public ValueTask<ConnectResult> ConnectMultiplexedSessionAsync(ConnectTarget target, Func<IMultiplexedConnection, IConnection> openSession, CancellationToken cancellationToken) =>
            ValueTask.FromResult(reply);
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
