using System.Net.Security;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// STD-409 (BL-6639): a Schannel-build handshake refused for its host name alone, the --cacert
// chain being fine, tells -v to print the "did not match" lines before the failure text.
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelWithACacertAnchoringTheCertificateForAnotherHost_FlagsTheHostNameMismatchOnTheFailedHandshake()
    {
        using var root = CreateRootAuthority();
        using var leaf = CreateServerLeaf(root, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var caFile = WriteCaFile("root-for-name-mismatch.pem", root.ExportCertificatePem());
        var provider = new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caFile, SkipRevocationCheck: true), SchannelBuild);
        var events = new RecordingTransferEvents();
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = leaf });
            _ = await sslStream.ReadAtLeastAsync(new byte[1], 1, throwOnEndOfStream: false);
        });

        var result = await provider.AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint), "wrong.example", events, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode, result.ErrorMessage);
        var handshake = Assert.ContainsSingle(events.Handshakes);
        Assert.IsTrue(handshake.Failed);
        Assert.IsTrue(handshake.HostNameMismatched);
        await IgnoreFailureAsync(serverTask);
    }
}
