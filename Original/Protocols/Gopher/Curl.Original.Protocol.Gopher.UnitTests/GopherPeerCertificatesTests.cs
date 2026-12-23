using Curl.Original.Protocol.Gopher.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Gopher;

/// <summary>
/// <c>%{certs}</c> over <c>gophers://</c>: curl 8.24.0 lists the server's certificates after a handshake it made,
/// whatever ends the transfer, and after one refused once made where the connect carries them (ADR-1713, BL-7101).
/// </summary>
[TestClass]
public sealed class GopherPeerCertificatesTests
{
    private static readonly ReadOnlyMemory<byte>[] Certificates = [new byte[] { 0x30, 0x00 }];

    [TestMethod]
    public async Task ExecuteAsync_HandshakeCompleted_ReportsTheServersCertificates()
    {
        TransferResult result = await RunAsync(ConnectResult.Connected(new ScriptedConnection()).WithPeerCertificates(Certificates));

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
        new GopherProtocolHandler(new FakeConnector(connect)).ExecuteAsync(new TransferContext { Url = CurlUrl.Parse("gophers://127.0.0.1:8883/t"), Output = new MemoryStream() });
}
