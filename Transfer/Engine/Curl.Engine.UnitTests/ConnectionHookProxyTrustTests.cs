using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Api.EngineContracts;
using Curl.Api.Options;
using Curl.Api.Options.Network;
using Curl.Api.Options.Tls;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins BL-7239 (ADR-1827): the TLS provider the managed engine hands a connection hook, for the transfer and for the
/// extensions' own requests, judges an HTTPS forward proxy by the proxy's options and the origin by the origin's.
/// </summary>
[TestClass]
public sealed class ConnectionHookProxyTrustTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true, false, DisplayName = "the origin's checks off")]
    [DataRow(false, true, DisplayName = "the proxy's checks off")]
    public async Task PerformAsync_WithAConnectionHook_HandsItAProviderThatJudgesTheProxyByTheProxysOptions(bool isOriginInsecure, bool isProxyInsecure)
    {
        List<ITlsProvider> given = [];
        IConnector Recorded(IConnector curl, ITlsProvider tls)
        {
            given.Add(tls);
            return curl;
        }

        await using ManagedCurlEngine engine = new(null, _ => new EngineExtensionHooks { ConnectorOver = Recorded, ExtensionRequestConnectorOver = Recorded });
        await using IEasyTransfer easy = engine.CreateEasy();
        easy.Options = new EasyOptions
        {
            Network = new EasyNetworkOptions { Url = "unsupported-scheme://host/" },
            Tls = new EasyTlsOptions { Origin = PeerOf(isOriginInsecure), Proxy = PeerOf(isProxyInsecure) },
        };
        ReadOnlyMemory<byte>[] chain = [SelfSignedCertificate()];
        ConnectTarget proxy = new("proxy.example", 443, true) { IsForwardProxy = true };
        ConnectTarget origin = new("proxy.example", 443, true);

        _ = await easy.PerformAsync(TestContext.CancellationToken);

        Assert.HasCount(2, given);
        foreach (ITlsProvider provider in given)
        {
            Assert.AreEqual(isProxyInsecure, provider.TrustedFor(proxy).VerifyServerCertificateChain(chain, proxy.Host).IsAccepted);
            Assert.AreEqual(isOriginInsecure, provider.TrustedFor(origin).VerifyServerCertificateChain(chain, origin.Host).IsAccepted);
        }
    }

    private static TlsPeerOptions PeerOf(bool isInsecure) => new() { VerifyPeer = !isInsecure, VerifyHost = !isInsecure };

    private static byte[] SelfSignedCertificate()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=proxy.example", key, HashAlgorithmName.SHA256);
        using X509Certificate2 certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
