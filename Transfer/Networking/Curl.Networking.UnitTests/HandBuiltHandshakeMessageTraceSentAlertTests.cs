using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="HandBuiltHandshakeMessageTrace.HoldSentAlertInPlaceOfItsRecordHeader" /> and
/// <see cref="HandBuiltHandshakeMessageTrace.HoldAlertRefusingChainInHandshake" /> (STD-471, BL-6880): curl 8.24.0's
/// OpenSSL build traces the alert that refuses the server's chain after the server's Certificate, with the negotiated
/// version and no line for the header of the record that carried it.
/// </summary>
[TestClass]
public sealed class HandBuiltHandshakeMessageTraceSentAlertTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public void HoldSentAlertInPlaceOfItsRecordHeader_AfterTheAlertRecordHeader_ReplacesTheHeaderWithTheAlert()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        trace.ObserveRecordHeader(sent: true, [22, 3, 1, 0, 4]);
        trace.ObserveRecordHeader(sent: false, [22, 3, 3, 0, 4]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [11, 0, 0, 0]);
        trace.ObserveRecordHeader(sent: true, [23, 3, 3, 0, 19]);

        trace.HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription.UnknownCa);
        trace.ReportHeld(SslProtocols.Tls13);

        var reported = Reported(events);
        CollectionAssert.AreEqual(
            new[]
            {
                "True 0304 RecordHeader 1603010004",
                "True 0304 Handshake 01000000",
                "False 0304 RecordHeader 1603030004",
                "False 0304 Handshake 0B000000",
                "True 0304 Alert 0230",
            },
            reported);
    }

    [TestMethod]
    public void HoldSentAlertInPlaceOfItsRecordHeader_AfterAReceivedMessage_KeepsEveryMessage()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [11, 0, 0, 0]);

        trace.HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription.CertificateExpired);
        trace.ReportHeld(SslProtocols.Tls12);

        CollectionAssert.AreEqual(new[] { "False 0303 Handshake 0B000000", "True 0303 Alert 022D" }, Reported(events));
    }

    [TestMethod]
    public void HoldSentAlertInPlaceOfItsRecordHeader_AfterAReceivedRecordHeader_KeepsTheHeader()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: false, [22, 3, 3, 0, 4]);

        trace.HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription.CertificateRevoked);
        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { "False 0304 RecordHeader 1603030004", "True 0304 Alert 022C" }, Reported(events));
    }

    [TestMethod]
    public void HoldSentAlertInPlaceOfItsRecordHeader_WithNothingHeld_HoldsOnlyTheAlert()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription.UnsupportedCertificate);
        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { "True 0304 Alert 022B" }, Reported(events));
    }

    [TestMethod]
    public void HoldAlertRefusingChainInHandshake_WithTheAlert_ReplacesTheAlertRecordHeaderWithIt()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: true, [23, 3, 3, 0, 19]);

        trace.HoldAlertRefusingChainInHandshake(TlsAlertDescription.UnknownCa);
        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { "True 0304 Alert 0230" }, Reported(events));
    }

    [TestMethod]
    public void HoldAlertRefusingChainInHandshake_WithNoAlert_KeepsTheRecordHeaderAndAddsNothing()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: true, [23, 3, 3, 0, 19]);

        trace.HoldAlertRefusingChainInHandshake(null);
        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { "True 0304 RecordHeader 1703030013" }, Reported(events));
    }

    private string[] Reported(RecordingTransferEvents events)
    {
        var reported = InReportedOrder(events).Select(message => $"{message.Sent} {message.ProtocolVersion:x4} {message.ContentType} {Convert.ToHexString(message.Bytes.Span)}").ToArray();
        Diagnostics.Act("reported", string.Join(" | ", reported));
        return reported;
    }

    /// <summary>Every message and record header the trace reported, merged back into the order it reported them.</summary>
    /// <param name="events">The recorded events.</param>
    /// <returns>The messages and headers in order.</returns>
    internal static List<TlsMessageEvent> InReportedOrder(RecordingTransferEvents events)
    {
        var merged = new List<TlsMessageEvent>();
        int header = 0, message = 0;
        foreach (var kind in events.TlsOrder.Where(kind => kind is "header" or "message"))
        {
            merged.Add(kind == "header" ? events.TlsRecordHeaders[header++] : events.TlsMessages[message++]);
        }

        return merged;
    }
}
