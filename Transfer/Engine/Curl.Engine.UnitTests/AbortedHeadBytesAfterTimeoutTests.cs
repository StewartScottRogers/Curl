using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7401: a head line shown after the <c>-m</c> timeout message was still held when the time passed, and curl
/// 8.24.0 counts it in neither <c>%{size_header}</c> nor <c>%{response_code}</c>.
/// </summary>
[TestClass]
public sealed class AbortedHeadBytesAfterTimeoutTests
{
    [TestMethod]
    public void ReportOn_HeadLineShownAfterTheTimeoutMessage_IsNotCounted()
    {
        AbortedHeadRecordingTransferEvents events = new(new SilentEvents());

        events.ReportResponseHeader("HTTP/1.1 100 C\r\n"u8);
        events.ReportInfo("Operation timed out after 8000 milliseconds with 0 bytes received");
        events.ReportResponseHeader("HTTP/1.1 200 OK\r"u8);
        TransferResult? reported = events.ReportOn(TransferResult.Failure(CurlExitCode.OperationTimedOut, "timed out"));

        Assert.AreEqual(16L, reported!.Report!.HeaderSize);
        Assert.AreEqual(100, reported.Report.ResponseCode);
    }

    private sealed class SilentEvents : ITransferEvents
    {
        public void ReportInfo(string text)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
