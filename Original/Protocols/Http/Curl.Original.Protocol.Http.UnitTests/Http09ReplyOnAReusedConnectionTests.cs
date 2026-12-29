using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins that a reply without a status line on a connection that answered before is refused with and without
/// <c>--http0.9</c>, and the <c>-v</c> lines curl 8.24.0 writes for it on Windows and Linux (BL-7529).
/// </summary>
[TestClass]
public sealed class Http09ReplyOnAReusedConnectionTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExecuteAsync_SecondReplyHasNoStatusLine_IsAnInvalidStatusLine(bool allowsHttp09)
    {
        SessionHoldingConnection connection = new(new TurnTakingConnection(65536, "HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n", "hello\n"));
        RecordingTransferEvents events = new();

        TransferResult first = await ExecuteAsync(connection, new RecordingTransferEvents(), allowsHttp09);
        TransferResult second = await ExecuteAsync(connection, events, allowsHttp09);

        Assert.AreEqual(CurlExitCode.Ok, first.ExitCode, first.ErrorMessage);
        Assert.AreEqual(CurlExitCode.WeirdServerReply, second.ExitCode);
        Assert.AreEqual("Invalid status line", second.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "* Invalid status line", "< hello\n", "* Invalid response header" },
            events.Events.SkipWhile(line => line != "* Invalid status line").Take(3).ToArray());
    }

    private static async Task<TransferResult> ExecuteAsync(IConnection connection, ITransferEvents events, bool allowsHttp09) =>
        await new HttpProtocolHandler(new QueueConnector(ConnectResult.Connected(connection, null, isReused: true)), new ScriptedAuthenticator(null, null)).ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("http://example.com/"),
            Output = new MemoryStream(),
            Events = events,
            Http = new HttpRequestOptions { AllowHttp09Reply = allowsHttp09 },
        });
}
