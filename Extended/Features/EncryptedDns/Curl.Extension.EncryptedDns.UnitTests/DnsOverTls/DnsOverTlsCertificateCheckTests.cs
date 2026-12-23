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

namespace Curl.Extension.EncryptedDns.DnsOverTls;

/// <summary>
/// The option group's certificate checks judge the <c>--dns-over-tls</c> server (BL-7088, ADR-1703): a refused server is
/// sent no query and gives no address, and every connection makes a full handshake, so a check always sees the chain.
/// </summary>
[TestClass]
public sealed class DnsOverTlsCertificateCheckTests
{
    private static X509Certificate2 s_certificate = null!;

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 created = new CertificateRequest("CN=dot.example", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_certificate = Curl.Testing.TestServerCertificateKeys.Persist(created);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_certificate.Dispose();

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ResolveAsync_ACheckRefusesTheServer_SendsNoQueryAndFindsNothing()
    {
        DotServerDialer dialer = new();
        RecordingCheck check = new("no TLSA record matches");

        IReadOnlyList<IPAddress> addresses = await ResolverUnder(check, dialer).ResolveAsync("api.example.test", CancellationToken.None);

        Assert.IsEmpty(addresses);
        Assert.AreEqual(("dot.example", (int?)853, 1), check.Given.Single());
        Assert.AreEqual(0, await dialer.Served.Single());
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ResolveAsync_TwoLookupsTheCheckLetsStand_ResolveAndShowItTheChainEachTime()
    {
        RecordingCheck check = new(null);
        IDnsResolver resolver = ResolverUnder(check, new DotServerDialer());

        IReadOnlyList<IPAddress> first = await resolver.ResolveAsync("api.example.test", CancellationToken.None);
        IReadOnlyList<IPAddress> second = await resolver.ResolveAsync("www.example.test", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { IPAddress.Parse("192.0.2.1") }, first.ToArray());
        CollectionAssert.AreEqual(new[] { IPAddress.Parse("192.0.2.1") }, second.ToArray());
        CollectionAssert.AreEqual(new[] { ("dot.example", (int?)853, 1), ("dot.example", (int?)853, 1) }, check.Given.ToArray());
    }

    [TestMethod]
    [Timeout(30_000, CooperativeCancellation = true)]
    public async Task ConnectAsync_ACheckRefusesTheServerATransferLooksItsHostUpOn_NamesTheOption()
    {
        CertificateCheckHooks checks = Checks(new RecordingCheck("no TLSA record matches"));
        IDnsResolver resolver = Hook(new DotServerDialer()).ResolverOver(new FixedDnsResolver(IPAddress.Loopback), new ResolverHookServices(checks, EndpointProxySelection.Always(null)));
        IConnector transfers = checks.ConnectorOver(new TcpConnector(resolver, new DotServerDialer(), new SslStreamTlsProvider(new TlsClientOptions(), TimeProvider.System), TimeProvider.System));

        ConnectResult result = await transfers.ConnectAsync(new ConnectTarget("api.example.test", 80, UseTls: false), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntResolveHost, result.ExitCode);
        Assert.AreEqual("Could not resolve host: api.example.test (DNS resolver refused: --example-check: no TLSA record matches)", result.ErrorMessage);
    }

    private static IDnsResolver ResolverUnder(RecordingCheck check, ITcpDialer dialer) =>
        Hook(dialer).ResolverOver(new FixedDnsResolver(IPAddress.Loopback), new ResolverHookServices(Checks(check), EndpointProxySelection.Always(null)));

    private static DnsOverTlsResolverHook Hook(ITcpDialer dialer) =>
        new(new DnsOverTlsServer("dot.example"), new TlsClientOptions(Insecure: true)) { Dialer = dialer };

    private static CertificateCheckHooks Checks(RecordingCheck check) =>
        CertificateCheckHooks.ActivatedBy(ExtensionOptionValues.None, [_ => check]);

    // Records the host, the port and the number of certificates each check was given.
    private sealed class RecordingCheck(string? refusal) : ICertificateCheckHook
    {
        public ConcurrentQueue<(string Host, int? Port, int Certificates)> Given { get; } = new();

        public ExtensionOption Option { get; } = new("example-check", ExtensionOptionArgument.None, "Check the chain");

        public ValueTask<string?> RefusalOfAsync(IReadOnlyList<ReadOnlyMemory<byte>> peerCertificates, string host, int? port, CancellationToken cancellationToken)
        {
            Given.Enqueue((host, port, peerCertificates.Count));
            return ValueTask.FromResult(refusal);
        }
    }

    /// <summary>Dials an in-memory DNS-over-TLS server that answers each connection's queries and counts the bytes it was sent.</summary>
    private sealed class DotServerDialer : ITcpDialer
    {
        public List<Task<int>> Served { get; } = [];

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            Served.Add(Task.Run(() => AnswerAsync(server), CancellationToken.None));
            IPEndPoint local = new(IPAddress.Loopback, 50000);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, local), local));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new AssertFailedException("No Unix socket is dialled.");

        // Waits for a query, then answers AAAA with no address and A with 192.0.2.1.
        private static async Task<int> AnswerAsync(InMemoryDuplexStream transport)
        {
            await using SslStream tls = new(transport);
            try
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_certificate });
                int received = await tls.ReadAsync(new byte[1024]);
                if (received > 0)
                {
                    byte[] aaaa = [0x00, 0x02, 0x81, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00];
                    byte[] a = [0x00, 0x01, 0x81, 0x80, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00,
                        0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0x00, 0x3C, 0x00, 0x04, 192, 0, 2, 1];
                    await tls.WriteAsync((byte[])[0, (byte)aaaa.Length, .. aaaa, 0, (byte)a.Length, .. a]);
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
