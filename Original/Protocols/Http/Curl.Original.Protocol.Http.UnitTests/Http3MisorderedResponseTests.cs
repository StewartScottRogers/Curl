using System.Text;
using Curl.Http2;
using Curl.Http3;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins BL-7014: the HTTP/3 responses curl 8.24.0's nghttp3 build fails with exit 56 -
/// <c>DATA</c> or a second trailer section after the trailers, and a 204 with a
/// <c>Content-Length</c> other than <c>0</c> - and the <c>content-length: 0</c> it drops from a
/// 204's head (measured with <c>Record-CurlExchange.ps1 -Http3Frames</c>).
/// </summary>
[TestClass]
public sealed class Http3MisorderedResponseTests
{
    private const string Failure = "ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE";

    [TestMethod]
    public async Task ReadAsync_DataAfterTheTrailers_FailsWith56AfterTheBodyBeforeThem()
    {
        (string read, HttpTransferException? failure, IHttpStreamConnection stream) = await ReadAsync(
            Headers(new HeaderField(":status", "200")), Data("ok\n"), Headers(new HeaderField("x-t", "1")), Data("more"));

        Assert.AreEqual("HTTP/3 200 \r\n\r\nok\n", read);
        Assert.AreEqual("x-t: 1\r\n", Encoding.Latin1.GetString(stream.TrailerBytes.Span));
        Assert.AreEqual(CurlExitCode.RecvError, failure?.ExitCode);
        Assert.AreEqual(Failure, failure?.Message);
    }

    [TestMethod]
    public async Task ReadAsync_ASecondTrailerSection_FailsWith56KeepingOnlyTheFirst()
    {
        (_, HttpTransferException? failure, IHttpStreamConnection stream) = await ReadAsync(
            Headers(new HeaderField(":status", "200")), Data("ok\n"), Headers(new HeaderField("x-t", "1")), Headers(new HeaderField("x-u", "2")));

        Assert.AreEqual("x-t: 1\r\n", Encoding.Latin1.GetString(stream.TrailerBytes.Span));
        Assert.AreEqual(CurlExitCode.RecvError, failure?.ExitCode);
        Assert.AreEqual(Failure, failure?.Message);
    }

    [TestMethod]
    [DataRow("3")]
    [DataRow("00")]
    public async Task ReadAsync_A204WithAContentLengthOtherThanZero_FailsWith56AfterTheStatusLine(string length)
    {
        (string read, HttpTransferException? failure, _) = await ReadAsync(
            Headers(new HeaderField(":status", "204"), new("content-length", length), new("x-a", "1")));

        Assert.AreEqual("HTTP/3 204 \r\n", read);
        Assert.AreEqual(CurlExitCode.RecvError, failure?.ExitCode);
        Assert.AreEqual(Failure, failure?.Message);
    }

    [TestMethod]
    public async Task ReadAsync_A204WithAnInvalidFieldBeforeItsContentLength_StopsAtTheInvalidField()
    {
        (string read, HttpTransferException? failure, _) = await ReadAsync(
            Headers(new HeaderField(":status", "204"), new("x-a", "1"), new("connection", "close"), new("content-length", "3")));

        Assert.AreEqual("HTTP/3 204 \r\nx-a: 1\r\n", read);
        Assert.AreEqual(CurlExitCode.RecvError, failure?.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_A204WithContentLengthZero_LeavesThatFieldOutOfTheHead()
    {
        (string read, HttpTransferException? failure, _) = await ReadAsync(
            Headers(new HeaderField(":status", "204"), new("content-length", "0"), new("x-a", "1")));

        Assert.IsNull(failure);
        Assert.AreEqual("HTTP/3 204 \r\nx-a: 1\r\n\r\n", read);
    }

    private static byte[] Headers(params HeaderField[] fields) =>
        new Http3HeadersFrame(new QpackEncoder(0, 0).EncodeFieldSection(0, fields)).ToBytes();

    private static byte[] Data(string text) => new Http3DataFrame(Encoding.Latin1.GetBytes(text)).ToBytes();

    private static async Task<(string Read, HttpTransferException? Failure, IHttpStreamConnection Stream)> ReadAsync(params byte[][] frames)
    {
        byte[] scripted = [.. frames.SelectMany(frame => frame)];
        IHttpStreamConnection stream = new Http3Session(new FakeMultiplexedConnection(new FakeMultiplexedStream(0, scripted))).CreateStream("https", 0, ignoresBody: false);
        await stream.WriteAsync("GET / HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        StringBuilder text = new();
        byte[] buffer = new byte[256];
        try
        {
            for (int read = await stream.ReadAsync(buffer, CancellationToken.None); read > 0; read = await stream.ReadAsync(buffer, CancellationToken.None))
            {
                text.Append(Encoding.Latin1.GetString(buffer, 0, read));
            }
        }
        catch (HttpTransferException failure)
        {
            return (text.ToString(), failure, stream);
        }

        return (text.ToString(), null, stream);
    }
}
