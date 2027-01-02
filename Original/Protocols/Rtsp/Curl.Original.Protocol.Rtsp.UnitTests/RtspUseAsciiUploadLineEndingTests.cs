using System.Text;
using Curl.Original.Protocol.Rtsp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Rtsp;

/// <summary>
/// Pins what <c>-B</c> (<c>CURLOPT_TRANSFERTEXT</c>) does to an RTSP request body. Measured
/// with libcurl 8.24.0 on Linux (BL-7709): an <c>ANNOUNCE</c> or <c>SET_PARAMETER</c> body goes
/// out with each bare line feed as CRLF under the <c>Content-Length</c> of the unconverted
/// body, and nothing is refused, unlike <c>--crlf</c>. On Windows the body goes out as it is.
/// </summary>
[TestClass]
public sealed class RtspUseAsciiUploadLineEndingTests
{
    [TestMethod]
    [DataRow(true, "a\r\nb\r\n", DisplayName = "-B off Windows converts")]
    [DataRow(false, "a\nb\n", DisplayName = "-B on Windows does not")]
    public async Task ExecuteAsync_BodyWithUseAscii_ConvertsLineEndingsWhereCurlDoes(bool convertsAsciiUploads, string sentBody)
    {
        var server = new ScriptedConnection(Encoding.Latin1.GetBytes("RTSP/1.0 200 OK\r\nCSeq: 1\r\n\r\n"));
        var settings = new RtspRequestSettings
        {
            Kind = RtspRequestKind.Announce,
            SessionId = "s1",
            Body = "a\nb\n"u8.ToArray(),
        };
        var handler = new RtspProtocolHandler(new RecordingConnector(ConnectResult.Connected(server)), new RecordingAuthenticator(), null, settings)
        {
            ConvertsAsciiUploads = convertsAsciiUploads,
        };

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("rtsp://127.0.0.1:47950/media"),
            Output = new MemoryStream(),
            UseAscii = true,
        });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        string sent = Encoding.Latin1.GetString(server.Sent);
        Assert.Contains("Content-Length: 4\r\n", sent);
        Assert.EndsWith("\r\n\r\n" + sentBody, sent);
    }
}
