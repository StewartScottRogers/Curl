using System.Net;
using System.Net.Sockets;
using Curl.Extension.Abstractions;
using Curl.Extension.ObliviousDoh.Http;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh;

/// <summary>
/// Pins that <c>--odoh-proxy</c> and <c>--odoh-target</c> connections follow the transfer's <c>--resolve</c>,
/// <c>--connect-to</c>, <c>--cacert</c>, <c>--capath</c>, <c>-k</c> and <c>--ssl-no-revoke</c>, as <c>--doh-url</c>
/// does, and that a failure to reach or verify the proxy or the target names it (EXT-149, BL-6389).
/// </summary>
[TestClass]
public sealed class ObliviousDohResolveAndTrustOptionsTests
{
    private static readonly ObliviousDohEndpoints Endpoints = ObliviousDohEndpoints.Parse("https://proxy.example/proxy", "https://target.example/dns-query");

    [TestMethod]
    public void ActivateResolver_TrustAndOverrides_ReachTheHook()
    {
        ExtensionTlsTrust trust = new(true, "ca.pem", "cadir", SkipRevocationCheck: true);
        ExtensionConnectionOverrides overrides = new(["target.test:443:127.0.0.1"], ["proxy.test:443:127.0.0.1:8443"]);
        ExtensionOptionValues values = new(
            new Dictionary<string, string> { ["odoh-proxy"] = "https://proxy.test/proxy", ["odoh-target"] = "https://target.test/dns-query" },
            trust,
            overrides);

        var hook = (ObliviousDohResolverHook)ObliviousDohExtension.ActivateResolver(values)!;

        Assert.AreEqual(new TlsClientOptions(true, CaCertificateFile: "ca.pem", CaCertificateDirectory: "cadir", SkipRevocationCheck: true), hook.TlsOptions);
        Assert.AreSame(overrides, hook.ConnectionOverrides);
    }

    [TestMethod]
    public void ActivateResolver_ProxyTrustAndCertificate_ReachTheHooksProxyTlsOptions()
    {
        ExtensionOptionValues values = new(
            new Dictionary<string, string> { ["odoh-proxy"] = "https://p.test/p", ["odoh-target"] = "https://t.test/dns-query" },
            new ExtensionTlsTrust(ProxyInsecure: true, ProxyCaCertificateFile: "pca.pem", ProxyCaCertificateDirectory: "pcadir", ProxyPinnedPublicKey: "sha256//x"),
            clientCertificates: new ExtensionClientCertificates("c", "PEM", "k", "pc.p12", "P12", "pk"));

        var hook = (ObliviousDohResolverHook)ObliviousDohExtension.ActivateResolver(values)!;

        Assert.AreEqual(new TlsClientOptions(), hook.TlsOptions);
        Assert.AreEqual(
            new TlsClientOptions(true, CaCertificateFile: "pca.pem", CaCertificateDirectory: "pcadir", ClientCertificate: "pc.p12", PrivateKey: "pk", CertificateType: "P12", PinnedPublicKey: "sha256//x"),
            hook.ProxyTlsOptions);
    }

    [TestMethod]
    public void ActivateResolver_NoTrustOrOverrides_UsesTheSystemStoreAndNoOverrides()
    {
        ExtensionOptionValues values = new(new Dictionary<string, string> { ["odoh-proxy"] = "https://p.test/p", ["odoh-target"] = "https://t.test/dns-query" });

        var hook = (ObliviousDohResolverHook)ObliviousDohExtension.ActivateResolver(values)!;

        Assert.AreEqual(new TlsClientOptions(), hook.TlsOptions);
        Assert.AreSame(ExtensionConnectionOverrides.None, hook.ConnectionOverrides);
    }

    [TestMethod]
    public async Task ResolverOver_ResolveEntryForTheTarget_DialsTheEntryAddressWithoutAskingCurlsResolver()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        ObliviousDohEndpoints endpoints = ObliviousDohEndpoints.Parse($"http://odoh-relay.test:{port}/proxy", $"http://odoh-target.test:{port}/dns-query");
        var hook = new ObliviousDohResolverHook(endpoints, new TlsClientOptions(), new ExtensionConnectionOverrides([$"odoh-target.test:{port}:127.0.0.1", $"odoh-relay.test:{port}:127.0.0.1"], []));
        IDnsResolver resolver = hook.ResolverOver(new ThrowingResolver());

        Task<IReadOnlyList<IPAddress>> lookUp = resolver.ResolveAsync("www.example.test", CancellationToken.None).AsTask();
        using TcpClient accepted = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
        accepted.Close();

