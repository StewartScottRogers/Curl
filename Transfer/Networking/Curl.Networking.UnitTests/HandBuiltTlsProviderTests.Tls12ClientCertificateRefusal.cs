using System.Net.Security;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

public sealed partial class HandBuiltTlsProviderTests
{
    // The server refuses once the handshake is over, with whichever alert Windows picks; curl names it decrypt failure (BL-7630).
    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public async Task ReadAsync_Tls12ServerRefusingAfterAskingForACertificate_IsDecryptFailure()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
                ClientCertificateRequired = true,
                RemoteCertificateValidationCallback = (_, _, _, _) => false,
            });
        });
        var provider = Provider(Tls12Only(new TlsClientOptions(Insecure: true)), SchannelBuild);

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection!;
        await IgnoreFailureAsync(serverTask);
        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(async () => await connection.ReadAsync(new byte[8], CancellationToken.None));
        Assert.AreEqual(TlsFailureMessages.SchannelTls12RefusalReadFailure, failure.Message);
    }
}
