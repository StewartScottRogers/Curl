using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins STD-250 (BL-6210): a TLS 1.2 server that sends its intermediate certificate and requires a
/// client certificate, which the client has none to send, ends the handshake with an alert. The
/// certificate was judged when the client certificate was requested, from the trust anchors
/// alone, so the intermediate the server sent was missing and the run ended exit 60, where curl
/// ends it exit 35 with the alert. With the intermediate in the chain the certificate is
/// trusted and the handshake's failure stands.
/// A .NET server, on every platform, lets the client finish the handshake and refuses the missing
/// certificate only afterwards, so the handshake test's server refuses through
/// <see cref="ClientCertificateRefusingServerStream" />, which sends the handshake_failure alert
/// inside the handshake as an OpenSSL server does (BL-6268).
/// </summary>
[TestClass]
public sealed class ClientCertificateRequiredAlertTests
{
    private const string Host = "localhost";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_Tls12ServerRequiringAClientCertificateNoneIsSent_IsExit35NotAVerificationFailure(bool matchesSchannelBuild)
    {
        using var root = CreateAuthority("CN=STD250 Root", null);
        using var intermediate = CreateAuthority("CN=STD250 Intermediate", root);
        using var leaf = CreateLeaf(intermediate);
        var caFile = Path.Combine(Path.GetTempPath(), $"std250-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(caFile, root.ExportCertificatePem());
        try
        {
            var (client, server) = InMemoryDuplexStream.CreatePair();
            var refusingServer = new ClientCertificateRefusingServerStream(server);
            var serverTask = Task.Run(async () =>
            {
                await using var sslStream = new SslStream(refusingServer);
                await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificateContext = SslStreamCertificateContext.Create(leaf, [intermediate]),
                    ClientCertificateRequired = true,
                    EnabledSslProtocols = SslProtocols.Tls12,
                });
            });
            var provider = new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), matchesSchannelBuild);

            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), Host, CancellationToken.None);

            TestDiagnostics.For(TestContext).Act("result", $"{result.ExitCode} {result.ErrorMessage}");
            Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
            Assert.IsNull(result.Connection);
            Assert.IsTrue(refusingServer.AlertSent, "The server never reached the client's answer to its CertificateRequest.");
            await IgnoreFailureAsync(serverTask);
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    [TestMethod]
    public void JudgeCertificateOfClientCertificateRequest_IntermediateSentByTheServer_Accepts()
    {
        using var root = CreateAuthority("CN=STD250 Root", null);
        using var intermediate = CreateAuthority("CN=STD250 Intermediate", root);
        using var leaf = CreateLeaf(intermediate);
        var verification = new ServerCertificateVerification(new TlsClientOptions(), false, TimeProvider.System);
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        policy.CustomTrustStore.Add(root);

        var (peerCertificates, _, failure) = SslStreamTlsProvider.JudgeCertificateOfClientCertificateRequest(
            verification, leaf, policy, Host, [], null, [intermediate.RawData]);

        Assert.IsNull(failure);
        Assert.AreEqual(2, peerCertificates.Length);
        Assert.AreEqual(0, policy.ExtraStore.Count);
    }

    [TestMethod]
    public void JudgeCertificateOfClientCertificateRequest_IntermediateNotSent_StillFailsAsUntrusted()
    {
        using var root = CreateAuthority("CN=STD250 Root", null);
        using var intermediate = CreateAuthority("CN=STD250 Intermediate", root);
        using var leaf = CreateLeaf(intermediate);
        var verification = new ServerCertificateVerification(new TlsClientOptions(), false, TimeProvider.System);
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        policy.CustomTrustStore.Add(root);

        var (_, _, failure) = SslStreamTlsProvider.JudgeCertificateOfClientCertificateRequest(
            verification, leaf, policy, Host, [], null, []);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
    }

    private static async Task IgnoreFailureAsync(Task serverTask)
    {
        try
        {
            await serverTask;
        }
        catch (Exception exception) when (exception is AuthenticationException or IOException or InvalidOperationException)
        {
            // The server ends the handshake for want of a client certificate; that is the point.
        }
    }

    // Each call mints a new key, so the subject carries a unique suffix: the Windows chain engine
    // caches certificates by name, and a name reused with a new key from an earlier run makes
    // X509Chain.Build throw "An unknown chain building error occurred" (BL-6275).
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
        return X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), null);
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
        return X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), null);
    }
}