        Assert.IsEmpty(await lookUp);
    }

    [TestMethod]
    public async Task ResolverOver_ConnectToForTheTarget_DialsTheMappedAddress()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        ObliviousDohEndpoints endpoints = ObliviousDohEndpoints.Parse("http://odoh-relay.test:81/proxy", "http://odoh-target.test:80/dns-query");
        var hook = new ObliviousDohResolverHook(endpoints, new TlsClientOptions(), new ExtensionConnectionOverrides([], [$"odoh-target.test:80:127.0.0.1:{port}"]));
        IDnsResolver resolver = hook.ResolverOver(new ThrowingResolver());

        Task<IReadOnlyList<IPAddress>> lookUp = resolver.ResolveAsync("www.example.test", CancellationToken.None).AsTask();
        using TcpClient accepted = await listener.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
        accepted.Close();

        Assert.IsEmpty(await lookUp);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_TargetNotReached_NamesTheTarget()
    {
        var connector = new FakeConnector(_ => []) { FailureFor = (_, _) => CurlExitCode.CouldntConnect };

        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(connector), Endpoints).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(DnsLookupFailure.ObliviousDohTargetUnreachable, resolution.Failure);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_TargetCertificateNotTrusted_NamesTheTarget()
    {
        var connector = new FakeConnector(_ => []) { FailureFor = (_, _) => CurlExitCode.PeerFailedVerification };

        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(connector), Endpoints).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.AreEqual(DnsLookupFailure.ObliviousDohTargetCertificateNotTrusted, resolution.Failure);
    }

    [TestMethod]
    [DataRow(CurlExitCode.CouldntConnect, DnsLookupFailure.ObliviousDohProxyUnreachable)]
    [DataRow(CurlExitCode.PeerFailedVerification, DnsLookupFailure.ObliviousDohProxyCertificateNotTrusted)]
    [DataRow(CurlExitCode.SslCertProblem, DnsLookupFailure.ObliviousDohProxyCertificateNotTrusted)]
    [DataRow(CurlExitCode.SslIssuerError, DnsLookupFailure.ObliviousDohProxyCertificateNotTrusted)]
    public async Task ResolveWithFailureReasonAsync_ProxyFailsEveryQuery_NamesTheProxy(CurlExitCode exitCode, DnsLookupFailure expected)
    {
        using var target = new TestTarget();
        var connector = new FakeConnector(request => FakeConnector.Ok(target.ConfigsBytes())) { FailureFor = (connectTarget, _) => connectTarget.Host == "proxy.example" ? exitCode : null };

        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(connector), Endpoints).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(expected, resolution.Failure);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_OnlyTheSecondQueryFails_NamesTheProxy()
    {
        using var target = new TestTarget();
        var connector = new FakeConnector(request => request[0] == (byte)'G' ? FakeConnector.Ok(target.ConfigsBytes()) : FakeConnector.Ok([0x02]))
        {
            FailureFor = (_, attempt) => attempt == 3 ? CurlExitCode.CouldntConnect : null,
        };

        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(connector), Endpoints).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.AreEqual(DnsLookupFailure.ObliviousDohProxyUnreachable, resolution.Failure);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_AddressesFound_HasNoFailure()
    {
        using var target = new TestTarget();
        var connector = new FakeConnector(request => request[0] == (byte)'G'
            ? FakeConnector.Ok(target.ConfigsBytes())
            : FakeConnector.Ok(target.Respond(FakeConnector.BodyOf(request), TestTarget.AnswerTo)));

        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(connector), Endpoints).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.IsNotEmpty(resolution.Addresses);
        Assert.AreEqual(DnsLookupFailure.None, resolution.Failure);
    }

    [TestMethod]
    public async Task ResolveWithFailureReasonAsync_AnAddressLiteral_HasNoFailure()
    {
        DnsResolution resolution = await new ObliviousDohResolver(new ObliviousDohHttpClient(new FakeConnector(_ => [])), Endpoints).ResolveWithFailureReasonAsync("192.0.2.9", CancellationToken.None);

        Assert.AreEqual(IPAddress.Parse("192.0.2.9"), resolution.Addresses.Single());
        Assert.AreEqual(DnsLookupFailure.None, resolution.Failure);
    }

    [TestMethod]
    public async Task ExchangeAsync_ConnectFailureOrResetOrAnswer_SaysWhy()
    {
        Uri uri = new("https://proxy.example/proxy");

        ObliviousDohExchange refused = await new ObliviousDohHttpClient(new FakeConnector(_ => []) { Fails = true }).ExchangeAsync(uri, null, CancellationToken.None);
        ObliviousDohExchange untrusted = await new ObliviousDohHttpClient(new FakeConnector(_ => []) { FailureFor = (_, _) => CurlExitCode.PeerFailedVerification }).ExchangeAsync(uri, null, CancellationToken.None);
        ObliviousDohExchange reset = await new ObliviousDohHttpClient(new FakeConnector(_ => []) { ThrowOnWrite = true }).ExchangeAsync(uri, null, CancellationToken.None);
        ObliviousDohExchange answered = await new ObliviousDohHttpClient(new FakeConnector(_ => FakeConnector.Ok([1]))).ExchangeAsync(uri, null, CancellationToken.None);

        Assert.AreEqual(ObliviousDohConnectFailure.Unreachable, refused.ConnectFailure);
        Assert.AreEqual(ObliviousDohConnectFailure.CertificateNotTrusted, untrusted.ConnectFailure);
        Assert.AreEqual(ObliviousDohConnectFailure.None, reset.ConnectFailure);
        Assert.IsNull(reset.Response);
        Assert.AreEqual(ObliviousDohConnectFailure.None, answered.ConnectFailure);
        Assert.AreEqual(200, answered.Response!.StatusCode);
    }

    private sealed class ThrowingResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            IPAddress.TryParse(host, out IPAddress? literal)
                ? ValueTask.FromResult<IReadOnlyList<IPAddress>>([literal])
                : throw new InvalidOperationException($"curl's resolver was asked for {host}");
    }
}
