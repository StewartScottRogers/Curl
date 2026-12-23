using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins that <c>-k</c> never fetches the issuer a server's certificate names (BL-7213). Windows makes that request on
/// the handshake's own thread, about 15 seconds that neither <c>--connect-timeout</c> nor <c>-m</c> can end. The issuer's
/// URL names a loopback listener that accepts and never answers, so a fetch shows as a waiting connection.
/// </summary>
[TestClass]
public sealed class InsecureFetchesNoIssuerTests
{
    private const string Host = "localhost";

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_InsecureAndTheCertificateNamesItsIssuersUrl_ConnectsWithoutAFetch(bool matchesSchannelBuild)
    {
        using var issuerServer = new TcpListener(IPAddress.Loopback, 0);
        issuerServer.Start();
        using X509Certificate2 certificate = CreateLeafNamingItsIssuerAt(((IPEndPoint)issuerServer.LocalEndpoint).Port);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild);
        await using var serverStream = new SslStream(server, leaveInnerStreamOpen: true);
        Task serving = serverStream.AuthenticateAsServerAsync(
            new SslServerAuthenticationOptions { ServerCertificateContext = SslStreamCertificateContext.Create(certificate, additionalCertificates: null, offline: true) });

        ConnectResult result = await provider.AuthenticateAsClientAsync(
            new StreamConnection(client, new IPEndPoint(IPAddress.Loopback, 443)), Host, CancellationToken.None);
        await serving;

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsFalse(issuerServer.Pending());
        await result.Connection!.DisposeAsync();
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void VerifyChain_InsecureAndTheCertificateNamesItsIssuersUrl_AcceptsItWithoutAFetch(bool matchesSchannelBuild)
    {
        using var issuerServer = new TcpListener(IPAddress.Loopback, 0);
        issuerServer.Start();
        using X509Certificate2 certificate = CreateLeafNamingItsIssuerAt(((IPEndPoint)issuerServer.LocalEndpoint).Port);
        var verification = new ServerCertificateVerification(new TlsClientOptions(Insecure: true), matchesSchannelBuild, TimeProvider.System);

        ServerCertificateChainVerdict verdict = verification.VerifyChain([certificate.RawData], Host);

        Assert.AreEqual(ServerCertificateChainVerdict.Accepted, verdict);
        Assert.IsFalse(issuerServer.Pending());
    }

    // The issuer's name and the URL's path are new each time, because Windows remembers a fetch that failed.
    private static X509Certificate2 CreateLeafNamingItsIssuerAt(int port)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        using var issuerKey = RSA.Create(2048);
        var issuerRequest = new CertificateRequest($"CN=Unsent Issuer {Guid.NewGuid():N}", issuerKey, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        issuerRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        using X509Certificate2 issuer = issuerRequest.CreateSelfSigned(now.AddDays(-2), now.AddDays(30));

        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={Host}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(null, [$"http://127.0.0.1:{port}/{Guid.NewGuid():N}.cer"]));
        using X509Certificate2 signed = request.Create(issuer, now.AddDays(-1), now.AddDays(10), RandomNumberGenerator.GetBytes(8));
        using X509Certificate2 withKey = signed.CopyWithPrivateKey(key);
        return Curl.Testing.TestServerCertificateKeys.Persist(withKey);
    }
}
