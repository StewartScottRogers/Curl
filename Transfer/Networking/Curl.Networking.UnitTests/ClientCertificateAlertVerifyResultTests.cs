using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins <c>%{ssl_verify_result}</c> after a TLS 1.2 handshake the server ends with a
/// client-certificate alert (BL-6272). Measured in WSL Ubuntu with curl 8.18.0 (OpenSSL 3.5.5)
/// against <c>openssl s_server -tls1_2 -Verify 1 -cert_chain int1.pem</c> (root, intermediate,
/// leaf): the run ends exit 35 <c>alert handshake failure</c> and the result is <c>1</c>
/// (<c>X509_V_ERR_UNSPECIFIED</c>, what OpenSSL leaves when the handshake aborts) with
/// <c>--cacert</c> naming the root and under <c>-k</c>; curl 8.24.0 refuses a chain it cannot anchor
/// before the server's alert (STD-471, BL-6880). The server alerts inside the
/// handshake through <see cref="InMemoryTls12TestServer" />. The Schannel build
/// prints <c>0</c> whatever it found, so nothing is reported there.
/// </summary>
[TestClass]
public sealed class ClientCertificateAlertVerifyResultTests
{
    private const string Host = "localhost";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerEndsHandshakeWithAlert_ReportsVerifyResultOne(bool namesRootInCaFile, bool insecure)
    {
        var (result, events) = await HandshakeWithRefusingServerAsync(namesRootInCaFile, insecure, matchesSchannelBuild: false);

        TestDiagnostics.For(TestContext).Act("verify results", string.Join(", ", events.VerifyResults));
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
    }

    // curl 8.24.0's OpenSSL build refuses a chain it cannot anchor inside the handshake, before the server can end it
    // for want of a client certificate: exit 60 with verify result 20 (measured against openssl s_server -Verify 1,
    // TLS 1.2 and 1.3, --cacert naming an unrelated authority; STD-471, BL-6880).
    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)] // A known gap: on macOS Curl ends with exit 35 here (BL-7694).
    public async Task AuthenticateAsClientAsync_OpenSslBuildUnanchoredChainAndServerEndingHandshakeWithAlert_IsTheChainRefusalWithVerifyResult20()
    {
        var (result, events) = await HandshakeWithRefusingServerAsync(namesRootInCaFile: false, insecure: false, matchesSchannelBuild: false);

        TestDiagnostics.For(TestContext).Act("verify results", string.Join(", ", events.VerifyResults));
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual("SSL certificate problem: unable to get local issuer certificate", result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { (20L, false) }, events.VerifyResults);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_SchannelBuildServerEndsHandshakeWithAlert_ReportsNoVerifyResult(bool namesRootInCaFile)
    {
        var (result, events) = await HandshakeWithRefusingServerAsync(namesRootInCaFile, insecure: false, matchesSchannelBuild: true);

        TestDiagnostics.For(TestContext).Act("verify results", string.Join(", ", events.VerifyResults));
        Assert.AreEqual(0, events.VerifyResults.Count);
        Assert.IsNull(result.Connection);
    }

    private async Task<(ConnectResult Result, RecordingTransferEvents Events)> HandshakeWithRefusingServerAsync(
        bool namesRootInCaFile, bool insecure, bool matchesSchannelBuild)
    {
        using var root = CreateAuthority("CN=BL6272 Root", null);
        using var intermediate = CreateAuthority("CN=BL6272 Intermediate", root);
        using var leaf = CreateLeaf(intermediate);
        var caFile = Path.Combine(Path.GetTempPath(), $"bl6272-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(caFile, root.ExportCertificatePem());
        try
        {
            var (client, server) = InMemoryDuplexStream.CreatePair();
            // An SslStream server would add the intermediate to the certificate store of the user on Windows (BL-7521).
            var refusingServer = new InMemoryTls12TestServer(TestServerCredential.OfRsaCertificate(leaf))
            {
                IssuerCertificates = [intermediate.RawData],
                Group = Curl.Tls.TlsNamedGroup.Secp256r1,
            };
            var serverTask = Task.Run(() => refusingServer.RefuseForWantOfAClientCertificateAsync(server));
            var options = new TlsClientOptions(CaCertificateFile: namesRootInCaFile ? caFile : null, Insecure: insecure, SkipRevocationCheck: true);
            var provider = new SslStreamTlsProvider(options, matchesSchannelBuild);
            var events = new RecordingTransferEvents();

            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), Host, events, CancellationToken.None);

            await serverTask;
            return (result, events);
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    // Each call mints a new key, so the subject carries a unique suffix: the Windows chain engine
    // caches certificates by name (BL-6275).
    private static X509Certificate2 CreateAuthority(string subject, X509Certificate2? issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"{subject} {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        if (issuer is null)
        {
            return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
        }

        using var signed = request.Create(issuer, DateTimeOffset.UtcNow.AddMonths(-6), DateTimeOffset.UtcNow.AddMonths(6), [4]);
        using var withKey = signed.CopyWithPrivateKey(key);
        return Curl.Testing.TestServerCertificateKeys.Persist(withKey);
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        using var signed = request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), [5]);
        using var withKey = signed.CopyWithPrivateKey(key);
        return Curl.Testing.TestServerCertificateKeys.Persist(withKey);
    }
}
