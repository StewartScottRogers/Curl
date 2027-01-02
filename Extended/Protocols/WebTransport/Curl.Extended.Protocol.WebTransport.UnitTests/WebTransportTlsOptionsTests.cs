using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Extended.Protocol.WebTransport.Session;

/// <summary>Pins that <c>webtransport://</c> keeps its QUIC handshake to the transfer's TLS options (BL-7721, EXT-352, EXT-353, ADR-2057).</summary>
[TestClass]
public sealed class WebTransportTlsOptionsTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private const string Url = "webtransport://wt.example:4433/";

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(CurlExitCode.SslConnectError, DisplayName = "--tls-max 1.2")]
    [DataRow(CurlExitCode.SslCertProblem, DisplayName = "--cert nosuch.pem")]
    public async Task ExecuteAsync_TheOptionsRuleTheHandshakeOut_FailsWithTheirExitCodeAndSendsNothing(CurlExitCode exitCode)
    {
        using QuicTestServer server = new();
        ITlsProvider provider = new AcceptingTlsProvider { QuicTerms = () => OwnHandshakeTerms.Refused(exitCode, "ruled out") };

        TransferResult result = await new WebTransportProtocolHandler(new FakeDatagramConnector(new QuicTestChannel(server)), provider)
            .ExecuteAsync(new TransferContext { Url = CurlUrl.Parse(Url), Output = new MemoryStream() });

        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual("ruled out", result.ErrorMessage);
        Assert.AreEqual(0, server.DatagramsReceived);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_TheOptionsLeaveOneSuiteAndACertificate_OffersItAlonePresentsTheCertificateAndReleasesIt()
    {
        FakeQuicClientCertificate certificate = new();
        using QuicTestServer server = new() { CipherSuite = 0x1302, ClientSignatureSchemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256] };

        await using IMultiplexedConnection connection = await Dialer(server, () => OwnHandshakeTerms.Allowed([0x1302], _ => certificate, certificate))
            .DialAsync(WebTransportRequest.Of(CurlUrl.Parse(Url), null), CancellationToken.None);

        CollectionAssert.AreEqual(new ushort[] { 0x1302 }, server.Tls!.ClientHello!.CipherSuites.ToArray());
        CollectionAssert.AreEqual(certificate.CertificateChain[0], server.Tls.ClientCertificates!.Single());
        Assert.IsTrue(certificate.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_TheCertificateFitsNoSchemeOfTheServer_FailsWithExit58AndDisposesTheChannel()
    {
        FakeQuicClientCertificate certificate = new();
        using QuicTestServer server = new() { ClientSignatureSchemes = [TlsSignatureScheme.RsaPssRsaeSha256] };
        QuicTestChannel channel = new(server);
        WebTransportQuicDialer dialer = new(new FakeDatagramConnector(channel), new AcceptingTlsProvider { QuicTerms = () => OwnHandshakeTerms.Allowed([0x1301], _ => certificate, certificate) }, TimeProvider.System);

        WebTransportException failure = await Assert.ThrowsExactlyAsync<WebTransportException>(async () =>
            await dialer.DialAsync(WebTransportRequest.Of(CurlUrl.Parse(Url), null), CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SslCertProblem, failure.ExitCode);
        Assert.AreEqual(QuicHandshakeUnderTerms.ClientCertificateUnfit, failure.Message);
        Assert.IsTrue(channel.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task DialAsync_CertStatusAndAServerThatStaplesNothing_FailsWithExit91BeforeTheSessionStarts()
    {
        using QuicTestServer server = new();
        QuicTestChannel channel = new(server);
        (string Host, byte[]? Staple)? judged = null;
        ITlsProvider provider = new AcceptingTlsProvider
        {
            QuicTerms = () => OwnHandshakeTerms.Allowed([0x1301], _ => null, refusalOfStapledStatus: (_, host, staple) =>
            {
                judged = (host, staple);
                return "No OCSP response received";
            }),
        };

        WebTransportException failure = await Assert.ThrowsExactlyAsync<WebTransportException>(async () =>
            await new WebTransportQuicDialer(new FakeDatagramConnector(channel), provider, TimeProvider.System).DialAsync(WebTransportRequest.Of(CurlUrl.Parse(Url), null), CancellationToken.None));

        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, failure.ExitCode);
        Assert.AreEqual("No OCSP response received", failure.Message);
        Assert.AreEqual(("wt.example", null), judged);
        Assert.IsTrue(server.Tls!.ClientHello!.Extensions.Any(static extension => extension.Type == TlsExtensionType.StatusRequest), "the server was asked");
        Assert.IsFalse(server.ClientPackets.SelectMany(static packet => packet.Frames).OfType<QuicStreamFrame>().Any(), "nothing of the session was sent");
        Assert.IsTrue(channel.IsDisposed);
    }

    private static WebTransportQuicDialer Dialer(QuicTestServer server, Func<OwnHandshakeTerms> terms) =>
        new(new FakeDatagramConnector(new QuicTestChannel(server)), new AcceptingTlsProvider { QuicTerms = terms }, TimeProvider.System);
}
