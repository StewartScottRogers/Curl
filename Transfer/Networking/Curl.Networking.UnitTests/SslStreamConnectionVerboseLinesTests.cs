using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;
using CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// Pins the <c>-v</c> lines a failed read of <see cref="SslStreamConnection" /> carries: curl 8.24.0's Schannel build
/// writes <c>schannel: server closed abruptly (missing close_notify)</c> for an end without <c>close_notify</c> and
/// <c>schannel: recv returned error 56</c> after a reset, over HTTP/1.1 (measured, BL-7597).
/// </summary>
[TestClass]
public sealed class SslStreamConnectionVerboseLinesTests
{
    private const string CertificateHost = "localhost";

    private static X509Certificate2 s_serverCertificate = null!;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={CertificateHost}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_serverCertificate = Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_serverCertificate.Dispose();

    [TestMethod]
    [DataRow(true, "schannel: server closed abruptly (missing close_notify)", DisplayName = "Schannel build")]
    [DataRow(false, "", DisplayName = "OpenSSL build")]
    public async Task ReadAsync_EndedWithoutCloseNotify_CarriesTheSchannelBuildsLine(bool matchesSchannelBuild, string expected)
    {
        var (connection, _, server) = await ConnectAsync(matchesSchannelBuild);
        await server.DisposeAsync();

        var failure = await Assert.ThrowsExactlyAsync<MissingCloseNotifyException>(
            async () => await connection.ReadAsync(new byte[16], CancellationToken.None));

        AssertLines(expected, failure);
        await connection.DisposeAsync();
    }

    [TestMethod]
    public async Task ReadAsync_ResetInTheSchannelBuild_CarriesItsLineAndKeepsTheSocketError()
    {
        var (connection, client, _) = await ConnectAsync(matchesSchannelBuild: true);
        client.IsReset = true;

        var failure = await Assert.ThrowsAsync<IOException>(
            async () => await connection.ReadAsync(new byte[16], CancellationToken.None));

        AssertLines("schannel: recv returned error 56", (IReceiveFailureVerboseLines)failure);
        Assert.AreEqual(
            CurlSocketErrorText.ReceiveFailure(new IOException("reset", new SocketException((int)SocketError.ConnectionReset)), isWindows: true),
            CurlSocketErrorText.ReceiveFailure(failure, isWindows: true));
        await connection.DisposeAsync();
    }

    [TestMethod]
    public async Task ReadAsync_ResetInTheOpenSslBuild_EscapesAsItIs()
    {
        var (connection, client, _) = await ConnectAsync(matchesSchannelBuild: false);
        client.IsReset = true;

        var failure = await Assert.ThrowsAsync<IOException>(
            async () => await connection.ReadAsync(new byte[16], CancellationToken.None));

        Diagnostics.Assert("carries lines", false, failure is IReceiveFailureVerboseLines);
        Assert.IsNotInstanceOfType<IReceiveFailureVerboseLines>(failure);
        await connection.DisposeAsync();
    }

    private void AssertLines(string expected, IReceiveFailureVerboseLines failure)
    {
        string actual = string.Join('\n', failure.VerboseLines);
        Diagnostics.Assert("lines", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    private static async Task<(IConnection Connection, ResettableStream Client, InMemoryDuplexStream Server)> ConnectAsync(bool matchesSchannelBuild)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var sslStream = new SslStream(server, leaveInnerStreamOpen: true);
            await sslStream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = s_serverCertificate,
                EnabledSslProtocols = SslProtocols.Tls12,
            });
        });
        var resettable = new ResettableStream(client);
        var provider = new SslStreamTlsProvider(new TlsClientOptions(Insecure: true), matchesSchannelBuild);
        var result = await provider.AuthenticateAsClientAsync(
            new StreamConnection(resettable, new IPEndPoint(IPAddress.Loopback, 443)), CertificateHost, CancellationToken.None);
        await serverTask;
        return (result.Connection!, resettable, server);
    }

    // The client's end of the pipe, whose reads fail as a reset socket's do once IsReset is set.
    private sealed class ResettableStream(Stream inner) : Stream
    {
        public bool IsReset { get; set; }

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            IsReset
                ? throw new IOException("reset", new SocketException((int)SocketError.ConnectionReset))
                : inner.ReadAsync(buffer, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            inner.WriteAsync(buffer, cancellationToken);

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
