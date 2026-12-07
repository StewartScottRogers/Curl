using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using Curl.Tls;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// STD-330 of the fitness review of 2026-12-07 (BL-6484): with no <c>--tlsv1.x</c> minimum, curl
/// starts the range at TLS 1.2, or at the <c>--tls-max</c> ceiling when that is lower, never at
/// TLS 1.0. Measured 2026-12-07 against <c>openssl s_server -tls1</c> and <c>-tls1_1</c> with
/// <c>-cipher DEFAULT@SECLEVEL=0</c>: curl 8.23.0's Schannel build with <c>--tls-max 1.2</c>
/// refuses both servers, and with <c>--tls-max 1.1</c> the TLS 1.0 one, with exit 35 and
/// SEC_E_ALGORITHM_MISMATCH, while <c>--tls-max 1.1</c> reaches the TLS 1.1 server and
/// <c>--tlsv1.0 --tls-max 1.2</c> the TLS 1.0 one; curl 8.18.0's OpenSSL build with
/// <c>--ciphers DEFAULT@SECLEVEL=0</c> keeps the same floor and reports
/// <c>error:0A000102:SSL routines::unsupported protocol</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd330Tests
{
    private const bool SchannelBuild = true;

    private const bool OpenSslBuild = false;

    private const string SecurityLevelZero = "DEFAULT@SECLEVEL=0";

    private const string AlgorithmMismatchLine =
        "schannel: next InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    private const string UnsupportedProtocolLine = "TLS connect error: error:0A000102:SSL routines::unsupported protocol";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    [DataRow(TlsVersion.Tls12, SslProtocols.Tls12)]
    [DataRow(TlsVersion.Tls11, TlsVersionRange.Tls11)]
    [DataRow(TlsVersion.Tls10, TlsVersionRange.Tls10)]
    public void ToSslProtocols_WithNoMinimumUnderACeilingBelowTls13_OffersFromTheLowerOfTls12AndTheCeiling(TlsVersion ceiling, SslProtocols expected)
    {
        Diagnostics.Arrange("ceiling", ceiling);

        var offered = TlsVersionRange.ToSslProtocols(TlsVersion.SystemDefault, ceiling);

        Diagnostics.Act("offered", (int)offered);
        Diagnostics.Assert("offered", (int)expected, (int)offered);
        Assert.AreEqual(expected, offered);
    }

    [TestMethod]
    public void ToSslProtocols_WithATls10MinimumUnderATls12Ceiling_StillOffersTls10AndTls11()
    {
        var offered = TlsVersionRange.ToSslProtocols(TlsVersion.Tls10, TlsVersion.Tls12);

        Diagnostics.Act("offered", (int)offered);
        Assert.AreEqual(TlsVersionRange.Tls10 | TlsVersionRange.Tls11 | SslProtocols.Tls12, offered);
    }

    [TestMethod]
    [DataRow(TlsVersion.Tls13, TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls12, TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls11, TlsVersion.Tls11)]
    [DataRow(TlsVersion.Tls10, TlsVersion.Tls10)]
    public void DefaultMinimumUnder_GivesTheLowerOfTls12AndTheCeiling(TlsVersion ceiling, TlsVersion expected)
    {
        var minimum = TlsVersionRange.DefaultMinimumUnder(ceiling);

        Diagnostics.Act("minimum", minimum);
        Diagnostics.Assert("minimum", expected, minimum);
        Assert.AreEqual(expected, minimum);
    }

    [TestMethod]
    [DataRow(SchannelBuild, TlsVersion.Tls12, TlsProtocolVersion.Tls10, AlgorithmMismatchLine)]
    [DataRow(SchannelBuild, TlsVersion.Tls12, TlsProtocolVersion.Tls11, AlgorithmMismatchLine)]
    [DataRow(SchannelBuild, TlsVersion.Tls11, TlsProtocolVersion.Tls10, AlgorithmMismatchLine)]
    [DataRow(OpenSslBuild, TlsVersion.Tls12, TlsProtocolVersion.Tls10, UnsupportedProtocolLine)]
    [DataRow(OpenSslBuild, TlsVersion.Tls12, TlsProtocolVersion.Tls11, UnsupportedProtocolLine)]
    [DataRow(OpenSslBuild, TlsVersion.Tls11, TlsProtocolVersion.Tls10, UnsupportedProtocolLine)]
    public async Task HandBuiltAuthenticateAsClientAsync_WithNoMinimumAgainstAServerBelowTheDefaultFloor_FailsWithExit35(
        bool matchesSchannelBuild,
        TlsVersion ceiling,
        TlsProtocolVersion serverVersion,
        string expectedLine)
    {
        var options = new TlsClientOptions(Insecure: true, MaximumVersion: ceiling, Ciphers: matchesSchannelBuild ? null : SecurityLevelZero);
        Diagnostics.Arrange("build", matchesSchannelBuild ? "Schannel" : "OpenSSL");
        Diagnostics.Arrange("options", options);
        Diagnostics.Arrange("server TLS protocol", serverVersion);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        using var key = RSA.Create(2048);
        var testServer = new LegacyTlsTestServer(server, serverVersion, key, SelfSignedCertificate(key));
        var serverTask = Task.Run(async () =>
        {
            try
            {
                await testServer.HandshakeAsync();
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or AssertFailedException or EndOfStreamException)
            {
                // The client refuses the server's hello; whatever the server then reads is beside the point.
            }
        });

        var result = await Provider(options, matchesSchannelBuild).AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint), "localhost", CancellationToken.None);
        await client.DisposeAsync();
        await serverTask;

        Diagnostics.Act("exit code", result.ExitCode);
        Diagnostics.Assert("error message", expectedLine, result.ErrorMessage);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expectedLine, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(SchannelBuild, TlsVersion.Tls11, TlsProtocolVersion.Tls11)]
    [DataRow(SchannelBuild, TlsVersion.Tls10, TlsProtocolVersion.Tls10)]
    [DataRow(OpenSslBuild, TlsVersion.Tls11, TlsProtocolVersion.Tls11)]
    [DataRow(OpenSslBuild, TlsVersion.Tls10, TlsProtocolVersion.Tls10)]
    public async Task HandBuiltAuthenticateAsClientAsync_WithNoMinimumAgainstAServerAtTheLegacyCeiling_Connects(
        bool matchesSchannelBuild,
        TlsVersion ceiling,
        TlsProtocolVersion serverVersion)
    {
        var options = new TlsClientOptions(Insecure: true, MaximumVersion: ceiling, Ciphers: matchesSchannelBuild ? null : SecurityLevelZero);
        Diagnostics.Arrange("build", matchesSchannelBuild ? "Schannel" : "OpenSSL");
        Diagnostics.Arrange("options", options);
        Diagnostics.Arrange("server TLS protocol", serverVersion);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        using var key = RSA.Create(2048);
        var testServer = new LegacyTlsTestServer(server, serverVersion, key, SelfSignedCertificate(key));
        var serverTask = Task.Run(testServer.HandshakeAsync);

        var result = await Provider(options, matchesSchannelBuild).AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint), "localhost", CancellationToken.None);
        await serverTask;

        Diagnostics.Act("exit code", result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
    }

    private static HandBuiltTlsProvider Provider(TlsClientOptions options, bool matchesSchannelBuild) =>
        new(options, matchesSchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance);

    private static byte[] SelfSignedCertificate(RSA key)
    {
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.RawData;
    }
}
