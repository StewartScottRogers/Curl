using System.Diagnostics.CodeAnalysis;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Dane.Lookup;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Dane;

/// <summary>
/// EXT-313 (BL-7470, ADR-2004): the lookups name the server, so they go through the proxy selected for the resolver, over
/// TCP, and never around it.
/// </summary>
[TestClass]
public sealed class DaneCheckHookProxyTests
{
    private static readonly ProxyEndpoint Proxy = new(ProxyKind.Socks5Hostname, "proxy.example", 1080, null);

    private readonly List<CertificateCheckTunnel?> given = [];

    private readonly SignedTree tree = new();

    [TestMethod]
    public async Task RefusalOfAsync_AProxyForTheResolver_LooksUpThroughAPathWithoutUdp()
    {
        DaneCheckHook hook = Hook();
        hook.LookUpThroughProxyOf(EndpointProxySelection.Always(Proxy));

        await RefusalAsync(hook);

        DatagramOpenResult datagram = await given.Single()!.DatagramConnector.OpenAsync("192.0.2.53", 53, CancellationToken.None);
        Assert.IsNull(datagram.Channel);
    }

    [TestMethod]
    public async Task RefusalOfAsync_AProxyThatCarriesNoAnswer_NamesTheProxy()
    {
        tree.Server.OpenFails = true;
        tree.Server.ConnectFails = true;
        DaneCheckHook hook = Hook();
        hook.LookUpThroughProxyOf(EndpointProxySelection.Always(Proxy));

        Assert.AreEqual(
            "DANE: the resolver 192.0.2.53 gave no usable answer for _443._tcp.example.test's TLSA records through the proxy proxy.example:1080",
            await RefusalAsync(hook));
    }

    [TestMethod]
    public async Task RefusalOfAsync_NoProxyForTheResolver_AsksItDirectly()
    {
        DaneCheckHook hook = Hook();
        hook.LookUpThroughProxyOf(EndpointProxySelection.Always(null));

        await RefusalAsync(hook);

        Assert.IsNull(given.Single());
    }

    [TestMethod]
    public async Task RefusalOfAsync_AProxyThatCannotBeUsed_RefusesWithoutLookingUp()
    {
        DaneCheckHook hook = Hook();
        hook.LookUpThroughProxyOf(Unusable);

        Assert.AreEqual("DANE: the proxy for the resolver 192.0.2.53 cannot be used, so _443._tcp.example.test's TLSA records cannot be looked up", await RefusalAsync(hook));
        Assert.IsEmpty(given);
    }

    [TestMethod]
    public async Task RefusalOfAsync_ATunnelAndAProxy_LooksUpThroughTheTunnel()
    {
        CertificateCheckTunnel tunnel = new(tree.Server, tree.Server);
        DaneCheckHook hook = Hook();
        hook.LookUpThroughProxyOf(EndpointProxySelection.Always(Proxy));
        hook.LookUpThrough(tunnel);

        await RefusalAsync(hook);

        Assert.AreSame(tunnel, given.Single());
    }

    [TestMethod]
    public void HookFor_ProxyTrustSettings_ReachTheHook()
    {
        ExtensionOptionValues values = new(
            new Dictionary<string, string> { [DaneExtension.Option.Name] = "192.0.2.53" },
            new ExtensionTlsTrust(ProxyInsecure: true, ProxyCaCertificateFile: "proxy-ca.pem"));

        Assert.AreEqual(
            new DaneProxyAccess(new TlsClientOptions(true, CaCertificateFile: "proxy-ca.pem"), null),
            ((DaneCheckHook)DaneExtension.HookFor(values)!).ProxyAccess);
    }

    private static bool Unusable(Uri endpoint, out ProxyEndpoint? proxy, [NotNullWhen(false)] out TransferResult? failure)
    {
        proxy = null;
        failure = TransferResult.Failure(CurlExitCode.CouldntResolveProxy, "unusable");
        return false;
    }

    private static async Task<string?> RefusalAsync(DaneCheckHook hook) =>
        await hook.RefusalOfAsync([new byte[] { 0x30, 0x01 }], "example.test", 443, CancellationToken.None);

    private DaneCheckHook Hook() => new("192.0.2.53", TimeProvider.System, (_, through) =>
    {
        given.Add(through);
        return tree.Lookup();
    });
}
