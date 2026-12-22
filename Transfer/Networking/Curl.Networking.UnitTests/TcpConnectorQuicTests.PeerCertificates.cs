using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>The QUIC connect reports the certificates the server sent, which an extension's certificate check judges (ADR-1682, EXT-229).</summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_WhenTheHandshakeCompletes_CarriesTheCertificatesTheServerSent()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("server certificate", "CN=localhost");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider()), Target(events));

        await using var connection = result.Connection!;
        using var sent = X509CertificateLoader.LoadCertificate(result.PeerCertificates[0].Span);
        Diagnostics.Assert("subject", "CN=localhost", sent.Subject);
        Assert.AreEqual("CN=localhost", sent.Subject);
    }
}
