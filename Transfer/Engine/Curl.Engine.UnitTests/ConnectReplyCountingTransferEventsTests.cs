using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins <see cref="ConnectReplyCountingTransferEvents" />: it notes a response header line until told to forget it, and
/// passes every event, and each CONNECT reply head, on to the transfer's own events (BL-7587).
/// </summary>
[TestClass]
public sealed class ConnectReplyCountingTransferEventsTests
{
    [TestMethod]
    public void HasReplied_IsTrueFromAResponseHeaderLineUntilForgotten()
    {
        ConnectReplyCountingTransferEvents events = new(NoTransferEvents.Instance);
        events.ReportInfo("text");
        events.ReportRequestHeader([1]);
        Assert.IsFalse(events.HasReplied);

        events.ReportResponseHeader([1]);
        Assert.IsTrue(events.HasReplied);

        events.ForgetReplies();
        Assert.IsFalse(events.HasReplied);
    }

    [TestMethod]
    public void EveryEvent_GoesOnToTheInnerEvents()
    {
        CallNotingEvents noted = new();
        ITransferEvents events = new ConnectReplyCountingTransferEvents(noted);

        events.ReportInfo("text");
        events.ReportWarning("warning");
        events.ReportConnectionOpened(null!);
        events.ReportConnectionReused(null!);
        events.ReportTlsHandshake(null!);
        events.ReportTlsData([1], sent: true);
        events.ReportTlsMessage(null!);
        events.ReportTlsTrust(null!);
        events.ReportCertificateVerifyResult(18, isProxy: true);
        events.ReportTlsEarlyData(-7);
        events.ReportRequestHeader([2]);
        events.ReportResponseHeader([3]);
        events.ReportDataSent([4]);
        events.ReportDataReceived([5]);

        Assert.AreEqual(
            "Info text,Warning warning,Opened,Reused,Handshake,TlsData 1 True,TlsMessage,TlsTrust,VerifyResult 18 True,EarlyData -7,RequestHeader 2,ResponseHeader 3,DataSent 4,DataReceived 5",
            string.Join(',', noted.Calls));
    }

    [TestMethod]
    public async Task WriteConnectReplyHeadAsync_GoesOnToTheInnerEventsHeaderOutput()
    {
        using MemoryStream headerOutput = new();
        ConnectReplyCountingTransferEvents events = new(new ConnectReplyHeadWritingEvents(NoTransferEvents.Instance, headerOutput));

        await events.WriteConnectReplyHeadAsync("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray(), CancellationToken.None);

        CollectionAssert.AreEqual("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray(), headerOutput.ToArray());
    }

    /// <summary>Notes each event it is given as one line naming it and its payload.</summary>
    private sealed class CallNotingEvents : ITransferEvents
    {
        public List<string> Calls { get; } = [];

        public void ReportInfo(string text) => Calls.Add($"Info {text}");

        public void ReportWarning(string text) => Calls.Add($"Warning {text}");

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Calls.Add("Opened");

        public void ReportConnectionReused(ConnectionReusedEvent reused) => Calls.Add("Reused");

        public void ReportTlsHandshake(TlsHandshakeEvent handshake) => Calls.Add("Handshake");

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent) => Calls.Add($"TlsData {bytes[0]} {sent}");

        public void ReportTlsMessage(TlsMessageEvent message) => Calls.Add("TlsMessage");

        public void ReportTlsTrust(TlsTrustEvent trust) => Calls.Add("TlsTrust");

        public void ReportCertificateVerifyResult(long verifyResult, bool isProxy) => Calls.Add($"VerifyResult {verifyResult} {isProxy}");

        public void ReportTlsEarlyData(long bytes) => Calls.Add($"EarlyData {bytes}");

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"RequestHeader {bytes[0]}");

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes) => Calls.Add($"ResponseHeader {bytes[0]}");

        public void ReportDataSent(ReadOnlySpan<byte> bytes) => Calls.Add($"DataSent {bytes[0]}");

        public void ReportDataReceived(ReadOnlySpan<byte> bytes) => Calls.Add($"DataReceived {bytes[0]}");
    }
}
