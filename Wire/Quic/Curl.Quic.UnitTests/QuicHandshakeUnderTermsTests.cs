using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Quic;

/// <summary>Pins a QUIC handshake held to the terms a transfer's TLS options leave it (ADR-2057).</summary>
[TestClass]
public sealed class QuicHandshakeUnderTermsTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunAsync_TheServerAsksForACertificateTheTermsGive_PresentsItAndOffersTheirSuites()
    {
        using FakeQuicClientCertificate certificate = new();
        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([0x1302], _ => certificate);
        using QuicTestServer server = new() { CipherSuite = 0x1302, ClientSignatureSchemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256] };

        Assert.IsNull(await RunAsync(server, terms));

        CollectionAssert.AreEqual(certificate.CertificateChain[0], server.Tls!.ClientCertificates!.Single());
        Assert.IsTrue(server.ClientFinishedReceived);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunAsync_TheServerAsksAndTheTermsGiveNone_SendsAnEmptyCertificate()
    {
        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([0x1301], _ => null);
        using QuicTestServer server = new() { ClientSignatureSchemes = [TlsSignatureScheme.EcdsaSecp256r1Sha256] };

        Assert.IsNull(await RunAsync(server, terms));

        Assert.IsEmpty(server.Tls!.ClientCertificates!);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunAsync_TheCertificateFitsNoSchemeOfTheServer_IsExit58()
    {
        using FakeQuicClientCertificate certificate = new();
        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([0x1301], _ => certificate);
        using QuicTestServer server = new() { ClientSignatureSchemes = [TlsSignatureScheme.RsaPssRsaeSha256] };

        QuicHandshakeFailure? failure = await RunAsync(server, terms);

        Assert.AreEqual(new QuicHandshakeFailure(CurlExitCode.SslCertProblem, QuicHandshakeUnderTerms.ClientCertificateUnfit), failure);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunAsync_TheServerDoesNotAskOrRefusesTheHello_NeedsNoCertificateOrGivesItsFailure()
    {
        using FakeQuicClientCertificate certificate = new();
        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([0x1301], _ => certificate);
        using QuicTestServer silent = new();
        using QuicTestServer closing = new() { CloseAfterClientHello = 0x0128 };

        Assert.IsNull(await RunAsync(silent, terms));
        Assert.IsNull(silent.Tls!.ClientCertificates);
        Assert.IsNotNull((await RunAsync(closing, terms))!.ServerClose);
    }

    private async Task<QuicHandshakeFailure?> RunAsync(QuicTestServer server, OwnHandshakeTerms terms)
    {
        QuicHandshakeUnderTerms handshake = new(terms);
        using QuicClientConnectionState state = QuicClientConnectionStateTest.Client(handshake.SettingsFrom(QuicClientConnectionStateTest.CurlSettingsWithoutMlKem));
        return await handshake.RunAsync(state, new QuicTestChannel(server), new ManualTimerTimeProvider(), TestContext.CancellationToken);
    }
}
