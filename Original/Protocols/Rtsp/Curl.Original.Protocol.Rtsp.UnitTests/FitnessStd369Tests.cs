using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins STD-369 (ADR-1569): the curl tool's <c>OPTIONS *</c> writes its reply body, a body the server closes short of its
/// <c>Content-Length</c> fails with 18, and a body read <c>-m</c> cancels carries the reply's report, as curl 8.23.0 does.
/// </summary>
[TestClass]
public sealed class FitnessStd369Tests
{
    private const string Url = "rtsp://127.0.0.1:47951/x";

    private static RtspProtocolHandler Handler(ScriptedConnection server, RtspRequestSettings? settings = null) =>
        new(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, settings, new RtspSessionState());

    private static byte[] Reply(int length, string body) =>
        Encoding.Latin1.GetBytes($"RTSP/1.0 200 OK\r\nCSeq: 1\r\nContent-Length: {length}\r\n\r\n{body}");

    [TestMethod]
    public async Task ExecuteAsync_ToolTransferCompleteBody_WritesTheBody()
    {
        var output = new MemoryStream();

        TransferResult result = await Handler(new ScriptedConnection(Reply(5, "hello"))).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = output });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual("hello", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(5, result.Report?.DownloadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ToolTransferBodyWithNoBody_WritesNothing()
    {
        var output = new MemoryStream();

        TransferResult result = await Handler(new ScriptedConnection(Reply(5, "hello"))).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = output, NoBody = true });

        Assert.AreEqual(0, output.Length);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyClosedShort_FailsWith18AndKeepsTheBytes()
    {
        var output = new MemoryStream();

        TransferResult result = await Handler(new ScriptedConnection(Reply(50, "short"))).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = output });

        Assert.AreEqual(CurlExitCode.PartialFile, result.ExitCode);
        Assert.AreEqual("transfer closed with 45 bytes remaining to read", result.ErrorMessage);
        Assert.AreEqual("short", Encoding.Latin1.GetString(output.ToArray()));
        Assert.AreEqual(200, result.Report?.ResponseCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_BodyCancelledWhileRead_CarriesTheReplyReportOnTheCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var output = new CancellingStream(cancellation);
        var context = new TransferContext { Url = CurlUrl.Parse(Url), Output = output, CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsAsync<OperationCanceledException>(
            async () => await Handler(new ScriptedConnection(Reply(50, "short"))).ExecuteAsync(context));

        Assert.AreEqual(200, (cancelled.Data["Curl.Engine.TransferReport"] as TransferReport)?.ResponseCode);
    }

    private sealed class CancellingStream(CancellationTokenSource cancellation) : MemoryStream
    {
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            return base.WriteAsync(buffer, cancellationToken);
        }
    }
}
