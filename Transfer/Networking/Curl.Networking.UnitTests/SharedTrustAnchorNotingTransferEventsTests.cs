using System.Net;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-549 (BL-7041, ADR-1998): the trust anchors an origin shares with its HTTPS proxy are named once, as curl 8.24.0 on
/// OpenSSL names them for each of these option pairs, measured through a loopback HTTPS proxy.
/// </summary>
[TestClass]
public sealed class SharedTrustAnchorNotingTransferEventsTests
{
    private static readonly TlsTrustEvent Trust = new() { VerifiesPeer = true, CaCertificateFile = "root.pem", CaCertificateDirectory = "certs" };

    public static IEnumerable<object[]> TrustPairs =>
    [
        ["the same file and directory", Trust, Trust, true],
        ["the same with another cipher list", Trust with { CipherSelection = "A" }, Trust with { CipherSelection = "B" }, true],
        ["another file", Trust with { CaCertificateFile = "int.pem" }, Trust, false],
        ["another directory", Trust with { CaCertificateDirectory = "other" }, Trust, false],
        ["the proxy is not verified", Trust with { VerifiesPeer = false }, Trust, false],
        ["the origin is not verified", Trust, Trust with { VerifiesPeer = false }, false],
        ["both have revocation lists", Trust with { CertificateRevocationListFile = "l.crl" }, Trust with { CertificateRevocationListFile = "l.crl" }, false],
        ["both have a blob", Trust with { HasCaCertificateBlob = true }, Trust with { HasCaCertificateBlob = true }, false],
        ["the anchors did not load", Trust, Trust with { TrustAnchorsFailedToLoad = true }, false],
    ];

    [TestMethod]
    [DynamicData(nameof(TrustPairs))]
    public void ReportTlsTrust_OfTheOrigin_IsMarkedOnlyWhenTheProxysAnchorsServeItToo(string pair, TlsTrustEvent proxy, TlsTrustEvent origin, bool expected)
    {
        var events = new RecordingTransferEvents();
        var noting = new SharedTrustAnchorNotingTransferEvents(events);

        noting.ReportTlsTrust(proxy);
        noting.ReportTlsTrust(origin);

        CollectionAssert.AreEqual(new object[] { proxy, origin with { TrustAnchorsAlreadyNamed = expected } }, events.TlsEvents, pair);
    }

    [TestMethod]
    public void EveryOtherReport_IsPassedOnToTheInnerEvents()
    {
        var inner = new HandshakeCapturingTransferEventsTests.CountingTransferEvents();
        var noting = new SharedTrustAnchorNotingTransferEvents(inner);
        var endPoint = new IPEndPoint(IPAddress.Loopback, 80);

        noting.ReportInfo("info");
        noting.ReportConnectionOpened(new ConnectionOpenedEvent { HostName = "h", RemoteEndPoint = endPoint, LocalEndPoint = endPoint, ConnectionNumber = 0 });
        noting.ReportConnectionReused(new ConnectionReusedEvent { Scheme = "http", IsProxy = false, HostName = "h", Port = 80, ConnectionNumber = 0 });
        noting.ReportTlsHandshake(new TlsHandshakeEvent
        {
            ProtocolVersion = SslProtocols.Tls12,
            CipherSuite = null,
            NegotiatedApplicationProtocol = null,
            OfferedApplicationProtocols = [],
            ServerCertificate = null,
            CertificateVerified = true,
        });
        noting.ReportTlsData([1], sent: true);
        noting.ReportTlsMessage(new TlsMessageEvent { ProtocolVersion = 0x0303, ContentType = default, Bytes = new byte[] { 2 }, Sent = false });
        noting.ReportCertificateVerifyResult(18, isProxy: true);
        noting.ReportTlsEarlyData(-36);
        noting.ReportRequestHeader([3]);
        noting.ReportResponseHeader([4]);
        noting.ReportDataSent([5]);
        noting.ReportDataReceived([6]);

        CollectionAssert.AreEqual(
            new[] { "info", "opened", "reused", "handshake", "tls-data", "tls-message", "verify 18 True", "early-data -36", "request", "response", "sent", "received" },
            inner.Calls);
    }
}
