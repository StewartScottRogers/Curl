using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Conformance;
using Curl.Extension.Abstractions;
using Curl.Extension.Abstractions.Certificates;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.ObliviousDoh;

/// <summary>
/// The option group's certificate checks judge the Oblivious DoH target and proxy (BL-7088, ADR-1703): nothing is sent to
/// one a check refuses, and every connection makes a full handshake, so a check always sees the chain.
/// </summary>
[TestClass]
public sealed class ObliviousDohCertificateCheckTests
{
    private static X509Certificate2 s_certificate = null!;

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 created = new CertificateRequest("CN=odoh.example", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_certificate = Curl.Testing.TestServerCertificateKeys.Persist(created);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_certificate.Dispose();

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    [DataRow("target.example", 1, DnsLookupFailure.ObliviousDohTargetCertificateNotTrusted)]
    [DataRow("relay.example", 3, DnsLookupFailure.ObliviousDohProxyCertificateNotTrusted)]
    public async Task ResolveWithFailureReasonAsync_ACheckRefusesAServer_SendsItNothingAndResolvesNothing(string refusedHost, int connections, DnsLookupFailure failure)
    {
        using TestTarget target = new();
        TlsHttpDialer dialer = new(target);
        RecordingCheck check = new(refusedHost);

        DnsResolution resolution = await ((IDnsResolverWithFailureReason)ResolverUnder(check, dialer)).ResolveWithFailureReasonAsync("www.example.test", CancellationToken.None);

        Assert.IsEmpty(resolution.Addresses);
        Assert.AreEqual(failure, resolution.Failure);
        Assert.HasCount(connections, check.Given);
        int[] received = await Task.WhenAll(dialer.Served);
        Assert.IsTrue(received.Zip(check.Given).All(served => (served.First == 0) == (served.Second.Host == refusedHost)), "only a refused server is sent nothing");
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ResolveAsync_ACheckLetsBothServersStand_ResolvesAndShowsItTheChainEachTime()
    {
        using TestTarget target = new();
        RecordingCheck check = new(refusedHost: null);

        IReadOnlyList<IPAddress> addresses = await ResolverUnder(check, new TlsHttpDialer(target)).ResolveAsync("www.example.test", CancellationToken.None);

        Assert.HasCount(2, addresses);
        CollectionAssert.AreEqual(
            new[] { ("target.example", (int?)443, 1), ("relay.example", (int?)443, 1), ("relay.example", (int?)443, 1) },
            check.Given.ToArray());
    }

    private static IDnsResolver ResolverUnder(RecordingCheck check, ITcpDialer dialer) =>
        new ObliviousDohResolverHook(ObliviousDohEndpoints.Parse("https://relay.example/proxy", "https://target.example/dns-query"), new TlsClientOptions(Insecure: true), ExtensionConnectionOverrides.None) { Dialer = dialer }
            .ResolverOver(new LoopbackResolver(), new ResolverHookServices(CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => check]), EndpointProxySelection.Always(null)));

    // Refuses one host and records the host, the port and the number of certificates each check was given.
    private sealed class RecordingCheck(string? refusedHost) : ICertificateCheckHook
    {
        public ConcurrentQueue<(string Host, int? Port, int Certificates)> Given { get; } = new();

        public ExtensionOption Option { get; } = new("example-check", ExtensionOptionArgument.None, "Check the chain");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            Given.Enqueue((host, port, peerCertificates.Count));
            return ValueTask.FromResult(host == refusedHost ? "refused" : null);
        }
    }

    private sealed class LoopbackResolver : IDnsResolver
    {
        public ValueTask<IReadOnlyList<IPAddress>> ResolveAsync(string host, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<IPAddress>>([IPAddress.Loopback]);
    }

    /// <summary>Dials an in-memory HTTPS server that is both the target and the proxy, and counts the bytes of each request.</summary>
    private sealed class TlsHttpDialer(TestTarget target) : ITcpDialer
    {
        public List<Task<int>> Served { get; } = [];

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            Served.Add(Task.Run(() => ServeAsync(server), CancellationToken.None));
            IPEndPoint local = new(IPAddress.Loopback, 50000);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, local), local));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new AssertFailedException("No Unix socket is dialled.");

        // The client writes a request in one piece, so one read holds it.
        private async Task<int> ServeAsync(InMemoryDuplexStream transport)
        {
            await using SslStream tls = new(transport);
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_certificate });
                byte[] buffer = new byte[16384];
                int received = await tls.ReadAsync(buffer);
                if (received > 0)
                {
                    byte[] request = buffer[..received];
                    await tls.WriteAsync(request[0] == (byte)'G'
                        ? Http.FakeConnector.Ok(target.ConfigsBytes())
                        : Http.FakeConnector.Ok(target.Respond(Http.FakeConnector.BodyOf(request), TestTarget.AnswerTo)));
                    await tls.ShutdownAsync();
                }

                return received;
            }
            catch (Exception failure) when (failure is AuthenticationException or IOException)
            {
                return 0;
            }
        }
    }
}
