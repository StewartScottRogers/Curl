using System.Net.Security;
using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// curl's Schannel build under <c>-k</c> is already reading when a server resets the connection at once
/// after a TLS 1.3 handshake, so it ends with the failed receive, exit 56, and not the failed send,
/// whether or not the server asked for a client certificate (BL-7416; measured, curl 8.24.0).
/// </summary>
public sealed partial class SslStreamTlsProviderTests
{
    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelInsecureAndNoCertificateRequested_LeavesAReadPostedAfterATls13Handshake()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var negotiated = new TaskCompletionSource<SslProtocols>();
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate });
            negotiated.SetResult(sslStream.SslProtocol);
        });
        var connection = new PendingReadConnection(new StreamConnection(client, ServerEndPoint));
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true);

        var result = await provider.AuthenticateAsClientAsync(connection, CertificateHost, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        var readPosted = connection.HasPendingRead;
        await result.Connection!.DisposeAsync();

        // Where the platform negotiates no TLS 1.3, curl's behaviour here does not arise and no read is posted.
        var expected = await negotiated.Task == SslProtocols.Tls13;
        Diagnostics.Assert("a read is posted before the caller asks for one", expected, readPosted);
        Assert.AreEqual(expected, readPosted);
    }

    // Says whether a read of the connection under the TLS is waiting for bytes.
    private sealed class PendingReadConnection(IConnection inner) : IConnection
    {
        private Task<int>? _lastRead;

        public bool HasPendingRead => _lastRead is { IsCompleted: false };

        public bool IsSecure => inner.IsSecure;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            _lastRead = inner.ReadAsync(buffer, cancellationToken).AsTask();
            return new ValueTask<int>(_lastRead);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
