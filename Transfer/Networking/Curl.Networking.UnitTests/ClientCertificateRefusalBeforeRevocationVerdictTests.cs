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
/// Pins STD-250 (BL-6385): in the Schannel build with <c>--cacert</c>, curl validates the server
/// certificate after the handshake, so a TLS 1.2 server that requires a client certificate and
/// ends the handshake with an alert gives exit 35 with the revocation check on (the default) and
/// whatever the certificate's chain, not the early verdict's exit 60. A server that accepts the
/// client certificate still has its unknown revocation status refused, exit 60.
/// </summary>
[TestClass]
public sealed class ClientCertificateRefusalBeforeRevocationVerdictTests
{
    private const string Host = "localhost";

    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithCacertRevocationCheckOnServerRefusesMissingClientCertificate_IsExit35()
    {
        using var root = CreateRoot();
        using var leaf = CreateLeaf(root);
        var caFile = await WriteAsync(root.ExportCertificatePem());
        try
        {
            var (result, alertSent) = await HandshakeRefusedForWantOfAClientCertificateAsync(
                leaf, new TlsClientOptions(CaCertificateFile: caFile));

            TestDiagnostics.For(TestContext).Act("result", $"{result.ExitCode} {result.ErrorMessage}");
            Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
            Assert.IsTrue(alertSent, "The server never reached the client's answer to its CertificateRequest.");
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithCacertThatDoesNotAnchorTheServerCertificateServerRefusesMissingClientCertificate_IsExit35()
    {
        using var root = CreateRoot();
        using var otherRoot = CreateRoot();
        using var leaf = CreateLeaf(root);
        var caFile = await WriteAsync(otherRoot.ExportCertificatePem());
        try
        {
            var (result, _) = await HandshakeRefusedForWantOfAClientCertificateAsync(
                leaf, new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true));

            Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task AuthenticateAsClientAsync_SchannelWithCacertServerAcceptsTheClientCertificateRevocationStatusUnknown_StillIsExit60()
    {
        using var root = CreateRoot();
        using var leaf = CreateLeaf(root);
        var caFile = await WriteAsync(root.ExportCertificatePem());
        var clientFile = WritePfx(CreateClientCertificatePfx(root));
        try
        {
            var (client, server) = InMemoryDuplexStream.CreatePair();
            var serverTask = Task.Run(async () =>
            {
                await using var sslStream = new SslStream(server);
                await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                {
                    ServerCertificateContext = SslStreamCertificateContext.Create(leaf, []),
                    ClientCertificateRequired = true,
                    RemoteCertificateValidationCallback = (_, _, _, _) => true,
                    EnabledSslProtocols = SslProtocols.Tls12,
                });
            });
            var provider = new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, ClientCertificate: clientFile), matchesSchannelBuild: true);

            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), Host, CancellationToken.None);

            Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
            Assert.AreEqual(TlsFailureMessages.SchannelRevocationStatusUnknown, result.ErrorMessage);
            await IgnoreFailureAsync(serverTask);
        }
        finally
        {
            File.Delete(caFile);
            File.Delete(clientFile);
        }
    }

    private static async Task<(ConnectResult Result, bool AlertSent)> HandshakeRefusedForWantOfAClientCertificateAsync(
        X509Certificate2 leaf,
        TlsClientOptions options)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var refusingServer = new ClientCertificateRefusingServerStream(server);
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(refusingServer);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificateContext = SslStreamCertificateContext.Create(leaf, []),
                ClientCertificateRequired = true,
                EnabledSslProtocols = SslProtocols.Tls12,
            });
        });
        var provider = new SslStreamTlsProvider(options, matchesSchannelBuild: true);

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), Host, CancellationToken.None);

        await IgnoreFailureAsync(serverTask);
        return (result, refusingServer.AlertSent);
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

    private static string WritePfx(byte[] pfx)
    {
        var path = Path.Combine(Path.GetTempPath(), $"std250-{Guid.NewGuid():N}.pfx");
        File.WriteAllBytes(path, pfx);
        return path;
    }

    private static async Task<string> WriteAsync(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"std250-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(path, content);
        return path;
    }

    private static byte[] CreateClientCertificatePfx(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=std250 client {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.2")], critical: false));
        using var signed = request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid().ToByteArray());
        using var withKey = signed.CopyWithPrivateKey(key);
        return withKey.Export(X509ContentType.Pfx);
    }

    // A unique subject per call: the Windows chain engine caches certificates by name (BL-6275).
    private static X509Certificate2 CreateRoot()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN=STD250 Revocation Root {Guid.NewGuid():N}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddYears(-1), DateTimeOffset.UtcNow.AddYears(1));
    }

    private static X509Certificate2 CreateLeaf(X509Certificate2 issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1"), new Oid("1.3.6.1.5.5.7.3.2")], critical: false));
        using var signed = request.Create(issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid().ToByteArray());
        using var withKey = signed.CopyWithPrivateKey(key);
        return TestServerCertificateKeys.Persist(withKey);
    }
}
