using System.Diagnostics.CodeAnalysis;
using System.Net;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Dane.Lookup;

/// <summary>The proxy settings the TLSA lookups take from the transfer, and the path they make (BL-7470, ADR-2004).</summary>
[TestClass]
public sealed class DaneProxyAccessTests
{
    [TestMethod]
    public void From_ProxyTrustCertificateAndPreProxy_TakesThemFromTheTransfer()
    {
        ExtensionOptionValues values = new(
            new Dictionary<string, string> { ["dane"] = "192.0.2.53" },
            new ExtensionTlsTrust(ProxyInsecure: true, ProxyCaCertificateFile: "proxy-ca.pem", ProxyCaCertificateDirectory: "proxy-ca", ProxyPinnedPublicKey: "sha256//pin"),
            new ExtensionConnectionOverrides([], [], "socks5://127.0.0.1:1091"),
            new ExtensionClientCertificates(ProxyCertificate: "proxy.pem", ProxyCertificateType: "PEM", ProxyKey: "proxy.key"));

        Assert.AreEqual(
            new DaneProxyAccess(
                new TlsClientOptions(true, CaCertificateFile: "proxy-ca.pem", CaCertificateDirectory: "proxy-ca", ClientCertificate: "proxy.pem", PrivateKey: "proxy.key", CertificateType: "PEM", PinnedPublicKey: "sha256//pin"),
                new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1091, null)),
            DaneProxyAccess.From(values));
    }

    [TestMethod]
    [DataRow(null, null)]
    [DataRow("", null)]
    [DataRow("nosuch://127.0.0.1:1", null)]
    [DataRow("127.0.0.1:1090", ProxyKind.Socks4)]
    public void From_PreProxyText_IsReadAsCurlReadsIt(string? text, ProxyKind? kind)
    {
        ExtensionOptionValues values = new(new Dictionary<string, string>(), connectionOverrides: new ExtensionConnectionOverrides([], [], text));

        Assert.AreEqual(kind, DaneProxyAccess.From(values).PreProxy?.Kind);
    }

    [TestMethod]
    [DataRow("dns.example", 53, "https://dns.example:53/")]
    [DataRow("2001:db8::53", 5353, "https://[2001:db8::53]:5353/")]
    [DataRow("fe80::1%1", 53, "https://[fe80::1]:53/")]
    public void TrySelect_AResolver_AsksForItsProxyByItsHostAndPort(string host, int port, string expected)
    {
        Uri? asked = null;
        ProxyEndpoint chosen = new(ProxyKind.Http, "127.0.0.1", 3128, null);

        bool selected = DaneProxyAccess.TrySelect(Select, new DaneResolverAddress(host, port), out ProxyEndpoint? proxy);

        Assert.IsTrue(selected);
        Assert.AreEqual(expected, asked!.AbsoluteUri);
        Assert.AreSame(chosen, proxy);

        bool Select(Uri endpoint, out ProxyEndpoint? given, [NotNullWhen(false)] out TransferResult? failure)
        {
            asked = endpoint;
            given = chosen;
            failure = null;
            return true;
        }
    }

    [TestMethod]
    public void TrySelect_HostThatFitsInNoUrl_FailsWithoutAskingForAProxy()
    {
        Assert.IsFalse(DaneProxyAccess.TrySelect(EndpointProxySelection.Always(null), new DaneResolverAddress("a..b", 53), out ProxyEndpoint? proxy));
        Assert.IsNull(proxy);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http)]
    [DataRow(ProxyKind.Http10)]
    [DataRow(ProxyKind.Https)]
    [DataRow(ProxyKind.Socks4)]
    [DataRow(ProxyKind.Socks4a)]
    [DataRow(ProxyKind.Socks5)]
    [DataRow(ProxyKind.Socks5Hostname)]
    public async Task PathThrough_AnyProxy_DialsOnlyTheProxyAndOpensNoUdp(ProxyKind kind)
    {
        RefusingDialer dialer = new();
        CertificateCheckTunnel path = new DaneProxyAccess(new TlsClientOptions(), null).PathThrough(new ProxyEndpoint(kind, "127.0.0.1", 3128, null), new LoopbackResolver(), dialer);

        DatagramOpenResult datagram = await path.DatagramConnector.OpenAsync("192.0.2.53", 53, CancellationToken.None);
        ConnectResult stream = await path.Connector.ConnectAsync(new ConnectTarget("192.0.2.53", 53, UseTls: false), CancellationToken.None);

        Assert.IsNull(datagram.Channel);
        Assert.IsNull(stream.Connection);
        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 3128) }, dialer.Dialled);
    }

    [TestMethod]
    public async Task PathThrough_APreProxy_DialsItBeforeTheHttpProxy()
    {
        RefusingDialer dialer = new();
        DaneProxyAccess access = new(new TlsClientOptions(), new ProxyEndpoint(ProxyKind.Socks5, "127.0.0.1", 1091, null));

        await access.PathThrough(new ProxyEndpoint(ProxyKind.Http, "127.0.0.1", 3128, null), new LoopbackResolver(), dialer)
            .Connector.ConnectAsync(new ConnectTarget("192.0.2.53", 53, UseTls: false), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { new IPEndPoint(IPAddress.Loopback, 1091) }, dialer.Dialled);
    }
}
