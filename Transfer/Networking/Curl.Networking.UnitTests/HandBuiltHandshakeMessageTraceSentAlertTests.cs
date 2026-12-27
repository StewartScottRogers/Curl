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
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [11, 0, 0, 0]);

        trace.HoldSentAlertInPlaceOfItsRecordHeader(TlsAlertDescription.CertificateExpired);
        trace.ReportHeld(SslProtocols.Tls12);

        CollectionAssert.AreEqual(new[] { "False 0304 Handshake 02000000", "False 0303 Handshake 0B000000", "True 0303 Alert 022D" }, Reported(events));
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

    // STD-434 (BL-6911): an alert the client sent for a failure it found itself is traced without its record header, and an
    // unexpected_message with TLS 1.2 as its version at most; any other alert keeps the version the connection holds.
    [TestMethod]
    [DataRow(TlsAlertDescription.UnexpectedMessage, SslProtocols.None, "True 0303 Alert 020A")]
    [DataRow(TlsAlertDescription.UnexpectedMessage, SslProtocols.Tls12, "True 0303 Alert 020A")]
    [DataRow(TlsAlertDescription.UnexpectedMessage, SslProtocols.Tls13, "True 0303 Alert 020A")]
    [DataRow(TlsAlertDescription.DecodeError, SslProtocols.None, "True 0304 Alert 0232")]
    [DataRow(TlsAlertDescription.DecodeError, SslProtocols.Tls12, "True 0303 Alert 0232")]
    public void HoldAlertOfItsOwn_AfterTheHeaderOfTheRecordItWasWrittenIn_TracesOnlyTheAlertWithTheVersionTheAlertCalls(TlsAlertDescription alert, SslProtocols negotiated, string expectedAlertLine)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: false, [22, 3, 3, 0, 4]);
        trace.ObserveRecordHeader(sent: true, [21, 3, 3, 0, 2]);

        trace.HoldAlertOfItsOwn(alert);
        trace.ReportHeld(negotiated);

        var reported = Reported(events);
        Assert.HasCount(2, reported);
        Assert.AreEqual(expectedAlertLine, reported[1]);
    }

    // STD-497 (BL-7040, ADR-1997): an unexpected_message that refuses an alert, or one empty record too many, keeps the version.
    [TestMethod]
    [DataRow(TlsReadFault.InvalidAlert, "True 0304 Alert 020A")]
    [DataRow(TlsReadFault.TooManyWarningAlerts, "True 0304 Alert 020A")]
    [DataRow(TlsReadFault.RecordTooSmall, "True 0304 Alert 020A")]
    [DataRow(TlsReadFault.WrongCurve, "True 0303 Alert 020A")]
    public void HoldAlertOfItsOwn_UnexpectedMessage_IsCappedAtTls12UnlessTheFaultIsAnAlertsOrAnEmptyRecords(TlsReadFault fault, string expectedAlertLine)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.HoldAlertOfItsOwn(TlsAlertDescription.UnexpectedMessage, fault);
        trace.ReportHeld(SslProtocols.None);

        CollectionAssert.AreEqual(new[] { expectedAlertLine }, Reported(events));
    }

    // STD-497: a warning ahead of the ServerHello leaves both with the version offered.
    [TestMethod]
    public void Observe_WarningAlertBeforeTheServerHello_BothCarryTheVersionOffered()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Alert, [1, 112]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [11]);
        trace.ReportHeld(SslProtocols.Tls12);

        CollectionAssert.AreEqual(new[] { "False 0304 Alert 0170", "False 0304 Handshake 02", "False 0303 Handshake 0B" }, Reported(events));
    }

    [TestMethod]
    public void DropRecordHeaderOfSentAlert_AfterTheHeaderOfTheRecordItWasWrittenIn_TracesOnlyTheReceivedHeader()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: false, [72, 84, 84, 80, 47]);
        trace.ObserveRecordHeader(sent: true, [21, 3, 3, 0, 2]);

        trace.DropRecordHeaderOfSentAlert();
        trace.ReportHeld(SslProtocols.None);

        CollectionAssert.AreEqual(new[] { "False 0304 RecordHeader 485454502F" }, Reported(events));
    }

    [TestMethod]
    public void DropRecordHeaderOfSentAlert_AfterAReceivedHeaderOnly_KeepsIt()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ObserveRecordHeader(sent: false, [72, 84, 84, 80, 47]);

        trace.DropRecordHeaderOfSentAlert();
        trace.ReportHeld(SslProtocols.None);

        CollectionAssert.AreEqual(new[] { "False 0304 RecordHeader 485454502F" }, Reported(events));
    }

    [TestMethod]
    public void DropRecordHeaderOfSentAlert_WithNothingHeld_HoldsNothing()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.DropRecordHeaderOfSentAlert();
        trace.ReportHeld(SslProtocols.None);

        Assert.IsEmpty(Reported(events));
    }

    // STD-499 (BL-6911): the alert sent in place of the ClientHello is traced behind its record header.
    [TestMethod]
    public void ReportAlertSentInPlaceOfHello_TracesTheRecordHeaderThenTheAlertAsTls13()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0303);

        trace.ReportAlertSentInPlaceOfHello([0x15, 0x03, 0x01, 0x00, 0x02, 0x02, 0x50]);

        CollectionAssert.AreEqual(new[] { "True 0304 RecordHeader 1503010002", "True 0304 Alert 0250" }, Reported(events));
    }

    // STD-499 (BL-6911): the cipher lists are reported once, before the ALPN offer, and a trust held without them reports none.
    [TestMethod]
    public void ReportAlpnOffer_WithCipherListsInTheHeldTrust_ReportsThemOnceBeforeTheOfferAndHoldsTheTrustWithoutThem()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304, ["h2", "http/1.1"]);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true, CipherSelection = "AES128-SHA", Tls13CipherSelection = "TLS_AES_128_GCM_SHA256" });

        trace.ReportAlpnOffer();
        trace.ReportAlpnOffer();
        trace.ReportHeldTrust();

        CollectionAssert.AreEqual(
            new[] { "Cipher selection: AES128-SHA", "TLS 1.3 cipher selection: TLS_AES_128_GCM_SHA256", "ALPN: curl offers h2,http/1.1", "ALPN: curl offers h2,http/1.1" },
            events.Info);
        var trust = events.TlsEvents.OfType<TlsTrustEvent>().Single();
        Assert.IsNull(trust.CipherSelection);
        Assert.IsNull(trust.Tls13CipherSelection);
    }

    [TestMethod]
    [DataRow("AES128-SHA", null, "Cipher selection: AES128-SHA")]
    [DataRow(null, "TLS_AES_256_GCM_SHA384", "TLS 1.3 cipher selection: TLS_AES_256_GCM_SHA384")]
    public void ReportAlpnOffer_WithOneCipherListInTheHeldTrust_ReportsThatListOnly(string? ciphers, string? tls13Ciphers, string expectedLine)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true, CipherSelection = ciphers, Tls13CipherSelection = tls13Ciphers });

        trace.ReportAlpnOffer();

        CollectionAssert.AreEqual(new[] { expectedLine }, events.Info);
    }

    [TestMethod]
    public void ReportAlpnOffer_WithNoTrustHeld_ReportsNothingWhenNoProtocolIsOffered()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.ReportAlpnOffer();

        Assert.IsEmpty(events.Info);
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
