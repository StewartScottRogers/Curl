using System.Text;
using Curl.Http2;
using Curl.Original.Protocol.Http.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Http;

/// <summary>
/// Pins fitness finding STD-362 (BL-6517): curl 8.23.0 with nghttp2 refuses a PING flood, a header name or
/// value over 65536 bytes and a header block of more than 8 CONTINUATION frames; Curl does the same, with
/// curl's exit codes and messages. The HTTP/3 case is in <c>HttpProtocolHandlerTests.Http3.cs</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd362Tests
{
    private const string Request = "GET /x HTTP/1.1\r\nHost: h\r\n\r\n";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ReadAsync_MoreThan1000PingsInARow_FailsWithExit56AndNghttp2sFloodingText()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        for (int ping = 0; ping < 1001; ping++)
        {
            scripted.AddRange(Frame(Http2FrameFactory.CreatePing(1, isAcknowledgement: false)));
        }

        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: true, isEndHeaders: true)));
        Diagnostics.Arrange("server frames", "SETTINGS, 1001 PINGs, HEADERS 1 :status 200");

        (HttpTransferException failure, _) = await ReadFailureAsync([.. scripted]);

        Diagnostics.Act("failure", $"{failure.ExitCode}: {failure.Message}");
        Diagnostics.Assert("failure", "56: nghttp2 recv error -904: Flooding was detected in this HTTP/2 session, and it must be closed", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual("nghttp2 recv error -904: Flooding was detected in this HTTP/2 session, and it must be closed", failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_SettingsAnd999PingsInARowThenAnAcknowledgement_StillGivesTheResponse()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        for (int ping = 0; ping < 999; ping++)
        {
            scripted.AddRange(Frame(Http2FrameFactory.CreatePing(1, isAcknowledgement: false)));
        }

        scripted.AddRange(Frame(Http2FrameFactory.CreatePing(1, isAcknowledgement: true)));
        scripted.AddRange(Frame(Http2FrameFactory.CreatePing(1, isAcknowledgement: false)));
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: true, isEndHeaders: true)));
        Diagnostics.Arrange("server frames", "SETTINGS, 999 PINGs (1000 owed), a PING acknowledgement, 1 PING, HEADERS 1 :status 200");
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536));
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        string head = await ReadAllAsync(stream);

        Diagnostics.Act("head", head);
        Diagnostics.Assert("head starts", "HTTP/2 200", head[..10]);
        Assert.StartsWith("HTTP/2 200", head);
    }

    [TestMethod]
    public async Task ReadAsync_OneHeaderValueOf100000Bytes_FailsWithExit16AndCompressionError()
    {
        List<byte> block = [0x88, 0x00, 0x01, (byte)'x', 0x7F];
        AppendHpackInteger(block, 100000 - 127);
        block.AddRange(Enumerable.Repeat((byte)'a', 100000));
        Diagnostics.Arrange("header block", $"{block.Count} bytes: :status 200 and one 100000-byte value, in HEADERS and CONTINUATION frames");

        (HttpTransferException failure, string head) = await ReadFailureAsync(SettingsThenHeaderBlock(block.ToArray()));

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Diagnostics.Act("head before the failure", head);
        Diagnostics.Assert("failure", "16: nghttp2 shuts down connection with error 9: COMPRESSION_ERROR", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
        Assert.AreEqual("nghttp2 shuts down connection with error 9: COMPRESSION_ERROR", failure.Message);
        Diagnostics.Assert("head before the failure", "HTTP/2 200 \r\n", head);
        Assert.AreEqual("HTTP/2 200 \r\n", head);
    }

    [TestMethod]
    public async Task ReadAsync_OversizedHeaderValueOnAnotherStream_FailsTheReadingStreamAndLeavesTheOtherItsHead()
    {
        byte[] scripted = SettingsThenHeaderBlock(OversizedStatusBlock());
        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 :status 200 and a 100000-byte value; stream 3 reads");
        Http2Session session = new(new ScriptedConnection(scripted, 65536));
        Http2StreamConnection first = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        Http2StreamConnection second = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await first.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        await second.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        HttpTransferException secondFailure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(second));
        byte[] buffer = new byte[256];
        int firstRead = await first.ReadAsync(buffer, CancellationToken.None);

        Diagnostics.Act("stream 3 failure", secondFailure.Message);
        Diagnostics.Act("stream 1 first read", Encoding.Latin1.GetString(buffer, 0, firstRead));
        Assert.AreEqual(CurlExitCode.Http2, secondFailure.ExitCode);
        Assert.AreEqual("HTTP/2 200 \r\n", Encoding.Latin1.GetString(buffer, 0, firstRead));
        HttpTransferException firstFailure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(first));
        Assert.AreEqual(CurlExitCode.Http2, firstFailure.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_OversizedHeaderValueOnAStreamNoLongerOpen_FailsWithExit16()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: true, isEndHeaders: true)));
        byte[] oversized = OversizedStatusBlock();
        const int FrameSize = 16384;
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, oversized.AsMemory(0, FrameSize), isEndStream: true, isEndHeaders: false)));
        for (int offset = FrameSize; offset < oversized.Length; offset += FrameSize)
        {
            ReadOnlyMemory<byte> fragment = oversized.AsMemory(offset, Math.Min(FrameSize, oversized.Length - offset));
            scripted.AddRange(Frame(Http2FrameFactory.CreateContinuation(1, fragment, offset + FrameSize >= oversized.Length)));
        }

        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 ending stream 1, HEADERS 1 again with a 100000-byte value in HEADERS and CONTINUATION frames");
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536));
        Http2StreamConnection first = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        Http2StreamConnection second = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await first.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        await second.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(second));

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_OversizedHeaderValueInAPushPromise_FailsWithExit16AndGivesTheParentNoHead()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreatePushPromise(1, 2, OversizedStatusBlock().AsMemory(0, 16000), isEndHeaders: false)));
        byte[] oversized = OversizedStatusBlock();
        for (int offset = 16000; offset < oversized.Length; offset += 16000)
        {
            ReadOnlyMemory<byte> fragment = oversized.AsMemory(offset, Math.Min(16000, oversized.Length - offset));
            scripted.AddRange(Frame(Http2FrameFactory.CreateContinuation(1, fragment, offset + 16000 >= oversized.Length)));
        }

        Diagnostics.Arrange("server frames", "SETTINGS, PUSH_PROMISE 1 -> 2 with a 100000-byte value, push enabled");
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536), isPushEnabled: true);
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(stream));

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.Http2, failure.ExitCode);
    }

    [TestMethod]
    public async Task ReadAsync_MoreThan8ContinuationFrames_GivesTheStatusLineThenFailsWithExit56AndNghttp2sContinuationText()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88, 0x00, 0x7F }, isEndStream: false, isEndHeaders: false)));
        for (int continuation = 0; continuation < 20; continuation++)
        {
            scripted.AddRange(Frame(Http2FrameFactory.CreateContinuation(1, new byte[] { 0x80 }, isEndHeaders: false)));
        }

        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 :status 200 without END_HEADERS, 20 CONTINUATION frames");

        (HttpTransferException failure, string head) = await ReadFailureAsync([.. scripted]);

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Diagnostics.Act("head before the failure", head);
        Diagnostics.Assert("failure", "56: nghttp2 recv error -905: Too many CONTINUATION frames following a HEADER frame", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.AreEqual("nghttp2 recv error -905: Too many CONTINUATION frames following a HEADER frame", failure.Message);
        Diagnostics.Assert("head before the failure", "HTTP/2 200 \r\n", head);
        Assert.AreEqual("HTTP/2 200 \r\n", head);
    }

    [TestMethod]
    public async Task ReadAsync_ContinuationFloodOnAStreamNoLongerOpen_FailsTheReadingStreamWithExit56()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: true, isEndHeaders: true)));
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: false, isEndHeaders: false)));
        for (int continuation = 0; continuation < 20; continuation++)
        {
            scripted.AddRange(Frame(Http2FrameFactory.CreateContinuation(1, new byte[] { 0x80 }, isEndHeaders: false)));
        }

        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 ending stream 1, HEADERS 1 again without END_HEADERS, 20 CONTINUATION frames");
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536));
        Http2StreamConnection first = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        Http2StreamConnection second = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await first.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        await second.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(second));

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
        Assert.Contains("-905", failure.Message);
    }

    [TestMethod]
    public async Task ReadAsync_ContinuationFloodOnAnotherStream_FailsTheReadingStreamAndLeavesTheOtherItsHead()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: false, isEndHeaders: false)));
        for (int continuation = 0; continuation < 20; continuation++)
        {
            scripted.AddRange(Frame(Http2FrameFactory.CreateContinuation(1, new byte[] { 0x00, 0x7F }, isEndHeaders: false)));
        }

        Diagnostics.Arrange("server frames", "SETTINGS, HEADERS 1 :status 200 without END_HEADERS, 20 CONTINUATION frames; stream 3 reads");
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536));
        Http2StreamConnection first = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        Http2StreamConnection second = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await first.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        await second.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);

        HttpTransferException secondFailure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(second));
        byte[] buffer = new byte[256];
        int firstRead = await first.ReadAsync(buffer, CancellationToken.None);

        Diagnostics.Act("stream 3 failure", secondFailure.Message);
        Diagnostics.Act("stream 1 first read", Encoding.Latin1.GetString(buffer, 0, firstRead));
        Assert.AreEqual(CurlExitCode.RecvError, secondFailure.ExitCode);
        Assert.AreEqual("HTTP/2 200 \r\n", Encoding.Latin1.GetString(buffer, 0, firstRead));
        HttpTransferException firstFailure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(first));
        Assert.AreEqual(CurlExitCode.RecvError, firstFailure.ExitCode);
    }

    private static byte[] OversizedStatusBlock()
    {
        List<byte> block = [0x88, 0x00, 0x01, (byte)'x', 0x7F];
        AppendHpackInteger(block, 100000 - 127);
        block.AddRange(Enumerable.Repeat((byte)'a', 100000));
        return block.ToArray();
    }

    private static byte[] SettingsThenHeaderBlock(byte[] block)
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        const int FrameSize = 16384;
        for (int offset = 0; offset < block.Length; offset += FrameSize)
        {
            ReadOnlyMemory<byte> fragment = block.AsMemory(offset, Math.Min(FrameSize, block.Length - offset));
            bool isLast = offset + FrameSize >= block.Length;
            scripted.AddRange(Frame(offset == 0
                ? Http2FrameFactory.CreateHeaders(1, fragment, isEndStream: true, isEndHeaders: isLast)
                : Http2FrameFactory.CreateContinuation(1, fragment, isLast)));
        }

        return [.. scripted];
    }

    private static void AppendHpackInteger(List<byte> output, int remainder)
    {
        while (remainder >= 0x80)
        {
            output.Add((byte)((remainder & 0x7F) | 0x80));
            remainder >>= 7;
        }

        output.Add((byte)remainder);
    }

    [TestMethod]
    public async Task TakeUnfinishedHead_FieldsWithoutAStatus_GivesNoHeadAndFailsTheNextReadWithExit56()
    {
        Http2Session session = new(new ScriptedConnection([.. Frame(Http2FrameFactory.CreateSettings([]))], 65536));
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        Diagnostics.Arrange("unfinished head", "one field, no :status");

        stream.TakeUnfinishedHead(new Http2ProtocolException(Http2ErrorCode.ProtocolError, "too many CONTINUATION frames") { ReceiveError = Http2ReceiveError.TooManyContinuations }, [new HeaderField("x-a", "b")]);
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => ReadAllAsync(stream));

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Diagnostics.Assert("exit code", "RecvError", failure.ExitCode.ToString());
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
    }

    [TestMethod]
    public async Task TakeUnfinishedHead_AfterTheFinalHeadWasReceived_AddsNoSecondHeadAndFailsTheNextRead()
    {
        List<byte> scripted = [.. Frame(Http2FrameFactory.CreateSettings([]))];
        scripted.AddRange(Frame(Http2FrameFactory.CreateHeaders(1, new byte[] { 0x88 }, isEndStream: false, isEndHeaders: true)));
        Http2Session session = new(new ScriptedConnection([.. scripted], 65536));
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        byte[] buffer = new byte[256];
        int headLength = await stream.ReadAsync(buffer, CancellationToken.None);
        Diagnostics.Arrange("received head", Encoding.Latin1.GetString(buffer, 0, headLength));

        stream.TakeUnfinishedHead(new Http2ProtocolException(Http2ErrorCode.ProtocolError, "too many CONTINUATION frames") { ReceiveError = Http2ReceiveError.TooManyContinuations }, [new HeaderField(":status", "404")]);
        HttpTransferException failure = await Assert.ThrowsExactlyAsync<HttpTransferException>(() => stream.ReadAsync(buffer, CancellationToken.None).AsTask());

        Diagnostics.Act("failure", $"{(int)failure.ExitCode}: {failure.Message}");
        Diagnostics.Assert("exit code", "RecvError", failure.ExitCode.ToString());
        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode);
    }

    private static byte[] Frame(Http2Frame frame) => Http2FrameCodec.Serialize(frame);

    private static async Task<string> ReadAllAsync(Http2StreamConnection stream)
    {
        StringBuilder text = new();
        byte[] buffer = new byte[256];
        int count;
        while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
        {
            text.Append(Encoding.Latin1.GetString(buffer, 0, count));
        }

        return text.ToString();
    }

    /// <summary>Reads stream 1 until it fails, and gives the failure and the bytes read before it.</summary>
    private static async Task<(HttpTransferException Failure, string ReadBeforeFailure)> ReadFailureAsync(byte[] scripted)
    {
        Http2Session session = new(new ScriptedConnection(scripted, 65536));
        Http2StreamConnection stream = (Http2StreamConnection)session.CreateStream("http", 0, ignoresBody: false);
        await stream.WriteAsync(Encoding.Latin1.GetBytes(Request), CancellationToken.None);
        StringBuilder text = new();
        try
        {
            byte[] buffer = new byte[256];
            int count;
            while ((count = await stream.ReadAsync(buffer, CancellationToken.None)) > 0)
            {
                text.Append(Encoding.Latin1.GetString(buffer, 0, count));
            }
        }
        catch (HttpTransferException failure)
        {
            return (failure, text.ToString());
        }

        throw new AssertFailedException("the read was expected to fail");
    }
}
