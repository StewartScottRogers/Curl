using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Testing;

namespace Curl.Console;

/// <summary>
/// Pins that the runner <c>curl.exe</c> uses puts a real TLS connection to an extension's certificate check, both one of
/// its own and one a transfer hook opens through the connector it is lent, and limits session resumption while the check
/// is active (BL-7069, ADR-1690): <c>--mldsa-verify</c> refuses a loopback server's RSA certificate with exit 60 before
/// a byte of the request is sent.
/// </summary>
[TestClass]
public sealed class CurlCertificateCheckIntegrationTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [TestCategory("Integration")]
    [DataRow("https", null)]
    [DataRow("wss", "h2")]
    public async Task RunAsync_UnderACertificateCheck_RefusesTheServersChainAndSendsNoRequest(string scheme, string? extendedConnect)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using X509Certificate2 created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using X509Certificate2 certificate = TestServerCertificateKeys.Persist(created);
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        Task<int> served = ServeOneAsync(listener, certificate);
        string[] extended = extendedConnect is null ? [] : ["--ws-extended-connect", extendedConnect];
        using MemoryStream standardOutput = new();
        using MemoryStream standardError = new();
        using MemoryStream standardInput = new();

        int exitCode = await CurlComposition
            .CreateRunner(standardOutput, standardError, standardInput, standardOutputIsTerminal: false)
            .RunAsync(["-q", "-sS", "-k", "-m", "30", "--log-level", "info", "--mldsa-verify", .. extended, $"{scheme}://127.0.0.1:{port}/"]);

        string error = Encoding.UTF8.GetString(standardError.ToArray());
        Diagnostics.Act("exit code, stderr", $"{exitCode}, {error}");
        Assert.AreEqual(60, exitCode, error);
        StringAssert.Contains(error, "curl: (60) --mldsa-verify: the server's certificate is not signed with ML-DSA (RFC 9881)");
        StringAssert.Contains(error, "a certificate check lets no session but an FTP control connection's be resumed");
        Assert.AreEqual(0, await served, "no request reached the refused server");
    }

    // Handshakes with one client and gives the number of bytes it then sent before closing.
    private static async Task<int> ServeOneAsync(TcpListener listener, X509Certificate2 certificate)
    {
        using TcpClient accepted = await listener.AcceptTcpClientAsync();
        await using SslStream tls = new(accepted.GetStream());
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
            // The refused connection was reset rather than closed.
            return 0;
        }
    }
}
