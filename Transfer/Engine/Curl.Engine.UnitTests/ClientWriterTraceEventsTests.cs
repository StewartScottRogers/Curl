using System.Text;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="ClientWriterTraceEvents" />: curl 8.21.0's <c>[WRITE]</c> lines after each response header
/// line and body block, and <c>[WRITE] [OUT] done</c> before a finished transfer's last connection line, with
/// every event passed on unchanged (measured, BL-1187 Notes).
/// </summary>
[TestClass]
public sealed class ClientWriterTraceEventsTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void AChunkSizeLineSplitAcrossReads_IsReadOnceWhole()
    {
        var lines = BodyLines(false, "1", "0\r\n");

        Assert.AreEqual(1, lines.Count(line => line.Contains("chunk start of 16 bytes", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheMeasuredTwoByteResponse_WritesCurlsWriteLines()
    {
        // curl 8.24.0, -s -v --trace-config write, a 200 with Content-Length: 2 and "hi" (measured, BL-1187 and BL-7523 Notes).
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportResponseHeader("Content-Length: 2\r\n"u8);
        events.ReportResponseHeader("\r\n"u8);
        events.ReportDataReceived("hi"u8);
        events.ReportInfo("Connection #0 to host 127.0.0.1:47813 left intact");
        Diagnostics.Arrange("response", "200 OK, Content-Length: 2, body hi");
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("call count", 22, inner.Calls.Count);

        CollectionAssert.AreEqual(
            new[]
            {
                "ResponseHeader 17",
                "Info [WRITE] [OUT] wrote 17 header bytes, type=3 -> 17",
                "Info [WRITE] download_write header(type=c, blen=17) -> 0",
                "Info [WRITE] client_write(type=c, len=17) -> 0",
                "ResponseHeader 19",
                "Info [WRITE] header_collect pushed(type=1, len=19) -> 0",
                "Info [WRITE] [OUT] wrote 19 header bytes, type=3 -> 19",
                "Info [WRITE] download_write header(type=4, blen=19) -> 0",
                "Info [WRITE] client_write(type=4, len=19) -> 0",
                "ResponseHeader 2",
                "Info [WRITE] header_collect pushed(type=1, len=2) -> 0",
                "Info [WRITE] [OUT] wrote 2 header bytes, type=3 -> 2",
                "Info [WRITE] download_write header(type=4, blen=2) -> 0",
                "Info [WRITE] client_write(type=4, len=2) -> 0",
                "DataReceived 2",
                "Info [WRITE] [OUT] wrote 2 body bytes, type=1 -> 2",
                "Info [WRITE] download_write body(type=1, blen=2) -> 0",
                "Info [WRITE] client_write(type=1, len=2) -> 0",
                "Info [WRITE] xfer_write_resp(len=40, eos=0) -> 0",
                "Info [WRITE] [OUT] done",
                "Info [WRITE] client_flush(eos=1) -> 0",
                "Info Connection #0 to host 127.0.0.1:47813 left intact",
            },
            inner.Calls);
    }

    // curl 8.24.0 -s -v --trace-config write against a chunked response sent in these reads (measured, BL-7540 Notes).
    [TestMethod]
    public void AChunkedBodyInOneRead_WritesEachChunksDecoderLines()
    {
        var lines = BodyLines(false, "3\r\nabc\r\n4;x=1\r\ndefg\r\n0\r\n\r\n");

        CollectionAssert.AreEqual(
            new[]
            {
                "[WRITE] http_chunked, chunk start of 3 bytes",
                "[WRITE] [OUT] wrote 3 body bytes, type=1 -> 3",
                "[WRITE] download_write body(type=1, blen=3) -> 0",
                "[WRITE] http_chunked, write 3 body bytes, 0 bytes in chunk remain",
                "[WRITE] http_chunked, chunk start of 4 bytes",
                "[WRITE] [OUT] wrote 4 body bytes, type=1 -> 4",
                "[WRITE] download_write body(type=1, blen=4) -> 0",
                "[WRITE] http_chunked, write 4 body bytes, 0 bytes in chunk remain",
                "[WRITE] http_chunk, response complete",
                "[WRITE] client_write(type=1, len=26) -> 0",
                "[WRITE] xfer_write_resp(len=73, eos=0) -> 0",
            },
            lines);
    }

    [TestMethod]
    public void AChunkSplitAcrossReads_StartsOnceAndCountsDownWhatRemains()
    {
        var lines = BodyLines(false, "8\r\nabcd", "efgh\r\n", "0\r\n\r\n");

        CollectionAssert.AreEqual(
            new[]
            {
                "[WRITE] http_chunked, chunk start of 8 bytes",
                "[WRITE] [OUT] wrote 4 body bytes, type=1 -> 4",
                "[WRITE] download_write body(type=1, blen=4) -> 0",
                "[WRITE] http_chunked, write 4 body bytes, 4 bytes in chunk remain",
                "[WRITE] client_write(type=1, len=7) -> 0",
                "[WRITE] xfer_write_resp(len=54, eos=0) -> 0",
                "[WRITE] [OUT] wrote 4 body bytes, type=1 -> 4",
                "[WRITE] download_write body(type=1, blen=4) -> 0",
                "[WRITE] http_chunked, write 4 body bytes, 0 bytes in chunk remain",
                "[WRITE] client_write(type=1, len=6) -> 0",
                "[WRITE] xfer_write_resp(len=6, eos=0) -> 0",
                "[WRITE] http_chunk, response complete",
                "[WRITE] client_write(type=1, len=5) -> 0",
                "[WRITE] xfer_write_resp(len=5, eos=0) -> 0",
            },
            lines);
    }

    [TestMethod]
    public void ATrailer_IsPassedOnAsAHeaderBeforeTheResponseIsComplete()
    {
        var lines = BodyLines(false, "0\r\nX-T: 1\r\n\r\nafter");

        CollectionAssert.AreEqual(
            new[]
            {
                "[WRITE] header_collect pushed(type=2, len=8) -> 0",
                "[WRITE] [OUT] wrote 8 header bytes, type=3 -> 8",
                "[WRITE] download_write header(type=44, blen=8) -> 0",
                "[WRITE] wrote trailer 'X-T: 1\r\n'",
                "[WRITE] http_chunk, response complete",
                "[WRITE] client_write(type=1, len=18) -> 0",
                "[WRITE] xfer_write_resp(len=65, eos=0) -> 0",
            },
            lines);
    }

    [TestMethod]
    public void UnderRaw_TheWholeReadIsTheBodyAndTheDecodersLinesFollow()
    {
        var lines = BodyLines(true, "3\r\nabc\r\n0\r\n\r\n");

        CollectionAssert.AreEqual(
            new[]
            {
                "[WRITE] [OUT] wrote 13 body bytes, type=1 -> 13",
                "[WRITE] download_write body(type=1, blen=13) -> 0",
                "[WRITE] http_chunked, chunk start of 3 bytes",
                "[WRITE] http_chunked, write 3 body bytes, 0 bytes in chunk remain",
                "[WRITE] http_chunk, response complete",
                "[WRITE] client_write(type=1, len=13) -> 0",
                "[WRITE] xfer_write_resp(len=60, eos=0) -> 0",
            },
            lines);
    }

    [TestMethod]
    public void ABadChunkSize_EndsTheDecodersLines()
    {
        var lines = BodyLines(false, "zz\r\n3\r\n");

        CollectionAssert.AreEqual(new[] { "[WRITE] client_write(type=1, len=7) -> 0", "[WRITE] xfer_write_resp(len=54, eos=0) -> 0" }, lines);
    }

    [TestMethod]
    public void TheTransferEncodingHeader_AddsTheDecoderBeforeItsLineUntilTheNextResponse()
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportResponseHeader("transfer-encoding: Chunked\r\n"u8);
        events.ReportResponseHeader("\r\n"u8);
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportDataReceived("hi"u8);

        CollectionAssert.AreEqual(
            new[] { "Info [WRITE] looking for transfer decoder: chunked", "Info [WRITE] added transfer decoder chunked -> 0", "ResponseHeader 28" },
            inner.Calls.Skip(4).Take(3).ToArray());
        CollectionAssert.Contains(inner.Calls, "Info [WRITE] [OUT] wrote 2 body bytes, type=1 -> 2");
    }

    // The head is 47 bytes, as curl's measured one is not: only the reads' numbers are curl's.
    private static string[] BodyLines(bool raw, params string[] reads)
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner, raw);
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportResponseHeader("Transfer-Encoding: chunked\r\n"u8);
        events.ReportResponseHeader("\r\n"u8);
        int head = inner.Calls.Count;
        foreach (string read in reads)
        {
            events.ReportDataReceived(Encoding.Latin1.GetBytes(read));
        }

        return [.. inner.Calls.Skip(head).Where(call => call.StartsWith("Info ", StringComparison.Ordinal)).Select(call => call[5..])];
    }

    [TestMethod]
    public void AResponseWithNoBody_WritesItsHeadsXferWriteRespBeforeDone()
    {
        // curl 8.21.0 wrote xfer_write_resp(len=38) then [OUT] done for Content-Length: 0 (measured 2026-10-02, BL-1187 Notes).
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportResponseHeader("Content-Length: 0\r\n"u8);
        events.ReportResponseHeader("\r\n"u8);
        events.ReportInfo("shutting down connection #0");
        Diagnostics.Arrange("response", "200 OK, Content-Length: 0");
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("last call", "Info shutting down connection #0", inner.Calls[^1]);

        CollectionAssert.AreEqual(
            new[] { "Info [WRITE] xfer_write_resp(len=38, eos=0) -> 0", "Info [WRITE] [OUT] done", "Info [WRITE] client_flush(eos=1) -> 0", "Info shutting down connection #0" },
            inner.Calls.Skip(inner.Calls.Count - 4).ToArray());
    }

    [TestMethod]
    public void ABodyBlockAfterTheFirst_CountsOnlyItsOwnBytes()
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("\r\n"u8);
        events.ReportDataReceived("ab"u8);
        events.ReportDataReceived("cde"u8);
        Diagnostics.Arrange("body blocks", "ab, cde");
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("first block line", "Info [WRITE] xfer_write_resp(len=4, eos=0) -> 0", inner.Calls[8]);
        Diagnostics.Assert("last line", "Info [WRITE] xfer_write_resp(len=3, eos=0) -> 0", inner.Calls[^1]);

        Assert.AreEqual("Info [WRITE] xfer_write_resp(len=4, eos=0) -> 0", inner.Calls[8]);
        Assert.AreEqual("Info [WRITE] xfer_write_resp(len=3, eos=0) -> 0", inner.Calls[^1]);
    }

    [TestMethod]
    public void TheHeaderAfterABlankLine_IsTheNextResponsesStatusLine()
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("HTTP/1.1 100 Continue\r\n"u8);
        events.ReportResponseHeader("\r\n"u8);
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        Diagnostics.Arrange("headers", "100 Continue, blank line, 200 OK");
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("status line call", "ResponseHeader 17", inner.Calls[9]);

        CollectionAssert.AreEqual(
            new[] { "ResponseHeader 17", "Info [WRITE] [OUT] wrote 17 header bytes, type=3 -> 17" },
            inner.Calls.Skip(9).Take(2).ToArray());
    }

    [TestMethod]
    public void TheNextTransfersStatusLine_IsTypeCAgainAfterDone()
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);

        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        events.ReportInfo("Connection #0 to host 127.0.0.1:1 left intact");
        events.ReportResponseHeader("HTTP/1.1 200 OK\r\n"u8);
        Diagnostics.Arrange("transfers", 2);
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("last call", "Info [WRITE] client_write(type=c, len=17) -> 0", inner.Calls[^1]);

        Assert.AreEqual("Info [WRITE] client_write(type=c, len=17) -> 0", inner.Calls[^1]);
    }

    [TestMethod]
    [DataRow("Connection #0 to host 127.0.0.1:47813 left intact")]
    [DataRow("shutting down connection #0")]
    public void TheConnectionsLastLineBeforeAnyResponse_IsPassedOnAlone(string line)
    {
        CallRecordingEvents inner = new();

        Diagnostics.Arrange("info line", line);
        new ClientWriterTraceEvents(inner).ReportInfo(line);
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("call count", 1, inner.Calls.Count);

        CollectionAssert.AreEqual(new[] { $"Info {line}" }, inner.Calls);
    }

    [TestMethod]
    [DataRow("closing connection #0")]
    [DataRow("Connection #0 to host 127.0.0.1:47813 was reset")]
    public void AnyOtherLineAfterTheResponse_WritesNoDoneLine(string line)
    {
        CallRecordingEvents inner = new();
        ClientWriterTraceEvents events = new(inner);
        events.ReportDataReceived("hi"u8);

        Diagnostics.Arrange("info line", line);
        events.ReportInfo(line);
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("last call", $"Info {line}", inner.Calls[^1]);

        Assert.AreEqual($"Info {line}", inner.Calls[^1]);
        Assert.AreEqual("Info [WRITE] xfer_write_resp(len=2, eos=0) -> 0", inner.Calls[^2]);
    }

    [TestMethod]
    public void EveryOtherEvent_GoesOnToTheInnerEvents()
    {
        CallRecordingEvents inner = new();
        ITransferEvents events = new ClientWriterTraceEvents(inner);

        events.ReportConnectionOpened(null!);
        events.ReportConnectionReused(null!);
        events.ReportTlsHandshake(null!);
        events.ReportTlsData([1], sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(18, isProxy: false);
        events.ReportTlsEarlyData(-7);
        events.ReportRequestHeader([2]);
        events.ReportDataSent([4, 5]);
        Diagnostics.Arrange("event kinds", 10);
        Diagnostics.Act("call count", inner.Calls.Count);
        Diagnostics.Assert("call count", 10, inner.Calls.Count);

        CollectionAssert.AreEqual(
            new[]
            {
                "Opened", "Reused", "Handshake", "TlsData 1 True", "TlsMessage", "TlsTrust",
                "VerifyResult 18 False", "EarlyData -7", "RequestHeader 1", "DataSent 2",
            },
            inner.Calls);
    }

    /// <summary>Records each event it is given as one line naming it and its payload's length.</summary>
    private sealed class CallRecordingEvents : ITransferEvents
    {
        public List<string> Calls { get; } = [];

        public void ReportInfo(string text) => Calls.Add($"Info {text}");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Calls.Add("Opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Calls.Add("Reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Calls.Add("Handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Calls.Add($"TlsData {bytes.Length} {sent}");

        public void ReportTlsMessage(TlsMessageEvent message) => Calls.Add("TlsMessage");

        public void ReportTlsTrust(TlsTrustEvent trust) => Calls.Add("TlsTrust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Calls.Add($"VerifyResult {verifyResult} {isProxy}");

        public void ReportTlsEarlyData(long bytes) => Calls.Add($"EarlyData {bytes}");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"RequestHeader {bytes.Length}");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"ResponseHeader {bytes.Length}");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Calls.Add($"DataSent {bytes.Length}");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Calls.Add($"DataReceived {bytes.Length}");
    }
}
