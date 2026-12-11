using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-438: RTSP 1xx handling as curl 8.23.0 has it. A 1xx reply followed by nothing fails with 52, a 101 is not
/// skipped, a 1xx reply's Content-Length is ignored, and a timeout after a 1xx reply keeps its status and head size.
/// </summary>
[TestClass]
public sealed class FitnessStd438Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";
    private const string Continue = "RTSP/1.0 100 Continue\r\nCSeq: 1\r\n\r\n";
    private const string Final = "RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: 5\r\n\r\nhello";

    private static RtspProtocolHandler Handler(IConnection server) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, null, new RtspSessionState());

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    private static ValueTask<TransferResult> RunAsync(IConnection server, CancellationToken cancellationToken = default) =>
        Handler(server).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream(), CancellationToken = cancellationToken });

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyThenClose_FailsWith52AndKeepsTheInterimStatusAndHeadSize()
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Bytes(Continue)));

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual("Empty reply from server", result.ErrorMessage);
        Assert.AreEqual(100, result.Report?.ResponseCode);
        Assert.AreEqual(34, result.Report?.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_SwitchingProtocolsReply_IsNotSkippedAndFailsWith52()
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Bytes("RTSP/1.0 101 Foo\r\nCSeq: 1\r\n\r\n" + Final)));

        Assert.AreEqual(CurlExitCode.GotNothing, result.ExitCode);
        Assert.AreEqual(101, result.Report?.ResponseCode);
        Assert.AreEqual(29, result.Report?.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyWithContentLength_ReadsItsBodyAsTheNextHeadAndFailsWith8()
    {
        string interim = "RTSP/1.0 100 Continue\r\nCSeq: 1\r\nContent-Length: 3\r\n\r\n";

        TransferResult result = await RunAsync(new ScriptedConnection(Bytes(interim + "abc" + Final)));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Invalid status line", result.ErrorMessage);
        Assert.AreEqual(100, result.Report?.ResponseCode);
        Assert.AreEqual(73, result.Report?.HeaderSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_InterimReplyThenAnInvalidContentLengthHead_KeepsTheSecondHeadsStatus()
    {
        TransferResult result = await RunAsync(new ScriptedConnection(Bytes(Continue + "RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: -1\r\n\r\n")));

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual("Invalid Content-Length: value", result.ErrorMessage);
        Assert.AreEqual(200, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_FrameBetweenTheInterimAndTheFinalReplyWithASink_HandsTheFrameToTheSinkAndReadsTheFinalReply()
    {
        var session = new RtspSessionState();
        session.AcceptTransport("RTP/AVP/TCP;interleaved=0-1");
        var sink = new RecordingInterleaveSink();
        var handler = new RtspProtocolHandler(
            new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(Bytes(Continue + "$\0\0\u0002ab" + Final)))), new RecordingAuthenticator(), sink, null, session);

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(200, result.Report?.ResponseCode);
        Assert.HasCount(1, sink.Frames);
    }

    [TestMethod]
    public async Task ExecuteAsync_TimeoutAfterInterimReply_CarriesTheInterimStatusAndHeadSize()
    {
        using var cancellation = new CancellationTokenSource();
        var server = new CancelAfterConnection(Bytes(Continue), cancellation);

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await RunAsync(server, cancellation.Token));

        var report = cancelled.Data["Curl.Engine.TransferReport"] as TransferReport;
        Assert.AreEqual(100, report?.ResponseCode);
        Assert.AreEqual(34, report?.HeaderSize);
    }

    /// <summary>Takes the request, sends <c>first</c>, then cancels the transfer when the next read is made.</summary>
    private sealed class CancelAfterConnection(byte[] first, CancellationTokenSource cancellation) : IConnection
    {
        private bool sent;

        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            if (!sent)
            {
                sent = true;
                first.CopyTo(buffer);
                return first.Length;
            }

            await cancellation.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return 0;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
