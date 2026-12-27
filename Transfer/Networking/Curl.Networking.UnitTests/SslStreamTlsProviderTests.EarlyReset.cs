using System.Net;
using System.Net.Security;
using System.Net.Sockets;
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
    public async Task AuthenticateAsClientAsync_SchannelInsecureResetAtOnceAfterTheHandshake_TheFailedSendFindsTheFailedReceive()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var negotiated = new TaskCompletionSource<SslProtocols>(TaskCreationOptions.RunContinuationsAsynchronously);
        var serverTask = Task.Run(async () =>
        {
            await using var sslStream = new SslStream(server);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate });
            negotiated.SetResult(sslStream.SslProtocol);
        });
        var connection = new ResettableConnection(new StreamConnection(client, ServerEndPoint));
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild: true);

        var result = await provider.AuthenticateAsClientAsync(connection, CertificateHost, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        var readPosted = connection.HasPendingRead;
        connection.Reset();
        await Assert.ThrowsAsync<IOException>(async () => await result.Connection!.WriteAsync("GET"u8.ToArray(), CancellationToken.None));
        var failure = await Assert.ThrowsAsync<IOException>(async () => await result.Connection!.ReadAsync(new byte[1], CancellationToken.None));
        await result.Connection!.DisposeAsync();

        // Where the platform negotiates no TLS 1.3, curl's behaviour here does not arise and no read is posted.
        var expected = await negotiated.Task == SslProtocols.Tls13;
        Diagnostics.Assert("a read is posted before the caller asks for one", expected, readPosted);
        Assert.AreEqual(expected, readPosted);
        Diagnostics.Assert("the read after the failed send is the failed receive", expected, failure is MissingCloseNotifyException);
        Assert.AreEqual(expected, failure is MissingCloseNotifyException);
        if (expected)
        {
            Assert.AreEqual("Recv failure: Connection was reset", failure.Message);
        }
    }

    // A connection a test resets: from then on every read, a waiting one among them, and every write fails.
    private sealed class ResettableConnection(IConnection inner) : IConnection
    {
        private readonly TaskCompletionSource<int> _reset = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private Task<int>? _lastRead;

        public bool HasPendingRead => _lastRead is { IsCompleted: false };

        public bool IsSecure => inner.IsSecure;

        public EndPoint? RemoteEndPoint => inner.RemoteEndPoint;

        public void Reset() => _reset.SetException(ResetFailure());

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            _lastRead = ReadOrResetAsync(buffer, cancellationToken);
            return new ValueTask<int>(_lastRead);
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            _reset.Task.IsCompleted ? ValueTask.FromException(ResetFailure()) : inner.WriteAsync(buffer, cancellationToken);

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();

        private static IOException ResetFailure() => new("The connection was reset.", new SocketException((int)SocketError.ConnectionReset));

        private async Task<int> ReadOrResetAsync(Memory<byte> buffer, CancellationToken cancellationToken)
        {
            var read = inner.ReadAsync(buffer, cancellationToken).AsTask();
            return await await Task.WhenAny(_reset.Task, read).ConfigureAwait(false);
        }
    }
}
