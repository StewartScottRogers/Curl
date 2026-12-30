using System.Net;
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

    // A read is left waiting on the socket, so a response sent just before a reset is not discarded unread (BL-7638).
    [TestMethod]
    [DataRow(true, 1, DisplayName = "certificate asked for: reading ahead")]
    [DataRow(false, 0, DisplayName = "no certificate asked for: not reading")]
    public async Task AuthenticateAsClientAsync_Tls12UnderInsecure_ReadsAheadOnceACertificateWasAskedFor(bool asksForCertificate, int readsWaiting)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
                ClientCertificateRequired = asksForCertificate,
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
            });
            return sslStream;
        });
        var provider = Provider(Tls12Only(new TlsClientOptions(Insecure: true)), SchannelBuild);
        var plaintext = new WaitingReadCountingConnection(new StreamConnection(client, ServerEndPoint));

        var result = await provider.AuthenticateAsClientAsync(plaintext, CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await using var connection = result.Connection!;
        await using var serverStream = await serverTask;
        Assert.AreEqual(readsWaiting, plaintext.ReadsWaiting);
    }

    private sealed class WaitingReadCountingConnection(IConnection inner) : IConnection
    {
        private int _readsWaiting;

        public int ReadsWaiting => Volatile.Read(ref _readsWaiting);

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

        public async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _readsWaiting);
            var read = await inner.ReadAsync(buffer, cancellationToken);
            Interlocked.Decrement(ref _readsWaiting);
            return read;
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
