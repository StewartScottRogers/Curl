using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the runner <c>curl.exe</c> uses puts each TLS resolver's own connection to the certificate checks (BL-7088,
/// ADR-1703): <c>--mldsa-verify</c> refuses a loopback resolver's ECDSA certificate, so no query is sent, the lookup
/// fails with exit 6, and the message names the option.
/// </summary>
[TestClass]
public sealed class CurlResolverCertificateCheckIntegrationTests
{
    private const string Refusal = "(DNS resolver refused: --mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881))";

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [TestCategory("Integration")]
    [Timeout(60_000, CooperativeCancellation = true)]
    [DataRow("--doh-url https://127.0.0.1:{0}/dns-query", "http")]
    [DataRow("--doh-url https://127.0.0.1:{0}/dns-query", "tftp")]
    [DataRow("--dns-over-tls 127.0.0.1:{0}", "http")]
    [DataRow("--dns-over-tls 127.0.0.1:{0}", "tftp")]
    [DataRow("--odoh-proxy https://127.0.0.1:{0}/proxy --odoh-target https://127.0.0.1:{0}/dns-query", "http")]
    public async Task RunAsync_ACheckRefusesTheResolversServer_SendsItNoQueryAndNamesTheOption(string resolverArguments, string scheme)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using X509Certificate2 created = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using X509Certificate2 certificate = TestServerCertificateKeys.Persist(created);
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        List<Task<int>> served = [];
        Task accepting = AcceptAllAsync(listener, certificate, served);
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();

        int exitCode = await CurlComposition
            .CreateRunner(standardOutput, standardError, standardInput, standardOutputIsTerminal: false)
            .RunAsync(["-q", "-sS", "-k", "--doh-insecure", "-m", "30", "--mldsa-verify", .. string.Format(System.Globalization.CultureInfo.InvariantCulture, resolverArguments, port).Split(' '), $"{scheme}://site.example/file"]);
        listener.Stop();
        await accepting;

        string error = Encoding.UTF8.GetString(standardError.ToArray());
        Diagnostics.Act("exit code, stderr", $"{exitCode}, {error}");
        Assert.AreEqual(6, exitCode, error);
        StringAssert.Contains(error, Refusal);
        Assert.IsNotEmpty(served);
        Assert.IsTrue((await Task.WhenAll(served)).All(received => received == 0), "no query reached the refused resolver");
    }

    private static async Task AcceptAllAsync(TcpListener listener, X509Certificate2 certificate, List<Task<int>> served)
    {
        try
        {
            while (true)
            {
                served.Add(ServeAsync(await listener.AcceptTcpClientAsync(), certificate));
            }
        }
        catch (Exception stopped) when (stopped is SocketException or ObjectDisposedException)
        {
            // The test stopped the listener.
        }
    }

    // Handshakes with one client and gives the number of bytes it then sent before closing.
    private static async Task<int> ServeAsync(TcpClient client, X509Certificate2 certificate)
    {
        using TcpClient accepted = client;
        await using SslStream tls = new(accepted.GetStream());
        try
        {
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate });
            return await tls.ReadAsync(new byte[256]);
        }
        catch (Exception closed) when (closed is IOException or AuthenticationException)
        {
            // The refused connection was reset rather than closed.
            return 0;
        }
    }
}
