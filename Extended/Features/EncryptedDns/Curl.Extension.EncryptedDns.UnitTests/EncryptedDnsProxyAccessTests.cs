using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.EncryptedDns.DnsOverQuic;
using Curl.Extension.EncryptedDns.DnsOverTls;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.EncryptedDns;

/// <summary>The proxy settings both options take from the transfer (ADR-1716).</summary>
[TestClass]
public sealed class EncryptedDnsProxyAccessTests
{
    [TestMethod]
    public void Activate_ProxyTrustCertificateAndPreProxy_ReachBothHooks()
    {
        ExtensionOptionValues values = new(
            new Dictionary<string, string> { ["dns-over-tls"] = "dot.example", ["dns-over-quic"] = "doq.example" },
            new ExtensionTlsTrust(ProxyInsecure: true, ProxyCaCertificateFile: "proxy-ca.pem", ProxyCaCertificateDirectory: "proxy-ca", ProxyPinnedPublicKey: "sha256//pin"),
            new ExtensionConnectionOverrides([], [], "socks5://127.0.0.1:1091"),
            new ExtensionClientCertificates(ProxyCertificate: "proxy.pem", ProxyCertificateType: "PEM", ProxyKey: "proxy.key"));
        EncryptedDnsProxyAccess expected = new(
            new TlsClientOptions(true, CaCertificateFile: "proxy-ca.pem", CaCertificateDirectory: "proxy-ca", ClientCertificate: "proxy.pem", PrivateKey: "proxy.key", CertificateType: "PEM", PinnedPublicKey: "sha256//pin"),
            new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1091, null));

        Assert.AreEqual(expected, ((DnsOverTlsResolverHook)EncryptedDnsExtension.ActivateDnsOverTls(values)!).ProxyAccess);
        Assert.AreEqual(expected, ((DnsOverQuicResolverHook)EncryptedDnsExtension.ActivateDnsOverQuic(values)!).ProxyAccess);
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", null)]
    [DataRow("nosuch://127.0.0.1:1", null)]
    [DataRow("127.0.0.1:1090", ProxyKind.Socks4)]
    public void From_PreProxyText_IsReadAsCurlReadsIt(string? text, ProxyKind? kind)
    {
        ExtensionOptionValues values = new(new Dictionary<string, string>(), connectionOverrides: new ExtensionConnectionOverrides([], [], text));

        Assert.AreEqual(kind, EncryptedDnsProxyAccess.From(values).PreProxy?.Kind);
    }

    [TestMethod]
    public void TrySelect_HostThatFitsInNoUrl_FailsWithoutAskingForAProxy()
    {
        bool selected = EncryptedDnsProxyAccess.TrySelect(EndpointProxySelection.Always(null), "a..b", 853, out ProxyEndpoint? proxy);

        Assert.IsFalse(selected);
        Assert.IsNull(proxy);
    }

    [TestMethod]
    public async Task ConnectorOver_PreProxy_IsDialledBeforeTheHttpProxy()
    {
        DialedAddressRecorder dialer = new();
        EncryptedDnsProxyAccess access = new(new TlsClientOptions(), new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1091, null));

        _ = await access.ConnectorOver(new FixedDnsResolver(IPAddress.Loopback), dialer, new SslStreamTlsProvider(new TlsClientOptions(), TimeProvider.System))
            .ConnectAsync(new ConnectTarget("dot.example", 853, UseTls: false) { Proxy = new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 3128, null) }, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 1091) }, dialer.Dialled);
    }
}
