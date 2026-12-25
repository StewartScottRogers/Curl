using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// <c>%{certs}</c> over <c>wss://</c>: curl 8.24.0 lists the server's certificates after a handshake it made,
/// whatever ends the transfer, and after one refused once made where the connect carries them (ADR-1713, BL-7101).
/// </summary>
[TestClass]
public sealed class WsPeerCertificatesTests
{
    private static readonly ReadOnlyMemory<byte>[] Certificates = [new byte[] { 0x30, 0x00 }];

    [TestMethod]
    public async Task ExecuteAsync_HandshakeCompleted_ReportsTheServersCertificates()
    {
        TransferResult result = await RunAsync(ConnectResult.Connected(new ScriptedConnection("HTTP/1.1 200 OK\r\nContent-Length: 0\r\n\r\n"u8.ToArray())).WithPeerCertificates(Certificates));

        CollectionAssert.AreEqual(Certificates, result.Report!.PeerCertificates.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_CertificateRefusedAfterTheHandshake_ReportsTheServersCertificates()
    {
        TransferResult result = await RunAsync(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "refused").WithPeerCertificates(Certificates));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        CollectionAssert.AreEqual(Certificates, result.Report!.PeerCertificates.ToArray());
    }

    private static ValueTask<TransferResult> RunAsync(ConnectResult connect) =>
        new WsProtocolHandler(new RecordingConnector(connect), new RecordingAuthenticator(), new FixedRandomSource()).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("wss://127.0.0.1:8883/t"), Output = new MemoryStream() });
}
