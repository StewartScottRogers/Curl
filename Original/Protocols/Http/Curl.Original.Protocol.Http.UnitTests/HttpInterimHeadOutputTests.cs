using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7383: a 1xx head goes to the header output when it arrives, also while an HTTP/2 upload is held up, and once
/// only, as curl 8.24.0 writes it. In every test the server sends its final answer only after the header output holds the
/// 1xx head, so a transfer that keeps it until then does not end.
/// </summary>
[TestClass]
public sealed class HttpInterimHeadOutputTests
{
    private const string Continue = "HTTP/2 100 \r\n\r\n";

    private static readonly TimeSpan NeverArrives = TimeSpan.FromSeconds(30);

    private readonly HpackEncoder server = new();

    private readonly PushedBytesConnection peer = new();

    private readonly RecordingTransferEvents events = new();

    private readonly FakeTimeProvider time = new(DateTimeOffset.UnixEpoch);

    [TestMethod]
    [DataRow(false, DisplayName = "the peer takes no DATA")]
    [DataRow(true, DisplayName = "the window is used up")]
    public async Task ExecuteAsync_100sArriveWhileAnHttp2UploadIsHeldUp_WritesEachAtOnce(bool byTheWindow)
    {
        DataHoldingConnection holding = new(peer);
        ExpectedTextStream headers = new();
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));

        Task<TransferResult> transfer = StartAsync(byTheWindow ? peer : holding, headers, new byte[200_000]);
        await (byTheWindow ? peer.ReadsAskedAsync(2) : holding.DataHeld).WaitAsync(NeverArrives);
        peer.Push(Head("100"));
        await headers.HoldsAsync(Continue).WaitAsync(NeverArrives);
        peer.Push(Head("100"));
        await headers.HoldsAsync(Continue + Continue).WaitAsync(NeverArrives);
        peer.Push(Head("413", endsStream: true));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Continue + Continue + "HTTP/2 413 \r\n\r\n", headers.Text);
        Assert.AreEqual(2, events.Events.Count(line => line == "< HTTP/2 100 \r\n"));
    }

    [TestMethod]
    [DataRow(true, DisplayName = "the 100 comes after the wait ran out")]
    [DataRow(false, DisplayName = "the 100 ends the wait")]
    public async Task ExecuteAsync_A100ForAnExpectingHttp2UploadThatIsThenHeldUp_WritesItAtOnce(bool waitRunsOut)
    {
        DataHoldingConnection holding = new(peer);
        ExpectedTextStream headers = new();
        peer.Push(Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])));

        Task<TransferResult> transfer = StartAsync(holding, headers, new byte[200_000], "Expect: 100-continue");
        if (waitRunsOut)
        {
            time.Advance(HttpRequestOptions.DefaultContinueWait);
            await holding.DataHeld.WaitAsync(NeverArrives);
        }

        peer.Push(Head("100"));
        await headers.HoldsAsync(Continue).WaitAsync(NeverArrives);
        await holding.DataHeld.WaitAsync(NeverArrives);
        peer.Push(Head("103"));
        await headers.HoldsAsync(Continue + "HTTP/2 103 \r\n\r\n").WaitAsync(NeverArrives);
        peer.Push(Head("413", endsStream: true));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(Continue + "HTTP/2 103 \r\n\r\nHTTP/2 413 \r\n\r\n", headers.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_A103BeforeAnHttp1Response_WritesItAtOnce()
    {
        const string EarlyHints = "HTTP/1.1 103 Early Hints\r\nLink: </a>\r\n\r\n";
        const string Final = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n";
        ExpectedTextStream headers = new();

        Task<TransferResult> transfer = StartAsync(peer, headers, body: null, version: HttpVersionPreference.Http11);
        peer.Push(Encoding.Latin1.GetBytes(EarlyHints));
        await headers.HoldsAsync(EarlyHints).WaitAsync(NeverArrives);
        peer.Push(Encoding.Latin1.GetBytes(Final));
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(EarlyHints + Final, headers.Text);
    }

    [TestMethod]
    public async Task ExecuteAsync_TheHeaderOutputFailsOnA103_FailsWith23AndReportsThe103()
    {
        using FailingWriteStream headers = new(failingWrite: 2, new IOException("full"));

        Task<TransferResult> transfer = StartAsync(peer, headers, body: null, version: HttpVersionPreference.Http11);
        peer.Push("HTTP/1.1 103 Early Hints\r\nLink: </a>\r\n\r\n"u8.ToArray());
        TransferResult result = await transfer.WaitAsync(NeverArrives);

        Assert.AreEqual(CurlExitCode.WriteError, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(103, result.Report!.ResponseCode);
        CollectionAssert.AreEqual(new[] { 26, 12 }, headers.WriteSizes);
    }

    private byte[] Head(string status, bool endsStream = false) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", status)]), isEndStream: endsStream, isEndHeaders: true));

    private Task<TransferResult> StartAsync(IConnection connection, Stream headers, byte[]? body, string expect = "Expect:", HttpVersionPreference version = HttpVersionPreference.Http2PriorKnowledge)
    {
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("http://h/x"),
            Output = new MemoryStream(),
            HeaderOutput = headers,
            Events = events,
            TimeProvider = time,
            Http = new HttpRequestOptions
            {
                Version = version,
                Headers = [expect],
                Body = body is null ? null : new BytesBody(body, "application/x-www-form-urlencoded"),
            },
        };

        return new HttpProtocolHandler(QueueConnector.For(connection), new SilentAuthenticator()).ExecuteAsync(context).AsTask();
    }
}
