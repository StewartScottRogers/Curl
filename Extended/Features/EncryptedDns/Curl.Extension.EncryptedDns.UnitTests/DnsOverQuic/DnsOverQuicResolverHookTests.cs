using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns.DnsOverQuic;

[TestClass]
public sealed class DnsOverQuicResolverHookTests
{
    [TestMethod]
    public async Task ResolverOver_CurlsResolver_GivesADnsOverQuicResolverThatAnswersALiteralWithoutTheServer()
    {
        var curlResolver = new FixedDnsResolver(IPAddress.Parse("192.0.2.9"));
        var hook = new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example"));

        IDnsResolver resolver = hook.ResolverOver(curlResolver);
        IReadOnlyList<IPAddress> addresses = await resolver.ResolveAsync("[2001:db8::1]", CancellationToken.None);

        Assert.IsInstanceOfType<DnsOverQuicResolver>(resolver);
        Assert.AreEqual(IPAddress.Parse("2001:db8::1"), addresses.Single());
        Assert.AreEqual(0, curlResolver.LookupCount);
    }

    [TestMethod]
    public async Task ServerJudgeUnder_ACertificateCheck_RunsIt()
    {
        CertificateCheckHooks checks = CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => new RefusingCheck()]);
        var hook = new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example"));

        Assert.AreEqual("refused", await hook.ServerJudgeUnder(checks).RefusalOfChecksAsync([], "doq.example", 853, ServerTransport.Udp, CancellationToken.None));
        Assert.IsNull(await hook.ServerJudgeUnder(CertificateCheckHooks.None).RefusalOfChecksAsync([], "doq.example", 853, ServerTransport.Udp, CancellationToken.None));
    }

    [TestMethod]
    public void ResolverOver_NullResolver_Throws() =>
        Assert.ThrowsExactly<ArgumentNullException>(() => new DnsOverQuicResolverHook(new DnsOverQuicServer("doq.example")).ResolverOver(null!));

    private sealed class RefusingCheck : ICertificateCheckHook
    {
        public ExtensionOption Option { get; } = new("test-dane", ExtensionOptionArgument.None, "Test DANE");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken) =>
            ValueTask.FromResult<string?>("refused");
    }
}
