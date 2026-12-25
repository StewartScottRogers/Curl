using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-530: a server's data record followed in the same delivery by a corrupted one was lost, because
/// <see cref="SslStream" /> decrypts every whole record it holds in one read and drops what it has when one
/// fails. curl writes the data and then exits 56, so the read returns the data and the next one fails (ADR-1719).
/// </summary>
[TestClass]
public sealed class FitnessStd530Tests
{
    private static X509Certificate2 s_serverCertificate = null!;

    [ClassInitialize]
    public static void CreateCertificate(TestContext context)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        s_serverCertificate = Curl.Testing.TestServerCertificateKeys.Persist(ephemeral);
    }

    [ClassCleanup]
    public static void DisposeCertificate() => s_serverCertificate.Dispose();

    [TestMethod]
    public Task ReadAsync_Tls12DataThenACorruptedRecord_ReturnsTheDataThenFails() => ReturnsTheDataThenFailsAsync(SslProtocols.Tls12);

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public Task ReadAsync_Tls13DataThenACorruptedRecord_ReturnsTheDataThenFails() => ReturnsTheDataThenFailsAsync(SslProtocols.Tls13);

    [TestMethod]
    public async Task ReadAsync_TwoWholeRecordsDeliveredTogether_ReturnsBoth()
    {
        await using var session = await TlsSession.ConnectAsync(SslProtocols.Tls12);
        await session.WriteRecordAsync("12345");
        await session.WriteRecordAsync("67890");
        await session.DeliverAsync();

        Assert.AreEqual("1234567890", await session.ReadAsync());
    }

    [TestMethod]
    public async Task ReadAsync_IntoABufferSmallerThanTheFirstRecord_ReturnsTheRestAndTheNextRecordLater()
    {
        await using var session = await TlsSession.ConnectAsync(SslProtocols.Tls12);
        await session.WriteRecordAsync("12345");
        await session.WriteRecordAsync("67890");
        await session.DeliverAsync();

        Assert.AreEqual("123", await session.ReadAsync(3));
        Assert.AreEqual("4567890", await session.ReadAsync());
    }

    [TestMethod]
    [DataRow(3, DisplayName = "cut in the header")]
    [DataRow(9, DisplayName = "cut in the body")]
    public async Task ReadAsync_SecondRecordArrivesInTwoParts_ReturnsTheFirstWithoutWaiting(int firstPartLength)
    {
        await using var session = await TlsSession.ConnectAsync(SslProtocols.Tls12);
        await session.WriteRecordAsync("12345");
        await session.WriteRecordAsync("67890");
        var rest = session.CutLastRecordAt(firstPartLength);
        await session.DeliverAsync();

        Assert.AreEqual("12345", await session.ReadAsync());
        await session.DeliverAsync(rest);
        Assert.AreEqual("67890", await session.ReadAsync());
    }

    [TestMethod]
    public async Task ReadAsync_AnEmptyRecordFollowsTheData_ReturnsTheDataWithoutWaitingForMore()
    {
        // Where the platform's TLS writes no empty record, this delivers the data alone.
        await using var session = await TlsSession.ConnectAsync(SslProtocols.Tls12);
        await session.WriteRecordAsync("12345");
        await session.WriteRecordAsync(string.Empty);
        await session.DeliverAsync();

        Assert.AreEqual("12345", await session.ReadAsync());
        await session.WriteRecordAsync("67890");
        await session.DeliverAsync();
        Assert.AreEqual("67890", await session.ReadAsync());
    }

    [TestMethod]
    public Task ReadAsync_Tls12CloseNotifyFollowsTheData_ReturnsTheDataThenTheEnd() => ReturnsTheDataThenTheEndAsync(SslProtocols.Tls12);

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.OSX)]
    public Task ReadAsync_Tls13CloseNotifyFollowsTheData_ReturnsTheDataThenTheEnd() => ReturnsTheDataThenTheEndAsync(SslProtocols.Tls13);

    [TestMethod]
    public async Task ClearTlsAsync_PlainTextDeliveredWithTheCloseNotify_IsReadFromThePlainTextConnection()
    {
        await using var session = await TlsSession.ConnectAsync(SslProtocols.Tls12);
        await session.WriteRecordAsync("12345");
        await session.ShutdownAsync();
        await session.DeliverAsync("257\r\n"u8.ToArray());

        Assert.AreEqual("12345", await session.ReadAsync());
        var cleared = await session.Client.ClearTlsAsync(sendCloseNotifyFirst: false, CancellationToken.None);

        Assert.IsNotNull(cleared);
        var reply = new byte[3];
        Assert.AreEqual(3, await cleared.ReadAsync(reply, CancellationToken.None));
        Assert.AreEqual("257", Encoding.ASCII.GetString(reply));
        Assert.AreEqual(2, await cleared.ReadAsync(reply, CancellationToken.None));
    }

    private static async Task ReturnsTheDataThenFailsAsync(SslProtocols protocol)
    {
        await using var session = await TlsSession.ConnectAsync(protocol);
        await session.WriteRecordAsync("12345");
        await session.WriteRecordAsync("67890");
        session.CorruptLastRecord();
        await session.DeliverAsync();

        Assert.AreEqual("12345", await session.ReadAsync());
        await Assert.ThrowsAsync<IOException>(() => session.ReadAsync());
        await Assert.ThrowsAsync<IOException>(() => session.ReadAsync());
    }

    private static async Task ReturnsTheDataThenTheEndAsync(SslProtocols protocol)
    {
        await using var session = await TlsSession.ConnectAsync(protocol);
        await session.WriteRecordAsync("12345");
        await session.ShutdownAsync();
        await session.DeliverAsync();

        Assert.AreEqual("12345", await session.ReadAsync());
        Assert.AreEqual(string.Empty, await session.ReadAsync());
    }

    /// <summary>A finished TLS session whose server's records are held until the test delivers them in one piece.</summary>
    private sealed class TlsSession(SslStreamConnection client, SslStream server, InMemoryDuplexStream serverTransport, HeldWriteStream held) : IAsyncDisposable
    {
        public SslStreamConnection Client => client;

        public static async Task<TlsSession> ConnectAsync(SslProtocols protocol)
        {
            var (clientEnd, serverEnd) = InMemoryDuplexStream.CreatePair();
            var held = new HeldWriteStream(serverEnd);
            var server = new SslStream(held, leaveInnerStreamOpen: true);
            var plaintext = new StreamConnection(clientEnd, null);
            var transport = new ConnectionStream(plaintext);
            var sslStream = new SslStream(transport, leaveInnerStreamOpen: true, (_, _, _, _) => true);
            var accepting = server.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = s_serverCertificate, EnabledSslProtocols = protocol });
            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "localhost", EnabledSslProtocols = protocol });
            await accepting;
            held.Holds = true;
            return new TlsSession(new SslStreamConnection(sslStream, transport, plaintext, null, "missing", matchesOpenSslBuild: true), server, serverEnd, held);
        }

        public Task WriteRecordAsync(string text) => server.WriteAsync(Encoding.ASCII.GetBytes(text)).AsTask();

        public Task ShutdownAsync() => server.ShutdownAsync();

        public void CorruptLastRecord() => held.Writes[^1][^1] ^= 0xFF;

        public byte[] CutLastRecordAt(int length)
        {
            var record = held.Writes[^1];
            held.Writes[^1] = record[..length];
            return record[length..];
        }

        public async Task DeliverAsync(params byte[] following)
        {
            byte[] delivery = [.. held.Writes.SelectMany(write => write), .. following];
            held.Writes.Clear();
            await serverTransport.WriteAsync(delivery);
        }

        public async Task<string> ReadAsync(int length = 64)
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var buffer = new byte[length];
            return Encoding.ASCII.GetString(buffer, 0, await client.ReadAsync(buffer, limit.Token));
        }

        public async ValueTask DisposeAsync()
        {
            await client.DisposeAsync();
            await server.DisposeAsync();
        }
    }

    // Reads the inner stream, and writes to it until Holds, then keeps each write.
    private sealed class HeldWriteStream(Stream inner) : Stream
    {
        public bool Holds { get; set; }

        public List<byte[]> Writes { get; } = [];

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => inner.ReadAsync(buffer, cancellationToken);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!Holds)
            {
                return inner.WriteAsync(buffer, cancellationToken);
            }

            Writes.Add(buffer.ToArray());
            return ValueTask.CompletedTask;
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
