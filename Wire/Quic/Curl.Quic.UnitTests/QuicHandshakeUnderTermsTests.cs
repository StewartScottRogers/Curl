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

    [TestMethod]
    public void SettingsFrom_TheTermsGiveGroups_OffersThemAndKeepsTheHandlersOwnOtherwise()
    {
        QuicClientSettings own = QuicClientConnectionStateTest.CurlSettingsWithoutMlKem;
        using OwnHandshakeTerms given = OwnHandshakeTerms.Allowed([0x1301], _ => null, groups: new OfferedTlsGroups([TlsNamedGroup.Secp256r1, TlsNamedGroup.X25519], [TlsNamedGroup.Secp256r1]));
        using OwnHandshakeTerms none = OwnHandshakeTerms.Allowed([0x1301], _ => null);

        Tls13ClientSettings applied = new QuicHandshakeUnderTerms(given, "h").SettingsFrom(own).Tls;

        CollectionAssert.AreEqual(new ushort[] { TlsNamedGroup.Secp256r1, TlsNamedGroup.X25519 }, applied.SupportedGroups.ToArray());
        CollectionAssert.AreEqual(new ushort[] { TlsNamedGroup.Secp256r1 }, applied.KeyShareGroups.ToArray());
        Assert.AreSame(own.Tls.SupportedGroups, new QuicHandshakeUnderTerms(none, "h").SettingsFrom(own).Tls.SupportedGroups);
        Assert.AreSame(own.Tls.KeyShareGroups, new QuicHandshakeUnderTerms(none, "h").SettingsFrom(own).Tls.KeyShareGroups);
    }

    [TestMethod]
    [Timeout(QuicTest.HangTimeoutMilliseconds, CooperativeCancellation = true)]
    public async Task RunAsync_TheTermsJudgeTheStapledStatus_AsksForItAndFailsWithExit91WhenTheyRefuse()
    {
        List<(IReadOnlyList<byte[]> Certificates, string Host, byte[]? Staple)> judged = [];
        string? refusal = "No OCSP response received";
        using OwnHandshakeTerms terms = OwnHandshakeTerms.Allowed([0x1301], _ => null, refusalOfStapledStatus: (certificates, host, staple) =>
        {
            judged.Add((certificates, host, staple));
            return refusal;
        });
        using QuicTestServer silent = new();
        using QuicTestServer stapling = new() { StapledOcspResponse = [0x30, 0x00] };

        Assert.AreEqual(new QuicHandshakeFailure(CurlExitCode.SslInvalidCertStatus, refusal), await RunAsync(silent, terms));
        refusal = null;
        Assert.IsNull(await RunAsync(stapling, terms));

        Assert.HasCount(2, judged);
        Assert.IsTrue(judged.All(static given => given.Host == "quic.example" && given.Certificates.Count == 1));
        Assert.IsNull(judged[0].Staple);
        CollectionAssert.AreEqual(new byte[] { 0x30, 0x00 }, judged[1].Staple);
    }

    [TestMethod]
    public void SettingsFrom_OnlyTermsThatJudgeTheStatus_AskForItAfterTheGroups()
    {
        QuicClientSettings own = QuicClientConnectionStateTest.CurlSettingsWithoutMlKem;
        using OwnHandshakeTerms judging = OwnHandshakeTerms.Allowed([0x1301], _ => null, refusalOfStapledStatus: (_, _, _) => null);
        using OwnHandshakeTerms none = OwnHandshakeTerms.Allowed([0x1301], _ => null);

        Tls13ClientSettings asking = new QuicHandshakeUnderTerms(judging, "h").SettingsFrom(own).Tls;
        Tls13ClientSettings silent = new QuicHandshakeUnderTerms(none, "h").SettingsFrom(own).Tls;

        List<TlsExtensionType> order = [.. asking.ExtensionOrder];
        Assert.IsTrue(asking.RequestOcspStatus);
        Assert.AreEqual(order.IndexOf(TlsExtensionType.SupportedGroups) + 1, order.IndexOf(TlsExtensionType.StatusRequest));
        Assert.IsFalse(silent.RequestOcspStatus);
        Assert.AreSame(own.Tls.ExtensionOrder, silent.ExtensionOrder);
    }

    private async Task<QuicHandshakeFailure?> RunAsync(QuicTestServer server, OwnHandshakeTerms terms)
    {
        QuicHandshakeUnderTerms handshake = new(terms, "quic.example");
        using QuicClientConnectionState state = QuicClientConnectionStateTest.Client(handshake.SettingsFrom(QuicClientConnectionStateTest.CurlSettingsWithoutMlKem));
        return await handshake.RunAsync(state, new QuicTestChannel(server), new ManualTimerTimeProvider(), TestContext.CancellationToken);
    }
}
