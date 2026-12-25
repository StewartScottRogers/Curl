using Curl.Extension.Abstractions;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

/// <summary>
/// The <c>--dns-over-quic</c> server's certificate is judged with the transfer's <c>--cacert</c>, <c>--capath</c>,
/// <c>-k</c> and <c>--ssl-no-revoke</c>, as the <c>--dns-over-tls</c> one's is, and a refused one is named (EXT-270, ADR-1810).
/// </summary>
[TestClass]
public sealed class DnsOverQuicTrustTests
{
    private const int HangTimeoutMilliseconds = 120_000;

    [TestMethod]
    public void ActivateDnsOverQuic_CaCertificatePathAndSslNoRevoke_VerifiesWithThem() =>
        Assert.AreEqual(
            new TlsClientOptions(false, CaCertificateFile: "ca.pem", CaCertificateDirectory: "capath", SkipRevocationCheck: true),
            HookUnder(new ExtensionTlsTrust(false, "ca.pem", "capath", SkipRevocationCheck: true)).TlsOptions);

    [TestMethod]
    public void ActivateDnsOverQuic_Insecure_SkipsVerification() =>
        Assert.AreEqual(new TlsClientOptions(true), HookUnder(new ExtensionTlsTrust(true)).TlsOptions);

    [TestMethod]
    public void ActivateDnsOverQuic_NoTrustOptions_UsesTheSystemStoreAndVerifies()
    {
        Assert.AreEqual(new TlsClientOptions(), HookUnder(new ExtensionTlsTrust()).TlsOptions);
        Assert.AreEqual(new TlsClientOptions(), new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example")).TlsOptions);
    }

    [TestMethod]
    [Timeout(HangTimeoutMilliseconds, CooperativeCancellation = true)]
    [DataRow(false, DnsLookupFailure.DnsOverQuicCertificateNotTrusted)]
    [DataRow(true, DnsLookupFailure.None)]
    public async Task ResolveWithFailureReasonAsync_AServerOfAnUntrustedCertificate_IsRefusedAndNamedUnlessInsecure(bool insecure, DnsLookupFailure expected)
    {
        using QuicTestServer server = DnsOverQuicResolverTests.DoqServer();
        DoqTestChannel channel = new(server) { Answer = (id, _) => [new Curl.Quic.QuicStreamFrame(id, 0, ReadOnlyMemory<byte>.Empty, IsFin: true)] };
        ITlsProvider judge = HookUnder(new ExtensionTlsTrust(insecure)).ServerJudgeUnder(Curl.Extension.Abstractions.Certificates.CertificateCheckHooks.None);
        DnsOverQuicResolver resolver = new(new FakeDatagramConnector(channel), judge, new DnsOverQuicServer("localhost"), TimeProvider.System);

        DnsResolution resolution = await resolver.ResolveWithFailureReasonAsync("example.com", CancellationToken.None);

        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(expected, resolution.Failure);
        Assert.AreEqual(insecure, server.ClientFinishedReceived);
    }

    private static DnsOverQuicResolverHook HookUnder(ExtensionTlsTrust trust) =>
        (DnsOverQuicResolverHook)EncryptedDnsExtension.ActivateDnsOverQuic(new(new Dictionary<string, string> { ["dns-over-quic"] = "doq.example" }, trust))!;
}
