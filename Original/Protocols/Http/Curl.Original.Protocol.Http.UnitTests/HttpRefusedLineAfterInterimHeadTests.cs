using System.Text;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using HttpRequestOptions = Curl.Protocol.Abstractions.HttpRequestOptions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins what is kept of bytes refused as a status line after a <c>103</c> head (BL-7403), as curl 8.24.0 keeps them
/// (measured with its official Windows build through <c>Record-CurlExchange.ps1</c>).
/// </summary>
[TestClass]
public sealed class HttpRefusedLineAfterInterimHeadTests
{
    private const string Interim = "HTTP/1.1 103 E\r\n\r\n";

    [TestMethod]
    [DataRow("\r", "\r", false)]
    [DataRow("\r\n", "\r\n", false)]
    [DataRow("\n", "\n", false)]
    [DataRow("\r\r", "\r\r", false)]
    [DataRow("bad\r\n", "", true)]
    public async Task ExecuteAsync_RefusedStatusLineAfterAnInterimHead_KeepsOnlyALineEnding(string refused, string kept, bool drawsInvalid)
    {
        RecordingTransferEvents events = new();
        MemoryStream headers = new();

        TransferResult result = await new HttpProtocolHandler(QueueConnector.For(new ScriptedConnection(Encoding.Latin1.GetBytes(Interim + refused), 65536)), new SilentAuthenticator())
            .ExecuteAsync(new TransferContext
            {
                Url = CurlUrl.Parse("http://127.0.0.1:27403/"),
                Output = new MemoryStream(),
                HeaderOutput = headers,
                Events = events,
                Http = new HttpRequestOptions { Version = HttpVersionPreference.Http11 },
            });

        Assert.AreEqual(CurlExitCode.WeirdServerReply, result.ExitCode);
        Assert.AreEqual(Interim + kept, Encoding.Latin1.GetString(headers.ToArray()));
        Assert.AreEqual((Interim + kept).Length, result.Report!.HeaderSize);
        CollectionAssert.Contains(events.Events.ToList(), "< " + refused);
        Assert.AreEqual(drawsInvalid, events.Events.Contains("* Invalid response header"));
    }
}
