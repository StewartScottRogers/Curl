using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins BL-7239 (ADR-1827): a connection hook that runs curl's handshake itself, such as <c>--ssh-jump</c>, judges an HTTPS
/// forward proxy by the <c>--proxy-*</c> TLS options and the origin by its own.
/// </summary>
[TestClass]
public sealed class ForwardProxyAwareTlsProviderTests
{
    private static readonly ConnectTarget Proxy = new("proxy.example", 443, UseTls: true) { IsForwardProxy = true };

    private static readonly ConnectTarget Origin = new("origin.example", 443, UseTls: true);

    private static readonly string[] Http11 = ["http/1.1"];

    [TestMethod]
    [DataRow(true, false, DisplayName = "-k alone does not turn off the proxy's check")]
    [DataRow(false, true, DisplayName = "--proxy-insecure alone does")]
    public void TrustedFor_AForwardProxy_JudgesItsCertificateByTheProxyOptionsAlone(bool isOriginInsecure, bool isProxyInsecure)
    {
        var origin = new SslStreamTlsProvider(new TlsClientOptions(isOriginInsecure), TimeProvider.System);
        var proxy = new SslStreamTlsProvider(new TlsClientOptions(isProxyInsecure), TimeProvider.System);
        ITlsProvider provider = new ForwardProxyAwareTlsProvider(origin, proxy);
        ReadOnlyMemory<byte>[] certificates = [SelfSignedCertificate()];

        ServerCertificateChainVerdict forProxy = provider.TrustedFor(Proxy).VerifyServerCertificateChain(certificates, Proxy.Host);
        ServerCertificateChainVerdict forOrigin = provider.TrustedFor(Origin).VerifyServerCertificateChain(certificates, Origin.Host);

        Assert.AreEqual(isProxyInsecure, forProxy.IsAccepted);
        Assert.AreEqual(isOriginInsecure, forOrigin.IsAccepted);
        Assert.AreEqual(isOriginInsecure, provider.VerifyServerCertificateChain(certificates, Origin.Host).IsAccepted);
    }

    [TestMethod]
    public async Task TrustedFor_AForwardProxy_RunsTheProxysHandshakeAndReportsItAsAProxys()
    {
        FakeTlsProvider origin = new();
        FakeTlsProvider proxy = new();
        ITlsProvider trusted = new ForwardProxyAwareTlsProvider(origin, proxy).TrustedFor(Proxy);

        await trusted.AuthenticateAsClientAsync(new FakeConnection(), Proxy.Host, CancellationToken.None);
        await trusted.AuthenticateAsClientAsync(new FakeConnection(), Proxy.Host, NoTransferEvents.Instance, CancellationToken.None);
        await trusted.AuthenticateAsClientAsync(new FakeConnection(), Proxy.Host, NoTransferEvents.Instance, Http11, CancellationToken.None);

        Assert.AreEqual(0, origin.HandshakeCount);
        CollectionAssert.AreEqual(new[] { true, true, true }, proxy.ReceivedIsProxy);
        Assert.AreEqual(Proxy.Host, proxy.ReceivedTargetHost);
        Assert.AreSame(Http11, proxy.ReceivedApplicationProtocols[^1]);
    }

    [TestMethod]
    public async Task AnyOtherTarget_RunsTheOriginsHandshake()
    {
        FakeTlsProvider origin = new();
        FakeTlsProvider proxy = new();
        ITlsProvider provider = new ForwardProxyAwareTlsProvider(origin, proxy);

        Assert.AreSame(origin, provider.TrustedFor(Origin));
        await provider.AuthenticateAsClientAsync(new FakeConnection(), Origin.Host, CancellationToken.None);
        await provider.AuthenticateAsClientAsync(new FakeConnection(), Origin.Host, NoTransferEvents.Instance, CancellationToken.None);
        await provider.AuthenticateAsClientAsync(new FakeConnection(), Origin.Host, NoTransferEvents.Instance, Http11, CancellationToken.None);

        Assert.AreEqual(3, origin.HandshakeCount);
        Assert.AreEqual(0, proxy.HandshakeCount);
        Assert.ThrowsExactly<ArgumentNullException>(() => provider.TrustedFor(null!));
    }

    [TestMethod]
    public void TrustedFor_AForwardProxyWhoseProviderReportsNoHandshake_GivesThatProvider()
    {
        PlainTlsProvider proxy = new();

        Assert.AreSame(proxy, new ForwardProxyAwareTlsProvider(new FakeTlsProvider(), proxy).TrustedFor(Proxy));
    }

    private static byte[] SelfSignedCertificate()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=proxy.example", key, HashAlgorithmName.SHA256);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }

    private sealed class PlainTlsProvider : ITlsProvider
    {
        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            throw new NotSupportedException("never authenticates");
    }
}
