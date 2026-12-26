using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Whether a connection of <see cref="SslStreamTlsProvider" /> says the server asked for a client
/// certificate (BL-7389). .NET calls its certificate selection callback before the handshake too,
/// which is not such a request; the Schannel build words a reset as an aborted receive, and under
/// <c>-k</c> reads ahead, only after a real one.
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public async Task ServerRequestedClientCertificate_AfterTheHandshake_IsWhetherTheServerAsked(bool asks, bool withCert)
    {
        var options = new TlsClientOptions(Insecure: true);
        if (withCert)
        {
            var file = WriteCertificateFile("client.p12", s_clientCertificate.Export(X509ContentType.Pkcs12));
            options = ClientCertificate(Escaped(file)) with { CertificateType = "P12" };
        }

        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                ClientCertificateRequired = asks,
                RemoteCertificateValidationCallback = static (_, _, _, _) => true,
            });
        });
        var provider = new SslStreamTlsProvider(options, matchesSchannelBuild: true);

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        var requested = ((SslStreamConnection)result.Connection!).ServerRequestedClientCertificate();
        await result.Connection!.DisposeAsync();

        Diagnostics.Assert("server asked for a client certificate", asks, requested);
        Assert.AreEqual(asks, requested);
    }
}
