using Curl.Extended.Protocol.DnsQuery.Client;
using Curl.Extended.Protocol.DnsQuery.Transport.Quic;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Tls;
using Curl.Extended.Protocol.DnsQuery.UnitTests.Wire;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Extended.Protocol.DnsQuery.UnitTests.Transport.Quic;

/// <summary>Pins that <c>--dns-transport quic</c> keeps its handshake to the transfer's TLS options (BL-7721, ADR-2057).</summary>
[TestClass]
public sealed class DnsQuicTlsOptionsTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    private static readonly byte[] Query = new DnsWire().Header(0x1234, 0x0100, 1, 0, 0, 0).Question(DnsWire.Name("example.com"), 1, 1).ToArray();

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(CurlExitCode.SslConnectError, DisplayName = "--tls-max 1.2")]
    [DataRow(CurlExitCode.SslCertProblem, DisplayName = "--cert nosuch.pem")]
    public async Task ExchangeAsync_TheOptionsRuleTheHandshakeOut_FailsWithTheirExitCodeAndSendsNothing(CurlExitCode exitCode)
    {
        using QuicTestServer server = Server();

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () =>
            await ExchangeAsync(new DoqTestChannel(server), () => OwnHandshakeTerms.Refused(exitCode, "ruled out")));

        Assert.AreEqual(exitCode, failure.ExitCode);
        Assert.AreEqual("ruled out", failure.Message);
        Assert.AreEqual(0, server.DatagramsReceived);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_TheOptionsLeaveOneSuiteAndACertificate_OffersItAloneAndPresentsTheCertificate()
    {
        FakeQuicClientCertificate certificate = new();
        using QuicTestServer server = Server(0x1302, TlsSignatureScheme.EcdsaSecp256r1Sha256);
        DoqTestChannel channel = new(server) { Answer = (id, _) => [new QuicResetStreamFrame(id, 0x2, 0)] };

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () =>
            await ExchangeAsync(channel, () => OwnHandshakeTerms.Allowed([0x1302], _ => certificate, certificate)));

        Assert.AreEqual(CurlExitCode.RecvError, failure.ExitCode, "the server reset the query it was sent");
        Assert.HasCount(1, channel.Queries);
        CollectionAssert.AreEqual(new ushort[] { 0x1302 }, server.Tls!.ClientHello!.CipherSuites.ToArray());
        CollectionAssert.AreEqual(certificate.CertificateChain[0], server.Tls.ClientCertificates!.Single());
        Assert.IsTrue(certificate.IsDisposed);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_TheCertificateFitsNoSchemeOfTheServer_FailsWithExit58AndSendsNoQuery()
    {
        FakeQuicClientCertificate certificate = new();
        using QuicTestServer server = Server(0x1301, TlsSignatureScheme.RsaPssRsaeSha256);
        DoqTestChannel channel = new(server);

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () =>
            await ExchangeAsync(channel, () => OwnHandshakeTerms.Allowed([0x1301], _ => certificate, certificate)));

        Assert.AreEqual(CurlExitCode.SslCertProblem, failure.ExitCode);
        Assert.IsEmpty(channel.Queries);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task ExchangeAsync_TheStapledStatusIsRefused_FailsWithExit91AndSendsNoQuery()
    {
        using QuicTestServer server = Server();
        DoqTestChannel channel = new(server);

        DnsQueryException failure = await Assert.ThrowsExactlyAsync<DnsQueryException>(async () =>
            await ExchangeAsync(channel, () => OwnHandshakeTerms.Allowed([0x1301], _ => null, refusalOfStapledStatus: static (_, _, _) => "No OCSP response received")));

        Assert.AreEqual(CurlExitCode.SslInvalidCertStatus, failure.ExitCode);
        Assert.IsEmpty(channel.Queries);
    }

    private static QuicTestServer Server(ushort cipherSuite = 0x1301, params ushort[] clientSignatureSchemes) => new()
    {
        ApplicationProtocol = DnsQuicTransport.ApplicationProtocol,
        CipherSuite = cipherSuite,
        ClientSignatureSchemes = clientSignatureSchemes,
        ConfigureTransportParameters = parameters => parameters with { InitialMaxStreamDataBidiLocal = 1 << 16, InitialMaxStreamDataBidiRemote = 1 << 16, InitialMaxStreamsBidi = 8 },
    };

    private static async Task<byte[]> ExchangeAsync(DoqTestChannel channel, Func<OwnHandshakeTerms> terms)
    {
        TransferContext context = new() { Url = CurlUrl.Parse("dns://dns.example/example.com"), Output = new MemoryStream() };
        return await new DnsQuicTransport(new FakeDatagramConnector(channel), new HandshakingTlsProvider { QuicTerms = terms }).ExchangeAsync("dns.example", 8853, Query, context);
    }
}
