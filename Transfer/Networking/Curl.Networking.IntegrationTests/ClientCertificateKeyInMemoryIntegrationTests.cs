using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// The platform's TLS presents the client certificate of a PKCS#12 file to a server that asks for one over a real socket. On
/// Windows its private key is in memory alone, which the Windows the test runs on has to accept (BL-7586, ADR-2034).
/// </summary>
[TestClass]
public sealed class ClientCertificateKeyInMemoryIntegrationTests
{
    [TestMethod]
    [TestCategory("Integration")]
    [DataRow("RSA", SslProtocols.Tls12)]
    [DataRow("EC", SslProtocols.Tls12)]
    [DataRow("RSA", SslProtocols.Tls13)]
    [DataRow("EC", SslProtocols.Tls13)]
    public async Task AuthenticateAsClientAsync_ServerAsksForACertificate_ReceivesTheOneOfThePkcs12File(string algorithm, SslProtocols version)
    {
        var (pkcs12, thumbprint) = ClientCertificateHandshake.ClientPkcs12(algorithm);
        var path = Path.Combine(Path.GetTempPath(), $"curl-client-{Guid.NewGuid():N}.p12");
        await File.WriteAllBytesAsync(path, pkcs12);
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using var client = new TcpClient(AddressFamily.InterNetwork);
            await client.ConnectAsync((IPEndPoint)listener.LocalEndpoint, CancellationToken.None);
            using var accepted = await listener.AcceptTcpClientAsync();

            var result = await ClientCertificateHandshake.RunAsync(
                new TlsClientOptions(ClientCertificate: path, CertificateType: "P12", Passphrase: ClientCertificateHandshake.Passphrase),
                version,
                client.GetStream(),
                accepted.GetStream());

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            Assert.AreEqual(thumbprint, result.ReceivedThumbprint);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
