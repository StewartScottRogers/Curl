using Curl.Protocol.Abstractions;

namespace Curl.Console;

/// <summary>Pins what <see cref="FollowUpRequestReportingTransferEvents" /> passes on and when it reports a follow-up request.</summary>
[TestClass]
public sealed class FollowUpRequestReportingTransferEventsTests
{
    private const string Another = "Issue another request to this URL: 'http://h/1'";

    [TestMethod]
    [DataRow(new[] { Another, "Request completely sent off" }, 1, DisplayName = "A follow-up with no body")]
    [DataRow(new[] { Another, "upload completely sent off: 3 bytes", "Request completely sent off" }, 1, DisplayName = "A follow-up with a body")]
    [DataRow(new[] { "Request completely sent off", "upload completely sent off: 3 bytes" }, 0, DisplayName = "A first request")]
    [DataRow(new[] { Another, "Connection #0 to host h:80 left intact" }, 0, DisplayName = "A follow-up not sent yet")]
    public void ReportInfo_ReportsAFollowUpOnlyOnceItIsSent(string[] lines, int expected)
    {
        CallRecordingEvents inner = new();
        int reported = 0;
        FollowUpRequestReportingTransferEvents events = new(inner, () => reported++);

        foreach (string line in lines)
        {
            events.ReportInfo(line);
        }

        Assert.AreEqual(expected, reported);
        CollectionAssert.AreEqual(lines, inner.Calls);
    }

    [TestMethod]
    public void EveryOtherEvent_IsPassedOn()
    {
        CallRecordingEvents inner = new();
        FollowUpRequestReportingTransferEvents events = new(inner, () => Assert.Fail("No follow-up was sent."));

        events.ReportConnectionOpened(null!);
        events.ReportConnectionReused(null!);
        events.ReportRequestHeader([1]);
        events.ReportDataSent([1]);
        events.ReportDataReceived([1]);
        events.ReportResponseHeader([1]);
        events.ReportWarning("w");
        events.ReportTlsHandshake(null!);
        events.ReportTlsData([1], sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(20, isProxy: true);
        events.ReportTlsEarlyData(5);

        CollectionAssert.AreEqual(
            new[] { "Opened", "Reused", "RequestHeader", "DataSent", "DataReceived", "ResponseHeader", "Warning w", "Handshake", "TlsData True", "TlsMessage", "TlsTrust", "VerifyResult 20 True", "EarlyData 5" },
            inner.Calls);
    }

    private sealed class CallRecordingEvents : ITransferEvents
    {
        public List<string> Calls { get; } = [];

        public void ReportInfo(string text) => Calls.Add(text);

        public void ReportWarning(string text) => Calls.Add($"Warning {text}");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Calls.Add("Opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Calls.Add("Reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Calls.Add("Handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Calls.Add($"TlsData {sent}");

        public void ReportTlsMessage(TlsMessageEvent message) => Calls.Add("TlsMessage");

        public void ReportTlsTrust(TlsTrustEvent trust) => Calls.Add("TlsTrust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Calls.Add($"VerifyResult {verifyResult} {isProxy}");

        public void ReportTlsEarlyData(long bytes) => Calls.Add($"EarlyData {bytes}");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Calls.Add("RequestHeader");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Calls.Add("ResponseHeader");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Calls.Add("DataSent");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Calls.Add("DataReceived");
    }
}
