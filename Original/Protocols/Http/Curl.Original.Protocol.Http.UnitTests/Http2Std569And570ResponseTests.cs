using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-569 and STD-570 over HTTP/2: what curl 8.24.0 takes, drops and refuses, measured with
/// <c>Record-CurlExchange.ps1</c> (BL-7048).
/// </summary>
[TestClass]
public sealed class Http2Std569And570ResponseTests
{
    [TestMethod]
    [DataRow("103", "9")]
    [DataRow("103", "0")]
    public async Task ReadAsync_AContentLengthInAnInformationalHead_FailsWith92(string status, string length)
    {
        (string read, CurlExitCode? exit) = await ReadAsync(
            Head(false, (":status", status), ("content-length", length)), Head(true, (":status", "200")));

        Assert.AreEqual($"HTTP/2 {status} \r\n", read);
        Assert.AreEqual(CurlExitCode.Http2Stream, exit);
    }

    [TestMethod]
    [DataRow("200", "3")]
    [DataRow("204", null)]
    public async Task ReadAsync_AContentLengthInTrailersThatMayCarryNone_FailsWith92(string status, string? length)
    {
        (string, string)[] head = length is null ? [(":status", status)] : [(":status", status), ("content-length", length)];

        (_, CurlExitCode? exit) = await ReadAsync(Head(false, head), Data(false, length is null ? "" : "ok\n"), Head(true, ("content-length", "0")));

        Assert.AreEqual(CurlExitCode.Http2Stream, exit);
    }

    [TestMethod]
    public async Task ReadAsync_TrailersPromisingAnotherLength_FailsWith92WithoutWritingThem()
    {
        (string read, CurlExitCode? exit, _) = await ReadWithTrailersAsync(Head(false, (":status", "200")), Data(false, "ok\n"), Head(true, ("content-length", "9")));

        Assert.AreEqual(CurlExitCode.Http2Stream, exit);
        Assert.AreEqual("", read);
    }

    [TestMethod]
    public async Task ReadAsync_TrailersPromisingTheBodysLength_AreKept()
    {
        (string trailers, CurlExitCode? exit, _) = await ReadWithTrailersAsync(Head(false, (":status", "200")), Data(false, "ok\n"), Head(true, ("content-length", "3")));

        Assert.IsNull(exit);
        Assert.AreEqual("content-length: 3\r\n", trailers);
    }

    [TestMethod]
    [DataRow("a\u0001b")]
    [DataRow("a\u007Fb")]
    public async Task ReadAsync_AValueWithAControlCharacter_DropsTheField(string value)
    {
        (string read, _) = await ReadAsync(Head(true, (":status", "200"), ("x-a", value), ("x-b", " kept\t")));

        Assert.AreEqual("HTTP/2 200 \r\nx-b:  kept\t\r\n\r\n", read);
    }

    [TestMethod]
    public async Task ReadAsync_APeerClosingAfterTheHeadBeforeAnyBody_FailsWith16()
    {
        (string read, CurlExitCode? exit) = await ReadAsync(Head(false, (":status", "200"), ("content-length", "5")));

        Assert.AreEqual("HTTP/2 200 \r\ncontent-length: 5\r\n\r\n", read);
        Assert.AreEqual(CurlExitCode.Http2, exit);
    }

    [TestMethod]
    public async Task ReadAsync_AFrameOtherThanDataCutOffBeforeAnyBody_FailsWith16()
    {
        (_, CurlExitCode? exit) = await ReadAsync(Head(false, (":status", "200")), Convert.FromHexString("000008060000000000616263"));

        Assert.AreEqual(CurlExitCode.Http2, exit);
    }

    private static byte[] Head(bool isEndStream, params (string Name, string Value)[] fields) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode([.. fields.Select(field => new HeaderField(field.Name, field.Value))]), isEndStream, isEndHeaders: true));

    private static byte[] Data(bool isEndStream, string data) =>
        Http2FrameCodec.Serialize(Http2FrameFactory.CreateData(1, Encoding.ASCII.GetBytes(data), isEndStream));

    private static async Task<(string Read, CurlExitCode? Exit)> ReadAsync(params byte[][] frames)
    {
        (_, CurlExitCode? exit, string read) = await ReadWithTrailersAsync(frames);
        return (read, exit);
    }

    private static async Task<(string Trailers, CurlExitCode? Exit, string Read)> ReadWithTrailersAsync(params byte[][] frames)
    {
        byte[] scripted = [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. frames.SelectMany(frame => frame)];
        Http2StreamConnection stream = (Http2StreamConnection)new Http2Session(new ScriptedConnection(scripted, 65536)).CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync("GET /x HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);

        StringBuilder read = new();
        byte[] buffer = new byte[256];
        CurlExitCode? exit = null;
        try
        {
            int count;
            while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                read.Append(Encoding.Latin1.GetString(buffer, 0, count));
            }
        }
        catch (HttpTransferException exception)
        {
            exit = exception.ExitCode;
        }

        return (Encoding.Latin1.GetString(stream.TrailerBytes.Span), exit, read.ToString());
    }
}
