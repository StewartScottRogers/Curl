using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Curl.Cli;
using Curl.Conformance;
using Curl.Engine;
using Curl.Extension.Abstractions.Connection;
using Curl.Extension.Abstractions.Resolution;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the Console's composition runs the certificate checks and limits session resumption while one is active
/// (BL-7069, ADR-1690). <c>--mldsa-verify</c> refuses every classic certificate, so a run that forgets the check does
/// not exit 60, and the diagnostic log names why the hand-built TLS client ran.
/// </summary>
[TestClass]
public sealed class CertificateCheckWiringTests
{
    private const string Refusal = "curl: (60) --mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)";

    private const string OnlyFtpControlSessionsReason = "a certificate check lets no session but an FTP control connection's be resumed";

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void CreateNetworkTransports_LimitsSessionResumptionOnlyUnderACheck(bool isCheckActive)
    {
        CommandLineOptions options = Parse([.. isCheckActive ? ["--mldsa-verify"] : Array.Empty<string>(), "https://127.0.0.1:47263/"]);

        CurlTransports transports = CurlComposition.CreateNetworkTransports(options, ResolverHooks.None, ConnectionHooks.None, new ConnectionCache(TimeProvider.System), new TlsSessionCache(TimeProvider.System), new LateBoundDiagnosticLog(), new DnsCache(), new TransferPerformer(TimeProvider.System, _ => string.Empty));

        Assert.AreEqual(isCheckActive, transports.TlsClientOptions.ResumesOnlyFtpControlSession);
        Assert.AreEqual(isCheckActive, transports.ProxyTlsClientOptions.ResumesOnlyFtpControlSession);
    }

    [TestMethod]
    [DataRow("https://localhost:18443/", null)]
    [DataRow("wss://localhost:18443/", "h2")]
    public async Task RunAsync_DialingRunnerUnderACheck_RefusesTheChainAndLimitsSessionResumption(string url, string? extendedConnect)
    {
        using X509Certificate2 certificate = TestCertificate();
        TlsServingDialer dialer = new(certificate);
        MemoryStream standardError = new();
        string[] extended = extendedConnect is null ? [] : ["--ws-extended-connect", extendedConnect];

        int exitCode = await CurlComposition
            .CreateRunner(new MemoryStream(), standardError, new MemoryStream(), dialer, new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(["-sS", "-k", "--log-level", "info", "--mldsa-verify", .. extended, url]);

        string error = Encoding.UTF8.GetString(standardError.ToArray());
        Assert.AreEqual(60, exitCode, error);
        StringAssert.Contains(error, Refusal);
        StringAssert.Contains(error, OnlyFtpControlSessionsReason);
        Assert.AreEqual(0, await dialer.BytesReceivedAsync(), "no request reached the refused server");
    }

    [TestMethod]
    public async Task RunAsync_DialingRunnerWithADohUrlUnderACheck_RefusesTheDohServerAndNamesTheOption()
    {
        using X509Certificate2 certificate = TestCertificate();
        TlsServingDialer dialer = new(certificate);
        MemoryStream standardError = new();

        int exitCode = await CurlComposition
            .CreateRunner(new MemoryStream(), standardError, new MemoryStream(), dialer, new LoopbackDnsResolver(), new RecordingDatagramConnector(CurlExitCode.CouldntConnect, "unused"))
            .RunAsync(["-sS", "--doh-insecure", "--mldsa-verify", "--doh-url", "https://doh.example/dns-query", "http://site.example/file"]);

        string error = Encoding.UTF8.GetString(standardError.ToArray());
        Assert.AreEqual(6, exitCode, error);
        StringAssert.Contains(error, "(DNS resolver refused: --mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881))");
        Assert.AreEqual(0, await dialer.BytesReceivedAsync(), "no query reached the refused DoH server");
    }

    private static CommandLineOptions Parse(string[] arguments) =>
        CommandLineParser.Parse(arguments, _ => true, new EmptyPasswordPrompt(), DiskDataFileReader.ForProcess, new DefaultConfigFileSearch(_ => null, isWindows: false, null, null), isWindows: false, _ => null, false, false, false, [new CommandLineExtensionOption("mldsa-verify", TakesValue: false)]).Options!;

    private static X509Certificate2 TestCertificate()
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return TestServerCertificateKeys.Persist(created);
    }

    /// <summary>Dials an in-memory TLS server that offers h2 and HTTP/1.1 and counts what it is sent after the handshake.</summary>
    private sealed class TlsServingDialer(X509Certificate2 certificate) : ITcpDialer
    {
        private Task<int> served = Task.FromResult(-1);

        public Task<int> BytesReceivedAsync() => served;

        public ValueTask<DialedTcpConnection> DialAsync(IPEndPoint endPoint, CancellationToken cancellationToken)
        {
            (InMemoryDuplexStream client, InMemoryDuplexStream server) = InMemoryDuplexStream.CreatePair();
            served = Task.Run(() => ServeAsync(server), CancellationToken.None);
            IPEndPoint localEndPoint = new(IPAddress.Loopback, 50000);
            return ValueTask.FromResult(new DialedTcpConnection(new StreamConnection(client, endPoint, localEndPoint), localEndPoint));
        }

        public ValueTask<DialedTcpConnection> DialFromAsync(IPEndPoint endPoint, IPEndPoint localEndPoint, int localPortCount, CancellationToken cancellationToken) =>
            DialAsync(endPoint, cancellationToken);

        public ValueTask<IConnection> DialUnixSocketAsync(UnixSocketAddress address, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("No Unix socket is dialled.");

        private async Task<int> ServeAsync(InMemoryDuplexStream transport)
        {
            await using SslStream tls = new(transport);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = certificate,
                ApplicationProtocols = [SslApplicationProtocol.Http2, SslApplicationProtocol.Http11],
            });
            try
            {
                return await tls.ReadAsync(new byte[256]);
            }
            catch (IOException)
            {
                // The refused connection was closed without a close_notify.
                return 0;
            }
        }
    }
}
