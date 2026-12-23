using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>Pins BL-7111: the <c>content-length</c> of a 204 over HTTP/2, measured with curl 8.24.0.</summary>
[TestClass]
public sealed class Http2NoContentContentLengthTests
{
    [TestMethod]
    [DataRow("3")]
    [DataRow("00")]
    public async Task ReadAsync_A204WithAContentLengthOtherThanZero_FailsWith92AfterTheFieldsBeforeIt(string length)
    {
        (string read, HttpTransferException? failure) = await ReadAsync(
            new(":status", "204"), new("x-a", "1"), new("content-length", length), new("x-b", "2"));

        Assert.AreEqual("HTTP/2 204 \r\nx-a: 1\r\n", read);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure?.ExitCode);
        Assert.AreEqual($"Invalid HTTP header field was received: frame type: 1, stream: 1, name: [content-length], value: [{length}]", failure?.Message);
    }

    [TestMethod]
    public async Task ReadAsync_A204WithContentLengthZero_LeavesThatFieldOutOfTheHead()
    {
        (string read, HttpTransferException? failure) = await ReadAsync(
            new(":status", "204"), new("content-length", "0"), new("x-b", "2"));

        Assert.IsNull(failure);
        Assert.AreEqual("HTTP/2 204 \r\nx-b: 2\r\n\r\n", read);
    }

    [TestMethod]
    public async Task ReadAsync_A204WithASecondContentLengthZero_FailsWith92AfterTheStatusLine()
    {
        (string read, HttpTransferException? failure) = await ReadAsync(
            new(":status", "204"), new("content-length", "0"), new("content-length", "0"));

        Assert.AreEqual("HTTP/2 204 \r\n", read);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure?.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_A200WithContentLengthZero_KeepsThatField()
    {
        (string read, HttpTransferException? failure) = await ReadAsync(new(":status", "200"), new("content-length", "0"));

        Assert.IsNull(failure);
        Assert.AreEqual("HTTP/2 200 \r\ncontent-length: 0\r\n\r\n", read);
    }

    private static async Task<(string Read, HttpTransferException? Failure)> ReadAsync(params HeaderField[] fields)
    {
        byte[] scripted =
        [
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])),
            .. Http2FrameCodec.Serialize(Http2FrameFactory.CreateHeaders(1, new HpackEncoder().Encode(fields), isEndStream: true, isEndHeaders: true)),
        ];
        Http2StreamConnection stream = (Http2StreamConnection)new Http2Session(new ScriptedConnection(scripted, 65536)).CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync("GET /x HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);

        StringBuilder read = new();
        byte[] buffer = new byte[256];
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
            return (read.ToString(), exception);
        }

        return (read.ToString(), null);
    }
}
