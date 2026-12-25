using System.Text;
using Curl.Http2;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Probes BL-6811 against curl 8.24.0's HTTP/2 and HTTP/3 trailer fixes: <c>http2: do not deliver response trailers
/// twice</c> (the second POST's trailers, then RST_STREAM NO_ERROR and GOAWAY, are kept once) and <c>http3: deliver
/// response trailers as trailers, do not process as headers</c> (a trailer is kept as a trailer line and never joins the
/// response head, so a <c>set-cookie</c> or <c>location</c> in it takes no effect).
/// </summary>
[TestClass]
public sealed class Http2Http3TrailerProbeTests
{
    private const string TrailerLines = "set-cookie: a=b\r\nlocation: /elsewhere\r\n";

    [TestMethod]
    public async Task ReadToEndAsync_Http2TrailersThenResetNoErrorAndGoAway_KeepsEachTrailerLineOnce()
    {
        HpackEncoder server = new();
        byte[] scripted =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "200")]), isEndStream: false, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, "hi"u8.ToArray(), isEndStream: false)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, server.Encode([new("set-cookie", "a=b"), new("location", "/elsewhere")]), isEndStream: true, isEndHeaders: true)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateRstStream(1, Http2ErrorCode.NoError)),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateGoAway(1, Http2ErrorCode.NoError, ReadOnlyMemory<byte>.Empty)),
        ];
        Http2StreamConnection stream = (Http2StreamConnection)new Http2Session(new ScriptedConnection(scripted, 65536)).CreateStream("http", 0, false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes("GET /t HTTP/1.1\r\nHost: h\r\n\r\n"), CancellationToken.None);

        string response = await ReadAllAsync(stream);

        Assert.DoesNotContain("set-cookie", response, "a trailer is no part of the response head");
        Assert.AreEqual(TrailerLines, Encoding.Latin1.GetString(stream.TrailerBytes.Span));
    }

    [TestMethod]
    public async Task ReadToEndAsync_Http3TrailersAfterTheBody_KeepsThemAsTrailersOutsideTheHead()
    {
        QpackEncoder encoder = new(0, 0);
        byte[] scripted =
        [
            .. new Http3HeadersFrame(encoder.EncodeFieldSection(0, [new(":status", "200")])).ToBytes(),
            .. new Http3DataFrame("hi"u8.ToArray()).ToBytes(),
            .. new Http3HeadersFrame(encoder.EncodeFieldSection(0, [new("set-cookie", "a=b"), new("location", "/elsewhere")])).ToBytes(),
        ];
        IHttpStreamConnection stream = new Http3Session(new FakeMultiplexedConnection(new FakeMultiplexedStream(0, scripted))).CreateStream("https", 0, ignoresBody: false);
        await stream.WriteAsync("GET /t HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);

        string response = await ReadAllAsync(stream);

        Assert.DoesNotContain("set-cookie", response, "a trailer is no part of the response head");
        Assert.AreEqual(TrailerLines, Encoding.Latin1.GetString(stream.TrailerBytes.Span));
    }

    private static async Task<string> ReadAllAsync(IHttpStreamConnection stream)
    {
        StringBuilder text = new();
        byte[] buffer = new byte[256];
        for (int read = await stream.ReadAsync(buffer, CancellationToken.None); read > 0; read = await stream.ReadAsync(buffer, CancellationToken.None))
        {
            text.Append(Encoding.Latin1.GetString(buffer, 0, read));
        }

        return text.ToString();
    }
}
