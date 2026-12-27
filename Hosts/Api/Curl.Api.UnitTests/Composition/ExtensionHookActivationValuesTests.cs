using Curl.Api.Options;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Api.Composition;

// What an extension hook reads through Curl.Api beside the request's extension options (BL-6726): the transfer's
// --resolve and --connect-to entries, client certificates and SSH trust, as Curl.Console's ExtensionOptionValuesOf gives
// them. The real managed engine with an in-process handler, so nothing is sent.
[TestClass]
public sealed class ExtensionHookActivationValuesTests
{
    private const string ExtensionUrl = "example-extension://host/";

    [TestMethod]
    public async Task SendAsync_ResolveClientCertificateAndKnownHosts_ReachTheActivatorsValues()
    {
        ExtensionOptionValues? seen = null;
        ExtensionHookActivation hooks = new([values => Recorded(values, given => seen = given)], [], [], []);
        await using CurlClient client = CurlClient.Create(new CurlClientOptions(), _ => null, _ => [new AnsweringExtensionHandler()], hooks);

        CurlResponse response = await client.SendAsync(
            new CurlRequest(HttpMethod.Get, ExtensionUrl)
            {
                Network = new CurlNetworkOptions { Resolve = ["hook.example:443:127.0.0.1"], ConnectTo = ["hook.example:443:other.example:8443"] },
                Tls = new CurlTlsOptions
                {
                    Origin = new CurlTlsPeerOptions { Certificate = "client.pem", CertificateType = "PEM", Key = "client.key" },
                    Proxy = new CurlTlsPeerOptions { Certificate = "proxy.pem", Key = "proxy.key" },
                },
                Ssh = new CurlSshOptions { KnownHostsFile = "known_hosts", HostPublicKeySha256 = "c2hhMjU2" },
            },
            CancellationToken.None);
        await response.Body.DisposeAsync();

        Assert.IsNotNull(seen);
        CollectionAssert.AreEqual(new[] { "hook.example:443:127.0.0.1" }, seen.ConnectionOverrides.ResolveEntries.ToArray());
        CollectionAssert.AreEqual(new[] { "hook.example:443:other.example:8443" }, seen.ConnectionOverrides.ConnectToMappings.ToArray());
        Assert.AreEqual(new ExtensionClientCertificates("client.pem", "PEM", "client.key", "proxy.pem", null, "proxy.key"), seen.ClientCertificates);
        Assert.AreEqual(new ExtensionSshTrust("known_hosts", "c2hhMjU2"), seen.SshTrust);
    }

    [TestMethod]
    public void ValuesOf_DefaultOptions_GivesNoOverridesCertificatesOrSshTrust()
    {
        ExtensionOptionValues values = ExtensionHookActivation.ValuesOf(new EasyOptions());

        Assert.IsEmpty(values.ConnectionOverrides.ResolveEntries);
        Assert.IsEmpty(values.ConnectionOverrides.ConnectToMappings);
        Assert.IsNull(values.ConnectionOverrides.PreProxy);
        Assert.AreEqual(new ExtensionClientCertificates(), values.ClientCertificates);
        Assert.AreEqual(new ExtensionSshTrust(), values.SshTrust);
    }

    [TestMethod]
    public void ValuesOf_APreProxy_GivesItAsTheConnectionOverridesPreProxy()
    {
        ExtensionOptionValues values = ExtensionHookActivation.ValuesOf(new EasyOptions { Proxy = new() { PreProxy = "socks5://192.0.2.7:1080" } });

        Assert.AreEqual("socks5://192.0.2.7:1080", values.ConnectionOverrides.PreProxy);
    }

    [TestMethod]
    public void ValuesOf_TheOptionsChoosingTheServer_GivesThemAsRoutingOptions_Adr2002()
    {
        ExtensionOptionValues values = ExtensionHookActivation.ValuesOf(new EasyOptions { Network = new() { UnixSocketPath = "/run/a.sock", DohUrl = "https://doh.test/q", DnsServers = "192.0.2.53" } });

        CollectionAssert.AreEqual(new[] { "unix-socket=/run/a.sock", "doh-url=https://doh.test/q", "dns-servers=192.0.2.53" }, values.ConnectionOverrides.RoutingOptions.ToArray());
    }
    private static ITransferHook? Recorded(ExtensionOptionValues values, Action<ExtensionOptionValues> record)
    {
        record(values);
        return null;
    }

    private sealed class AnsweringExtensionHandler : IProtocolHandler
    {
        public IReadOnlyCollection<string> SupportedSchemes { get; } = ["example-extension"];

        public ValueTask<TransferResult> ExecuteAsync(ITransferContext context) => ValueTask.FromResult(TransferResult.Success(0));
    }
}
