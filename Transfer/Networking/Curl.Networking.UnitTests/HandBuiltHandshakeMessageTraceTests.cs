using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;

namespace Curl.Networking;

[TestClass]
public sealed class HandBuiltHandshakeMessageTraceTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow((int)SslProtocols.Tls13, 0x0304)]
    [DataRow((int)SslProtocols.Tls12, 0x0303)]
    [DataRow(768, 0x0302)]
    [DataRow(192, 0x0301)]
    [DataRow((int)SslProtocols.None, 0x0305)]
    public void ReportHeld_AfterTheServerAnswered_ReportsBothHellosAsOfferedAndTheRestAsNegotiated(int negotiated, int expectedVersion)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0305);
        Diagnostics.Arrange("negotiated", negotiated);

        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        var heldBeforeTheEnd = events.TlsMessages.Count;
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.ChangeCipherSpec, [1]);
        trace.ReportHeld((SslProtocols)negotiated);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [4, 0, 0, 0]);
        var reported = events.TlsMessages.Select(message => $"{message.Sent} {message.ProtocolVersion:x4} {message.ContentType} {Convert.ToHexString(message.Bytes.Span)}").ToArray();
        Diagnostics.Act("reported", string.Join(" | ", reported));

        Assert.AreEqual(0, heldBeforeTheEnd);
        var version = expectedVersion.ToString("x4", System.Globalization.CultureInfo.InvariantCulture);
        string[] expected =
        [
            "True 0305 Handshake 01000000",
            "False 0305 Handshake 02000000",
            $"True {version} ChangeCipherSpec 01",
            $"False {version} Handshake 04000000",
        ];
        CollectionAssert.AreEqual(expected, reported);
    }

    // STD-401 (c): curl 8.18.0's OpenSSL build writes the ALPN offer, then the ClientHello, then the trust lines.
    [TestMethod]
    public void ReportHeld_WithTheAlpnOfferAndTheTrustHeld_ReportsTheOfferThenTheClientHelloThenTheTrust()
    {
        var order = new List<string>();
        RecordingTransferEvents events = null!;
        events = new RecordingTransferEvents { OnInfo = text => order.Add($"{text} (messages {events.TlsMessages.Count}, trust {events.TlsEvents.Count})") };
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304, ["h2", "http/1.1"]);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true });

        trace.ReportAlpnOffer();
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);
        trace.ReportHeld(SslProtocols.Tls13);

        Diagnostics.Act("info", string.Join(" | ", order));
        CollectionAssert.AreEqual(new[] { "ALPN: curl offers h2,http/1.1 (messages 0, trust 0)" }, order);
        Assert.IsTrue(trace.ReportedAlpnOffer);
        CollectionAssert.AreEqual(new[] { "message", "trust", "message" }, events.TlsOrder);
    }

    // curl 8.24.0 writes how much early data it sends after the client's ClientHello and change_cipher_spec (BL-7292).
    [TestMethod]
    [DataRow(true, "SSL sending 5 bytes of early data (messages 2, trust 0)")]
    [DataRow(false, "SSL sending 5 bytes of early data (messages 2, trust 0)", DisplayName = "no change_cipher_spec: after every message")]
    public void ReportHeld_WithAnEarlyDataLineHeld_ReportsItAfterTheClientsFirstMessagesAndBeforeTheTrust(bool sendsChangeCipherSpec, string expected)
    {
        var order = new List<string>();
        RecordingTransferEvents events = null!;
        events = new RecordingTransferEvents { OnInfo = text => order.Add($"{text} (messages {events.TlsMessages.Count}, trust {events.TlsEvents.Count})") };
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304, ["http/1.1"]);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true });
        trace.HoldEarlyDataLine("SSL sending 5 bytes of early data");

        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        if (sendsChangeCipherSpec)
        {
            trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.ChangeCipherSpec, [1]);
        }

        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);
        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { expected }, order);
        CollectionAssert.AreEqual(sendsChangeCipherSpec ? ["message", "message", "trust", "message"] : new[] { "message", "message", "trust" }, events.TlsOrder);
    }

    [TestMethod]
    public void ReportHeld_WithTheTrustHeld_ReportsItRightAfterTheFirstMessage()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true });
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);

        trace.ReportHeld(SslProtocols.Tls13);

        CollectionAssert.AreEqual(new[] { "message", "trust", "message" }, events.TlsOrder);
    }

    [TestMethod]
    public void ReportHeldTrust_WithTheTrustHeld_ReportsItOnceAndWithNothingHeldReportsNothing()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.ReportHeldTrust();
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = false });
        trace.ReportHeldTrust();
        trace.ReportHeldTrust();

        Assert.IsInstanceOfType<TlsTrustEvent>(Assert.ContainsSingle(events.TlsEvents));
    }

    [TestMethod]
    public void ReportAlpnOffer_WithNothingOffered_ReportsNothing()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304, []);

        trace.ReportAlpnOffer();

        Assert.IsEmpty(events.Info);
        Assert.IsFalse(trace.ReportedAlpnOffer);
    }

    [TestMethod]
    public void ReportAlpnOffer_WithNoProtocolListGiven_ReportsNothing()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);

        trace.ReportAlpnOffer();

        Assert.IsEmpty(events.Info);
        Assert.IsFalse(trace.ReportedAlpnOffer);
    }

    // BL-7070: a renegotiation's messages come after the held ones, and its server change_cipher_spec is not traced either.
    [TestMethod]
    [DataRow((int)SslProtocols.Tls12, 1)]
    [DataRow((int)SslProtocols.Tls13, 2)]
    public void Observe_ServerChangeCipherSpecAfterReportHeld_ReportsItOnlyFromTls13(int negotiated, int expectedMessages)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.ReportHeld((SslProtocols)negotiated);

        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.ChangeCipherSpec, [1]);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.ChangeCipherSpec, [1]);

        Diagnostics.Act("messages", events.TlsMessages.Count);
        Assert.HasCount(expectedMessages, events.TlsMessages);
        Assert.IsTrue(events.TlsMessages[^1].Sent);
    }

    // STD-401 (d): curl 8.18.0's OpenSSL build traces no change_cipher_spec the server sends below TLS 1.3.
    [TestMethod]
    [DataRow((int)SslProtocols.Tls12, 1)]
    [DataRow((int)SslProtocols.Tls13, 2)]
    [DataRow((int)SslProtocols.None, 2)]
    public void ReportHeld_WithAServerChangeCipherSpec_ReportsItOnlyFromTls13OrWhenNothingWasNegotiated(int negotiated, int expectedMessages)
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.ChangeCipherSpec, [1]);

        trace.ReportHeld((SslProtocols)negotiated);

        Assert.HasCount(expectedMessages, events.TlsMessages);
    }

    // STD-450 (BL-6710): OpenSSL tells its message callback of a record's header before the messages the record
    // carries, though the handshake tells the trace of a message it sends before writing its record; the trust
    // lines follow the ClientHello, not its header; after the handshake each header is reported as it passes.
    [TestMethod]
    public void ObserveRecordHeader_PutsEachSentHeaderAheadOfItsMessagesAndEachReceivedOneInTurn()
    {
        var events = new RecordingTransferEvents();
        var trace = new HandBuiltHandshakeMessageTrace(events, 0x0304);
        trace.HoldTrust(new TlsTrustEvent { VerifiesPeer = true });

        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [1, 0, 0, 0]);
        trace.ObserveRecordHeader(sent: true, [0x16, 3, 1, 0, 4]);
        trace.ObserveRecordHeader(sent: false, [0x16, 3, 3, 0, 4]);
        trace.Observe(TlsTrafficDirection.Read, Tls.TlsContentType.Handshake, [2, 0, 0, 0]);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.ChangeCipherSpec, [1]);
        trace.Observe(TlsTrafficDirection.Write, Tls.TlsContentType.Handshake, [20, 0, 0, 0]);
        trace.ObserveRecordHeader(sent: true, [0x14, 3, 3, 0, 1]);
        trace.ReportHeld(SslProtocols.Tls13);
        trace.ObserveRecordHeader(sent: true, [0x17, 3, 3, 0, 9]);
        Diagnostics.Act("order", string.Join(" ", events.TlsOrder));

        CollectionAssert.AreEqual(new[] { "header", "message", "trust", "header", "message", "header", "message", "message", "header" }, events.TlsOrder);
        CollectionAssert.AreEqual(new[] { true, false, true, true }, events.TlsRecordHeaders.Select(header => header.Sent).ToArray());
        Assert.AreEqual(0x0304, events.TlsRecordHeaders[^1].ProtocolVersion);
        CollectionAssert.AreEqual(new byte[] { 0x17, 3, 3, 0, 9 }, events.TlsRecordHeaders[^1].Bytes.ToArray());
    }

    [TestMethod]
    public void TlsRecordHeaderTap_FindsEveryHeaderHoweverTheStreamIsCut()
    {
        var headers = new List<string>();
        var tap = new TlsRecordHeaderTap(header => headers.Add(Convert.ToHexString(header)));
        byte[] stream = [0x16, 3, 1, 0, 2, 0xAA, 0xBB, 0x17, 3, 3, 0, 0, 0x15, 3, 3, 0, 1, 0xCC];

        tap.Observe(stream.AsSpan(0, 3));
        tap.Observe(stream.AsSpan(3, 3));
        tap.Observe(stream.AsSpan(6, 9));
        tap.Observe(stream.AsSpan(15));
        tap.Observe([]);

        CollectionAssert.AreEqual(new[] { "1603010002", "1703030000", "1503030001" }, headers);
    }
}
