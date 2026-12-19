using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins STD-481 (BL-6887): DATA on a stream that has had no response head at all is a connection error, as
/// curl 8.24.0 with nghttp2 treats it - GOAWAY PROTOCOL_ERROR, last stream 0, debug data
/// <c>DATA: stream not opened</c>, exit 16 <c>nghttp2 shuts down connection with error 1: PROTOCOL_ERROR</c> -
/// while DATA after an informational head only resets the stream (exit 92).
/// </summary>
[TestClass]
public sealed class Std481Tests
{
    private const string DebugData = "DATA: stream not opened";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private static byte[] Scripted(params Http2Frame[] frames) =>
        [.. Http2FrameCodec.Serialize(Http2FrameFactory.CreateSettings([])), .. frames.SelectMany(Http2FrameCodec.Serialize)];

    private static async Task<HttpTransferException> ReadToFailureAsync(Http2Session session)
    {
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync("GET /datafirst HTTP/1.1\r\nHost: h\r\n\r\n"u8.ToArray(), CancellationToken.None);
        return await Assert.ThrowsExactlyAsync<HttpTransferException>(async () =>
        {
            byte[] buffer = new byte[256];
            while (await stream.ReadAsync(buffer, CancellationToken.None) > 0)
            {
            }
        });
    }

    [TestMethod]
    public async Task ReadAsync_DataBeforeAnyHead_ShutsTheConnectionDownWithGoAwayProtocolErrorAndExit16()
    {
        Diagnostics.Arrange("server frames", "SETTINGS, DATA abc (end stream) on stream 1 before any HEADERS");
        ScriptedConnection connection = new(Scripted(Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: true)), 65536);
        Http2Session session = new(connection);

        HttpTransferException failure = await ReadToFailureAsync(session);

        // GOAWAY: length 8 + the debug data, type 7, no flags, stream 0; last stream 0, PROTOCOL_ERROR, debug data.
        string expectedGoAway = "00001F070000000000" + "00000000" + "00000001" + Convert.ToHexString(Encoding.ASCII.GetBytes(DebugData));
        string written = Convert.ToHexString(connection.Written);
        Diagnostics.Assert("exit code", CurlExitCode.Http2, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
        Diagnostics.Assert("message", "nghttp2 shuts down connection with error 1: PROTOCOL_ERROR", failure.Message);
        Assert.AreEqual("nghttp2 shuts down connection with error 1: PROTOCOL_ERROR", failure.Message);
        Assert.IsFalse(failure.LeavesConnectionIntact);
        Assert.EndsWith(expectedGoAway, written);
        Assert.IsFalse(session.AcceptsNewStreams);
    }

    [TestMethod]
    public async Task ReadAsync_DataBeforeAnyHeadAndTheGoAwayCannotBeWritten_StillFailsWithExit16()
    {
        Diagnostics.Arrange("server", "SETTINGS, DATA abc on stream 1 before any HEADERS; every GOAWAY write is refused");
        ScriptedConnection scripted = new(Scripted(Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: true)), 65536);
        FrameRefusingConnection connection = new(scripted, Http2FrameType.GoAway);

        HttpTransferException failure = await ReadToFailureAsync(new Http2Session(connection));

        Diagnostics.Assert("exit code", CurlExitCode.Http2, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
        Assert.IsGreaterThan(0, connection.RefusedFrameCount);
    }

    [TestMethod]
    public async Task ReadAsync_DataAfterAnInformationalHead_ResetsOnlyTheStreamAndFailsWithExit92()
    {
        HpackEncoder server = new();
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 103, DATA abc (end stream) on stream 1");
        ScriptedConnection connection = new(Scripted(
            Http2FrameFactory.CreateHeaders(1, server.Encode([new(":status", "103")]), isEndStream: false, isEndHeaders: true),
            Http2FrameFactory.CreateData(1, "abc"u8.ToArray(), isEndStream: true)), 65536);

        HttpTransferException failure = await ReadToFailureAsync(new Http2Session(connection));

        Diagnostics.Assert("exit code", CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual(CurlExitCode.Http2Stream, failure.ExitCode);
        Assert.AreEqual("[HTTP2] [1] received invalid frame: FRAME[DATA, len=3, eos=1, padlen=0], error -505: Protocol error", failure.Message);
        Assert.IsTrue(failure.LeavesConnectionIntact);
        Assert.DoesNotContain("00001F07", Convert.ToHexString(connection.Written));
    }
}
