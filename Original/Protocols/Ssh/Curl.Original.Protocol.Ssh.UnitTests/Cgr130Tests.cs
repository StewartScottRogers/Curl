using System.Net;
using System.Text;
using Curl.Original.Protocol.Ssh.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ssh;

/// <summary>
/// Pins CGR-130 (BL-3659): several <c>sftp://</c> or <c>scp://</c> URLs of one login reuse
/// one SSH connection through the run's connection cache, as curl 8.22.0 does - one
/// handshake, one authentication and, over SFTP, one subsystem and one <c>REALPATH</c>, with
/// the first transfer counting one new connection and the second none - and the cache's
/// close ends the session with the SFTP channel's close and <c>DISCONNECT</c> 11
/// <c>Shutdown</c>.
/// </summary>
[TestClass]
public sealed class Cgr130Tests
{
    private const string User = "tester";

    private const string Password = "secret";

    [TestMethod]
    public async Task ExecuteAsync_TwoSftpUrlsThroughTheConnectionCache_ShareOneConnectionAndOneSftpSession()
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);

        (TransferResult first, byte[] hello) = await RunAsync(cache, "sftp://files.example/data/hello.txt", Password);
        (TransferResult second, byte[] digits) = await RunAsync(cache, "sftp://files.example/data/digits.txt", Password);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.AreEqual("hello world", Encoding.ASCII.GetString(hello));
        Assert.AreEqual("0123456789", Encoding.ASCII.GetString(digits));
        Assert.AreEqual(1, first.Report?.ConnectionCount);
        Assert.AreEqual(0, second.Report?.ConnectionCount);
        Assert.AreEqual(11, first.Report?.DownloadSize);
        Assert.AreEqual(10, second.Report?.DownloadSize);
        Assert.HasCount(1, server.Targets);
        Assert.AreEqual(1, server.Events.Count(line => line.StartsWith("auth password", StringComparison.Ordinal)));
        Assert.AreEqual(1, server.Events.Count(line => line == "subsystem sftp"));
        Assert.AreEqual(1, server.Events.Count(line => line == "sftp 16 ."));
        CollectionAssert.AreEqual(
            new[] { "disconnect 11 Shutdown" },
            server.Events.SkipWhile(line => line != "sftp 4 /data/digits.txt").Skip(1).Where(line => line != "closed").ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_AnotherPasswordAfterAKeptSession_ClosesItAndConnectsAgain()
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);

        await RunAsync(cache, "sftp://files.example/data/hello.txt", Password);
        (TransferResult second, _) = await RunAsync(cache, "sftp://files.example/data/digits.txt", "other");
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(CurlExitCode.LoginDenied, second.ExitCode);
        Assert.HasCount(2, server.Targets);
        Assert.AreEqual(2, server.Events.Count(line => line == "disconnect 11 Shutdown"));
    }

    [TestMethod]
    [DataRow("sftp://files.example/data/missing.txt", null, null, CurlExitCode.RemoteFileNotFound, DisplayName = "SFTP, a missing file")]
    [DataRow("sftp://files.example/none/missing.txt", null, null, CurlExitCode.RemoteFileNotFound, DisplayName = "SFTP, a missing folder")]
    [DataRow("sftp://files.example/data/hello.txt", 20L, null, CurlExitCode.RangeError, DisplayName = "SFTP, -C past the end")]
    [DataRow("scp://files.example/data/missing.txt", null, null, CurlExitCode.RemoteFileNotFound, DisplayName = "SCP, a missing file")]
    public async Task ExecuteAsync_AFailureCurlKeepsTheConnectionAfter_ReusesItForTheNextUrl(string url, long? resumeFrom, long? maxFileSize, CurlExitCode expected)
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);
        string next = url[..url.IndexOf(':')] + "://files.example/data/digits.txt";

        (TransferResult first, _) = await RunAsync(cache, url, Password, resumeFrom, maxFileSize);
        (TransferResult second, byte[] digits) = await RunAsync(cache, next, Password);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(expected, first.ExitCode);
        Assert.AreEqual(1, first.Report?.ConnectionCount);
        Assert.AreEqual("0123456789", Encoding.ASCII.GetString(digits));
        Assert.AreEqual(0, second.Report?.ConnectionCount);
        Assert.HasCount(1, server.Targets);
    }

    [TestMethod]
    [DataRow("sftp://files.example/data/hello.txt", DisplayName = "SFTP")]
    [DataRow("scp://files.example/data/hello.txt", DisplayName = "SCP")]
    public async Task ExecuteAsync_AFailureWhileTheBytesMove_IsNotKeptForTheNextUrl(string url)
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);
        string next = url[..url.IndexOf(':')] + "://files.example/data/digits.txt";

        (TransferResult first, _) = await RunAsync(cache, url, Password, maxFileSize: 3);
        (TransferResult second, byte[] digits) = await RunAsync(cache, next, Password);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, first.ExitCode);
        Assert.AreEqual("0123456789", Encoding.ASCII.GetString(digits));
        Assert.AreEqual(1, second.Report?.ConnectionCount);
        Assert.HasCount(2, server.Targets);
    }

    [TestMethod]
    public async Task ExecuteAsync_AFailedTransferOnAReusedConnection_SendsOneDisconnect()
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);

        await RunAsync(cache, "sftp://files.example/data/hello.txt", Password);
        (TransferResult second, _) = await RunAsync(cache, "sftp://files.example/data/digits.txt", Password, maxFileSize: 3);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.IsFalse(second.IsSuccess);
        Assert.HasCount(1, server.Targets);
        Assert.AreEqual(1, server.Events.Count(line => line.StartsWith("disconnect", StringComparison.Ordinal)));
        Assert.AreEqual(0, cache.WritesWhileClosing);
    }

    [TestMethod]
    [DataRow("other", null, null, null, null, DisplayName = "another user")]
    [DataRow(User, "/keys/other", null, null, null, DisplayName = "another private key")]
    [DataRow(User, null, "/keys/known_hosts", null, null, DisplayName = "another known-hosts file")]
    [DataRow(User, null, null, "00000000000000000000000000000000", null, DisplayName = "another --hostpubmd5")]
    [DataRow(User, null, null, null, "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=", DisplayName = "another --hostpubsha256")]
    public async Task ExecuteAsync_AKeptSessionAndAnotherUserKeyOrHostKeySetting_IsNotReused(string user, string? keyPath, string? knownHostsPath, string? md5, string? sha256)
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);
        SshOptions ssh = new() { PrivateKeyPath = keyPath, KnownHostsPath = knownHostsPath, HostPublicKeyMd5 = md5, HostPublicKeySha256 = sha256 };

        await RunAsync(cache, "sftp://files.example/data/hello.txt", Password);
        await RunAsync(cache, "sftp://files.example/data/digits.txt", Password, ssh: ssh, user: user);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.HasCount(2, server.Targets);
    }

    [TestMethod]
    [DataRow(true, 1, DisplayName = "the same callback")]
    [DataRow(false, 2, DisplayName = "another callback")]
    public async Task ExecuteAsync_AKeptSessionAndAHostKeyCallback_IsReusedOnlyForTheSameCallback(bool sameCallback, int connections)
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);
        HostKeyAnswer first = new();
        HostKeyAnswer second = sameCallback ? first : new();

        await RunAsync(cache, "sftp://files.example/data/hello.txt", Password, ssh: new SshOptions { HostKeyAcceptance = first.Accept });
        await RunAsync(cache, "sftp://files.example/data/digits.txt", Password, ssh: new SshOptions { HostKeyAcceptance = second.Accept });
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.HasCount(connections, server.Targets);
    }

    private sealed class HostKeyAnswer
    {
        public bool Accept(string keyTypeName, ReadOnlyMemory<byte> key) => true;
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "--crlf")]
    [DataRow(false, true, DisplayName = "--use-ascii")]
    public async Task ExecuteAsync_ALineEndingConversionOnANonEmptyScpUpload_FailsWithExit25(bool convertLineEndings, bool useAscii)
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server);

        (TransferResult result, _) = await RunAsync(cache, "scp://files.example/data/new.txt", Password, upload: "a\n"u8.ToArray(), useAscii: useAscii, convertLineEndings: convertLineEndings);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.AreEqual(CurlExitCode.UploadFailed, result.ExitCode);
    }

    [TestMethod]
    public async Task ExecuteAsync_AReusedConnectionWithNoSshSession_IsClosedAndAnotherOpened()
    {
        InMemorySshServer server = NewServer();
        KeepingConnector cache = new(server) { HandsOutAnEmptyReusedConnectionFirst = true };

        (TransferResult result, byte[] hello) = await RunAsync(cache, "sftp://files.example/data/hello.txt", Password);
        await cache.CloseAsync();
        await server.WhenSessionsEndAsync();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("hello world", Encoding.ASCII.GetString(hello));
        Assert.HasCount(2, server.Targets);
    }

    [TestMethod]
    public async Task SshSessionConnection_SwitchedToAnotherConnection_ReportsItAndLeavesItUndisposed()
    {
        PlainConnection first = new(isSecure: false, new IPEndPoint(IPAddress.Loopback, 22));
        PlainConnection second = new(isSecure: true, new IPEndPoint(IPAddress.Loopback, 2222));
        SshSessionConnection connection = new(first);

        connection.Current = second;
        await connection.DisposeAsync();

        Assert.IsTrue(connection.IsSecure);
        Assert.AreEqual(second.RemoteEndPoint, connection.RemoteEndPoint);
        Assert.IsFalse(second.IsDisposed);
    }

    private static InMemorySshServer NewServer()
    {
        InMemorySshServer server = new(User, Password);
        server.Files["/data/hello.txt"] = "hello world"u8.ToArray();
        server.Files["/data/digits.txt"] = "0123456789"u8.ToArray();
        return server;
    }

    private static async Task<(TransferResult Result, byte[] Output)> RunAsync(IConnector connector, string url, string password, long? resumeFrom = null, long? maxFileSize = null, SshOptions? ssh = null, string user = User, byte[]? upload = null, bool useAscii = false, bool convertLineEndings = false)
    {
        SshProtocolHandler handler = new(
            connector,
            new InMemoryKeyFileSystem(new Dictionary<string, string>()),
            SshAlgorithmPreferences.OpenSslReference,
            Encoding.UTF8,
            new SystemSshRandomSource(),
            new SystemSshEphemeralKeySource(),
            Environment.GetEnvironmentVariable,
            new UnreachableSshAgent());
        MemoryStream output = new();
        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse(url),
            Output = output,
            Credentials = new NetworkCredential(user, password),
            Ssh = ssh,
            Upload = upload is null ? null : new MemoryStream(upload),
            UseAscii = useAscii,
            ConvertLineEndings = convertLineEndings,
            ResumeFrom = resumeFrom,
            MaxFileSize = maxFileSize,
        });
        return (result, output.ToArray());
    }

    private sealed class PlainConnection(bool isSecure, EndPoint remoteEndPoint) : IConnection
    {
        public bool IsDisposed { get; private set; }

        public bool IsSecure => isSecure;

        public EndPoint? RemoteEndPoint => remoteEndPoint;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    // The run's connection cache in miniature: a connection marked reusable is kept, with the
    // session it holds, and handed to the next connect as reused; any other is closed, its
    // session shut down first.
    private sealed class KeepingConnector(IConnector inner) : IConnector
    {
        private KeptConnection? idle;

        // What the client wrote while a connection's session was shut down at its close. The
        // in-memory server stops reading at the first DISCONNECT, so a second one shows only
        // here (BL-4059).
        public int WritesWhileClosing { get; set; }

        public bool HandsOutAnEmptyReusedConnectionFirst { get; set; }

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken)
        {
            if (idle is null && HandsOutAnEmptyReusedConnectionFirst)
            {
                HandsOutAnEmptyReusedConnectionFirst = false;
                idle = await OpenAsync(target, cancellationToken);
            }

            if (idle is { } kept)
            {
                idle = null;
                kept.IsReusable = false;
                return ConnectResult.Connected(kept, null, isReused: true);
            }

            return ConnectResult.Connected(await OpenAsync(target, cancellationToken));
        }

        public async Task CloseAsync()
        {
            if (idle is { } kept)
            {
                idle = null;
                await kept.CloseAsync();
            }
        }

        internal void Keep(KeptConnection connection) => idle = connection;

        private async Task<KeptConnection> OpenAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            new(this, (await inner.ConnectAsync(target, cancellationToken)).Connection!);
    }

    private sealed class KeptConnection(KeepingConnector cache, IConnection inner) : IConnection
    {
        public bool IsReusable { get; set; }

        public bool IsSecure => false;

        public EndPoint? RemoteEndPoint => null;

        public IConnectionSession? Session { get; private set; }

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => inner.ReadAsync(buffer, cancellationToken);

        private bool isClosing;

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            if (isClosing)
            {
                cache.WritesWhileClosing++;
            }

            return inner.WriteAsync(buffer, cancellationToken);
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => inner.FlushAsync(cancellationToken);

        public void MarkReusable() => IsReusable = true;

        public bool TryHoldSession(IConnectionSession session)
        {
            Session = session;
            return true;
        }

        public async ValueTask DisposeAsync()
        {
            if (IsReusable)
            {
                cache.Keep(this);
                return;
            }

            await CloseAsync();
        }

        public async Task CloseAsync()
        {
            if (Session is { } session)
            {
                isClosing = true;
                await session.ShutDownAsync(CancellationToken.None);
                isClosing = false;
            }

            await inner.DisposeAsync();
        }
    }
}
