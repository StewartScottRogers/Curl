using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-540 on <see cref="HttpProtocolHandler" />: the head lines read before a transfer fails or
/// <c>-m</c> ends it are written to <c>-D</c>, a <c>103</c>'s included, and its status reported, over HTTP/1.1 and
/// HTTP/2, as curl 8.24.0 does (official Windows build, measured).
/// </summary>
[TestClass]
public sealed class FitnessStd540Tests
{
    private const string Interim = "HTTP/1.1 103 Info\r\nLink: </a>\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(Interim)]
    [DataRow(Interim + "HTTP/1.1 101 Sw\r\n")]
    [DataRow("HTTP/1.1 103 Info\r\nLink: </a>\r\n")]
    [DataRow("HTTP/1.1 200 OK\r\nX-A: 1\r\nX-B: 2\r\n")]
    public async Task ExecuteAsync_CancelledWaitingForTheRestOfTheHead_WritesTheLinesRead(string reply)
    {
        var connection = new StalledConnection(Encoding.Latin1.GetBytes(reply), 65536);
        using var cancellation = new CancellationTokenSource();
        MemoryStream headers = new();
        TransferContext context = Context(headers, HttpVersionPreference.Http11, cancellation.Token);

        Task<TransferResult> transfer = Handler(connection).ExecuteAsync(context).AsTask();
        await connection.Stalled;
        await cancellation.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => transfer);

        Assert.AreEqual(reply, Encoding.Latin1.GetString(headers.ToArray()));
    }

    [TestMethod]
    [DataRow("HTTP/1.7 200 OK\r\n\r\n")]
    [DataRow("HTTP/4 200\r\n\r\n")]
    public async Task ExecuteAsync_StatusLineRefusedAfterAnInterimHead_KeepsThatHead(string after)
    {
        MemoryStream headers = new();

        TransferResult result = await Handler(new ScriptedConnection(Encoding.Latin1.GetBytes(Interim + after), 65536))
            .ExecuteAsync(Context(headers, HttpVersionPreference.Http11, CancellationToken.None));

        Diagnostics.Act("exit code, response code", $"{result.ExitCode}, {result.Report?.ResponseCode}");
        Assert.AreEqual(CurlExitCode.UnsupportedProtocol, result.ExitCode);
        Assert.AreEqual(103, result.Report!.ResponseCode);
        Assert.AreEqual(Interim, Encoding.Latin1.GetString(headers.ToArray()));
    }

    [TestMethod]
    public async Task ExecuteAsync_Http2ConnectionClosedAfterA103_KeepsThatHead()
    {
        byte[] served =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettingsAcknowledgement()),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([new(":status", "103")]), isEndStream: false, isEndHeaders: true)),
        ];
        MemoryStream headers = new();

        TransferResult result = await Handler(new ScriptedConnection(served, 65536))
            .ExecuteAsync(Context(headers, HttpVersionPreference.Http2PriorKnowledge, CancellationToken.None));

        Diagnostics.Act("exit code, response code", $"{result.ExitCode}, {result.Report?.ResponseCode}");
        Assert.AreEqual(CurlExitCode.Http2, result.ExitCode);
        Assert.AreEqual(103, result.Report!.ResponseCode);
        Assert.AreEqual("HTTP/2 103 \r\n\r\n", Encoding.Latin1.GetString(headers.ToArray()));
    }

    private static HttpProtocolHandler Handler(IConnection connection) => new(QueueConnector.For(connection), new SilentAuthenticator());

    private static TransferContext Context(Stream headers, HttpVersionPreference version, CancellationToken cancellationToken) => new()
    {
        Url = CurlUrl.Parse("http://127.0.0.1:21540/"),
        Output = new MemoryStream(),
        HeaderOutput = headers,
        Events = new RecordingTransferEvents(),
        Http = new HttpRequestOptions { Version = version },
        CancellationToken = cancellationToken,
    };
}
