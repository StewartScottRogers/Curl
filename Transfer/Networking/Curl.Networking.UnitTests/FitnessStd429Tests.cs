using System.Net;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-429 (BL-6622): with <c>--ftp-ssl-ccc</c> under <c>-k</c> on a Schannel-matching build, the transport reads
/// ahead (STD-253), and the read it had posted when TLS ended took the server's plain-text reply to <c>PWD</c>,
/// so the control channel never saw it and the transfer timed out. The connection <c>ClearTlsAsync</c> returns
/// serves the read-ahead's bytes first.
/// </summary>
[TestClass]
public sealed class FitnessStd429Tests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 21);

    [TestMethod]
    public async Task ClearTlsAsync_ReadAheadTookThePlainTextReply_ReadsTheReplyFromThePlainTextConnection()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var serverCertificate = Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var tls = new SslStream(server, leaveInnerStreamOpen: true);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
            });
            await tls.ShutdownAsync();
            var received = new byte[5];
            var total = 0;
            while (total < received.Length)
            {
                total += await server.ReadAsync(received.AsMemory(total));
            }

            await server.WriteAsync("257\r\n"u8.ToArray());
        });
        var plain = new StreamConnection(client, ServerEndPoint);
        var transport = new ConnectionStream(plain);
        transport.StartReadAhead();
        var tlsClient = new SslStream(transport, leaveInnerStreamOpen: true);
        await tlsClient.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "localhost",
            RemoteCertificateValidationCallback = (_, _, _, _) => true,
            EnabledSslProtocols = SslProtocols.Tls12,
        });
        await using var connection = new SslStreamConnection(tlsClient, transport, plain, null, "missing close_notify", matchesOpenSslBuild: true);

        var cleared = await connection.ClearTlsAsync(sendCloseNotifyFirst: false, CancellationToken.None);
        Assert.IsNotNull(cleared);
        Assert.IsInstanceOfType<ReadAheadServedConnection>(cleared);
        await cleared.WriteAsync("PWD\r\n"u8.ToArray(), CancellationToken.None);
        var reply = new byte[5];
        var total = 0;
        while (total < reply.Length)
        {
            total += await cleared.ReadAsync(reply.AsMemory(total), new CancellationTokenSource(TimeSpan.FromSeconds(20)).Token);
        }

        Assert.AreEqual("257\r\n", Encoding.ASCII.GetString(reply));
        await serverTask;
    }

    [TestMethod]
    public async Task ReadAheadServedConnection_EveryMemberButReadAndDispose_GoesToThePlainTextConnection()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        IConnection inner = new StreamConnection(client, ServerEndPoint);
        var served = new ReadAheadServedConnection(inner, new ConnectionStream(inner));

        Assert.AreEqual(inner.IsSecure, served.IsSecure);
        Assert.AreEqual(inner.RemoteEndPoint, served.RemoteEndPoint);
        Assert.AreEqual(inner.LocalEndPoint, served.LocalEndPoint);
        Assert.AreEqual(inner.SocketHandle, served.SocketHandle);
        Assert.AreEqual(inner.Session, served.Session);
        Assert.AreEqual(inner.IsSharedWithAnotherTransfer, served.IsSharedWithAnotherTransfer);
        Assert.AreEqual(inner.HasPeerClosed, served.HasPeerClosed);
        Assert.AreEqual(inner.HasInputPending, served.HasInputPending);
        Assert.AreEqual(inner.TryHoldSession(new FakeSession()), served.TryHoldSession(new FakeSession()));
        served.MarkReusable();
        await served.WriteAsync("a"u8.ToArray(), CancellationToken.None);
        await served.FlushAsync(CancellationToken.None);
        var seen = new byte[1];
        await server.ReadExactlyAsync(seen);
        Assert.AreEqual((byte)'a', seen[0]);
        await served.ShutDownSendingAsync(CancellationToken.None);
        await served.DisposeAsync();
    }

    private sealed class FakeSession : IConnectionSession
    {
        public ValueTask ShutDownAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
