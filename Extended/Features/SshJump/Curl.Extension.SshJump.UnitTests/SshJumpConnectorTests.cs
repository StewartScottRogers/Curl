using Curl.Conformance.SshServer;
using Curl.Core.FileSystem;
using Curl.Networking;
using Curl.Protocol.Abstractions;
using Curl.Ssh;
using Curl.Ssh.KeyExchange;
using static Curl.Extension.SshJump.InMemoryJumpHost;

namespace Curl.Extension.SshJump;

/// <summary>
/// Pins <see cref="SshJumpConnector" /> against the conformance SSH server in memory, by the sections of
/// RFC 4254 each test names: 7.2 (the <c>direct-tcpip</c> open), 5.1 (its answer), 5.2 (data) and 5.3
/// (EOF and close). The known-hosts file lives in a temporary directory each test makes and deletes.
/// </summary>
[TestClass]
public sealed class SshJumpConnectorTests
{
    private static readonly SshJumpHost JumpHost = new(SshServerClientAccount.User, SshServerClientAccount.Password, "jump.example", 22);

    private static readonly ConnectTarget PlainTarget = new("target.example", 80, UseTls: false);

    [TestMethod]
    public async Task ConnectAsync_Rfc4254Section7_2_ReachesTheJumpHostThenOpensDirectTcpipToTheTarget()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync);

        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);
        await result.Connection!.DisposeAsync();
        await jump.Session!;

        ConnectTarget reached = jump.Targets.Single();
        Assert.AreEqual(("jump.example", 22, false), (reached.Host, reached.Port, reached.UseTls));
        CollectionAssert.AreEqual(
            Join([90], String("direct-tcpip"), UInt32(0), UInt32(2097152), UInt32(32768), String("target.example"), UInt32(80), String("127.0.0.1"), UInt32(65535)),
            jump.ChannelOpen);
        Assert.IsTrue(result.Connection.IsSecure);
        Assert.AreEqual("target.example:80", result.Connection.RemoteEndPoint!.ToString()!.Split('/')[^1]);
    }

    [TestMethod]
    public async Task ConnectAsync_Rfc4254Sections5_2And5_3_CarriesBytesBothWaysThenClosesTheChannelAndTheJumpConnection()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        byte[]? received = null;
        InMemoryJumpHost jump = new(async (transport, _) =>
        {
            await transport.WritePacketAsync(Confirmation(), CancellationToken.None);
            await transport.WritePacketAsync(Join([94], UInt32(0), String("HTTP/1.1 200 OK"u8.ToArray())), CancellationToken.None);
            received = await transport.ReadPacketAsync(CancellationToken.None);
            CollectionAssert.AreEqual(Join([96], UInt32(ServerChannel)), await transport.ReadPacketAsync(CancellationToken.None));
            await transport.WritePacketAsync(Join([97], UInt32(0)), CancellationToken.None);
            CollectionAssert.AreEqual(Join([97], UInt32(ServerChannel)), await transport.ReadPacketAsync(CancellationToken.None));
        });
        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);
        IConnection connection = result.Connection!;
        byte[] buffer = new byte[64];

        await connection.WriteAsync("GET / HTTP/1.1\r\n\r\n"u8.ToArray(), CancellationToken.None);
        await connection.FlushAsync(CancellationToken.None);
        int read = await connection.ReadAsync(buffer, CancellationToken.None);
        await connection.DisposeAsync();
        await jump.Session!;

        Assert.AreEqual("HTTP/1.1 200 OK", System.Text.Encoding.ASCII.GetString(buffer, 0, read));
        CollectionAssert.AreEqual(Join([94], UInt32(ServerChannel), String("GET / HTTP/1.1\r\n\r\n"u8.ToArray())), received);
    }

    [TestMethod]
    public async Task DisposeAsync_JumpHostAlreadyGone_ClosesWithoutFailing()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new((transport, _) => transport.WritePacketAsync(Confirmation(), CancellationToken.None).AsTask());
        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);
        await jump.Session!;

        await result.Connection!.DisposeAsync();

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
    }

    [TestMethod]
    public async Task ConnectAsync_Rfc4254Section5_1_JumpHostRefusesTheChannel_FailsWithExit7AndTheReasonCode()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new((transport, _) => transport.WritePacketAsync(Failure(2), CancellationToken.None).AsTask());

        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("SSH jump host curltest@jump.example:22: the jump host refused to connect to target.example port 80 (RFC 4254 reason code 2)", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(ProxyKind.Socks4, null, "it would look target.example up outside the tunnel (use socks4a:// or socks5h://)")]
    [DataRow(ProxyKind.Socks5, null, "it would look target.example up outside the tunnel (use socks4a:// or socks5h://)")]
    [DataRow(ProxyKind.Socks5Hostname, "/run/proxy.sock", null)]
    public async Task ConnectAsync_ProxyTheTunnelCannotReach_IsRefusedWithExit4AndTheJumpHostIsNotReached(ProxyKind kind, string? socketPath, string? reason)
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync);
        ProxyEndpoint proxy = new(kind, "proxy.example", 1080, null) { UnixSocketPath = socketPath };

        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget with { Proxy = proxy }, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual(
            reason is null
                ? "--ssh-jump cannot reach the proxy on the Unix domain socket /run/proxy.sock, so target.example port 80 is not connected to"
                : $"--ssh-jump cannot go through the proxy proxy.example:1080: {reason}, so target.example port 80 is not connected to",
            result.ErrorMessage);
        Assert.IsTrue(result.IsRefusedBeforeOpening);
        Assert.IsEmpty(jump.Targets);
    }

    [TestMethod]
    [DataRow(ProxyKind.Http, DisplayName = "an HTTP proxy")]
    [DataRow(ProxyKind.Socks5Hostname, DisplayName = "a SOCKS proxy")]
    public async Task ConnectMultiplexedAsync_ThroughAProxy_IsRefusedWithExit4NamingTheOption(ProxyKind kind)
    {
        const string Refusal = "--ssh-jump cannot carry HTTP/3 through the proxy proxy.example:1080, so target.example port 80 is not connected to";
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync);
        IConnector connector = Connector(jump, home);
        ConnectTarget target = PlainTarget with { Proxy = new ProxyEndpoint(kind, "proxy.example", 1080, null) };

        MultiplexedConnectResult quic = await connector.ConnectMultiplexedAsync(target, CancellationToken.None);
        ConnectResult session = await connector.ConnectMultiplexedSessionAsync(target, _ => throw new AssertFailedException("nothing opens"), CancellationToken.None);

        Assert.AreEqual((CurlExitCode.NotBuiltIn, Refusal), (quic.ExitCode, quic.ErrorMessage));
        Assert.AreEqual((CurlExitCode.NotBuiltIn, Refusal), (session.ExitCode, session.ErrorMessage));
        Assert.IsEmpty(jump.Targets);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithoutAProxy_FailsAsAConnectorWithoutQuicDoes()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync);

        MultiplexedConnectResult quic = await Connector(jump, home).ConnectMultiplexedAsync(PlainTarget, CancellationToken.None);

        Assert.AreEqual((CurlExitCode.CouldntConnect, "QUIC is not available on this connector"), (quic.ExitCode, quic.ErrorMessage));
        Assert.IsEmpty(jump.Targets);
    }

    [TestMethod]
    public async Task ConnectAsync_ConnectTunnel_AsksTheJumpHostForTheProxyAndSendsItTheConnect()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        string? request = null;
        InMemoryJumpHost jump = new(async (transport, _) =>
        {
            await transport.WritePacketAsync(Confirmation(), CancellationToken.None);
            request = System.Text.Encoding.Latin1.GetString((await transport.ReadPacketAsync(CancellationToken.None))[9..]);
            await transport.WritePacketAsync(Join([94], UInt32(0), String("HTTP/1.1 200 OK\r\n\r\n"u8.ToArray())), CancellationToken.None);
        });
        ProxyEndpoint proxy = new(ProxyKind.Http, "proxy.example", 3128, null);

        ConnectResult result = await Connector(new ProxyRunningConnector(jump), home).ConnectAsync(PlainTarget with { Proxy = proxy }, CancellationToken.None);
        await jump.Session!;

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        StringAssert.StartsWith(request, "CONNECT target.example:80 HTTP/1.1\r\n");
        CollectionAssert.AreEqual(
            Join([90], String("direct-tcpip"), UInt32(0), UInt32(2097152), UInt32(32768), String("proxy.example"), UInt32(3128), String("127.0.0.1"), UInt32(65535)),
            jump.ChannelOpen);
    }

    [TestMethod]
    [DataRow("target.example:80:other.example:8080", "", "other.example", 8080u, DisplayName = "--connect-to")]
    [DataRow("", "target.example:80:192.0.2.7", "192.0.2.7", 80u, DisplayName = "--resolve")]
    public async Task ConnectAsync_ConnectToOrResolve_ChangesTheAddressAskedOfTheJumpHost(string connectTo, string resolve, string host, uint port)
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new((transport, _) => transport.WritePacketAsync(Confirmation(), CancellationToken.None).AsTask());
        TunnelRouting routing = new(resolve.Length == 0 ? [] : [resolve], connectTo.Length == 0 ? [] : [connectTo]);
        SshJumpConnector connector = new(JumpHost, jump, home.Services, routing: routing);

        ConnectResult result = await connector.ConnectAsync(PlainTarget, CancellationToken.None);
        await jump.Session!;

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        CollectionAssert.AreEqual(
            Join([90], String("direct-tcpip"), UInt32(0), UInt32(2097152), UInt32(32768), String(host), UInt32(port), String("127.0.0.1"), UInt32(65535)),
            jump.ChannelOpen);
    }
    [TestMethod]
    public async Task ConnectAsync_JumpHostKeyNotInKnownHosts_FailsWithExit60BeforeAuthenticating()
    {
        using KnownHosts home = KnownHosts.Trusting("another.example");
        InMemoryJumpHost jump = new((_, _) => Task.CompletedTask);

        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.IsNull(jump.ChannelOpen);
    }

    [TestMethod]
    public async Task ConnectAsync_JumpHostClosesBeforeItsIdentification_FailsWithTheHandshakesExit2()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        ClosedConnector closed = new(ConnectResult.Connected(new ClosedConnection()));

        ConnectResult result = await Connector(closed, home).ConnectAsync(PlainTarget, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.FailedInit, result.ExitCode);
        Assert.StartsWith("SSH jump host curltest@jump.example:22: ", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_JumpHostClosesInsteadOfAnsweringTheChannelOpen_FailsWithExit7()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new((_, _) => Task.CompletedTask);

        ConnectResult result = await Connector(jump, home).ConnectAsync(PlainTarget, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.StartsWith("SSH jump host curltest@jump.example:22: ", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_CurlsConnectorFails_GivesItsFailureBack()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        ConnectResult failure = ConnectResult.Failed(CurlExitCode.CouldntResolveHost, "Could not resolve host: jump.example");

        ConnectResult result = await Connector(new ClosedConnector(failure), home).ConnectAsync(PlainTarget, CancellationToken.None);

        Assert.AreSame(failure, result);
    }

    [TestMethod]
    public async Task ConnectAsync_TlsTargetWithoutCurlsTlsProvider_IsNotBuiltIn()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);

        ConnectResult result = await Connector(new InMemoryJumpHost((_, _) => Task.CompletedTask), home)
            .ConnectAsync(new ConnectTarget("target.example", 443, UseTls: true), CancellationToken.None);

        Assert.AreEqual(CurlExitCode.NotBuiltIn, result.ExitCode);
        Assert.AreEqual("TLS through the SSH jump host curltest@jump.example:22 is not built in", result.ErrorMessage);
    }

    [TestMethod]
    public async Task ConnectAsync_HttpsTarget_RunsCurlsTlsOverTheChannelOfferingCurlsAlpnList()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync) { HttpOverTlsApplicationProtocols = ["h2", "http/1.1"] };
        RecordingTlsProvider tls = new();

        ConnectResult result = await new SshJumpConnector(JumpHost, jump, home.Services, tls)
            .ConnectAsync(new ConnectTarget("target.example", 443, UseTls: true) { PoolScheme = "https", TlsServerName = "name.example" }, CancellationToken.None);
        await result.Connection!.DisposeAsync();
        await jump.Session!;

        Assert.AreEqual("name.example", tls.TargetHost);
        CollectionAssert.AreEqual(new[] { "h2", "http/1.1" }, tls.ApplicationProtocols!.ToArray());
        Assert.IsInstanceOfType<SshJumpConnection>(tls.Plaintext);
    }

    [TestMethod]
    public async Task ConnectAsync_TlsTargetOfAnotherSchemeWithoutAServerName_HandsTheTargetsHostAndNoAlpnToTls()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        InMemoryJumpHost jump = new(ConfirmThenCloseAsync);
        RecordingTlsProvider tls = new();

        ConnectTarget target = new("mail.example", 993, UseTls: true) { PoolScheme = "imaps", IgnoresInsecure = true };

        ConnectResult result = await new SshJumpConnector(JumpHost, jump, home.Services, tls).ConnectAsync(target, CancellationToken.None);
        await result.Connection!.DisposeAsync();
        await jump.Session!;

        Assert.AreEqual("mail.example", tls.TargetHost);
        Assert.AreSame(target, tls.TrustedTarget);
        Assert.IsEmpty(tls.ApplicationProtocols!);
    }

    [TestMethod]
    public void IsJumpHostFailure_TheSessionsFailuresButNoOther()
    {
        Assert.IsTrue(SshJumpConnector.IsJumpHostFailure(new SshTransferException(CurlExitCode.LoginDenied, "denied")));
        Assert.IsTrue(SshJumpConnector.IsJumpHostFailure(new EndOfStreamException()));
        Assert.IsTrue(SshJumpConnector.IsJumpHostFailure(new InvalidDataException()));
        Assert.IsTrue(SshJumpConnector.IsJumpHostFailure(new SshConnectionLostException(new IOException("reset"))));
        Assert.IsFalse(SshJumpConnector.IsJumpHostFailure(new OperationCanceledException()));
    }

    // As TcpConnector offers an https:// forward proxy without a tunnel (BL-7255).
    [TestMethod]
    public void ApplicationProtocolsFor_AnHttpsForwardProxy_IsItsOwnListOrHttp11()
    {
        SshJumpConnector connector = new(JumpHost, new InMemoryJumpHost((_, _) => Task.CompletedTask), SshJumpServices.System);
        ConnectTarget proxy = new("p", 443, UseTls: true) { IsForwardProxy = true, PoolScheme = "http" };
        string[] h2ThenHttp11 = ["h2", "http/1.1"];

        CollectionAssert.AreEqual(new[] { "http/1.1" }, connector.ApplicationProtocolsFor(proxy).ToArray());
        Assert.AreSame(h2ThenHttp11, connector.ApplicationProtocolsFor(proxy with { ApplicationProtocols = h2ThenHttp11 }));
    }

    [TestMethod]
    public void ApplicationProtocolsFor_TargetsOwnListOrNoneForAnotherScheme()
    {
        SshJumpConnector connector = new(JumpHost, new InMemoryJumpHost((_, _) => Task.CompletedTask), SshJumpServices.System);
        string[] h2 = ["h2"];

        Assert.AreSame(h2, connector.ApplicationProtocolsFor(new ConnectTarget("a", 443, UseTls: true) { PoolScheme = "HTTPS", ApplicationProtocols = h2 }));
        Assert.IsEmpty(connector.ApplicationProtocolsFor(new ConnectTarget("a", 993, UseTls: true) { PoolScheme = "imaps" }));
        Assert.ThrowsExactly<ArgumentNullException>(() => connector.ConnectAsync(null!, CancellationToken.None).AsTask().GetAwaiter().GetResult());
    }

    private static Task ConfirmThenCloseAsync(SshServerTransport transport, byte[] open) =>
        ConfirmThenCloseCoreAsync(transport);

    private static async Task ConfirmThenCloseCoreAsync(SshServerTransport transport)
    {
        await transport.WritePacketAsync(Confirmation(), CancellationToken.None);
        await transport.ReadPacketAsync(CancellationToken.None);
        await transport.WritePacketAsync(Join([97], UInt32(0)), CancellationToken.None);
        await transport.ReadPacketAsync(CancellationToken.None);
    }

    [TestMethod]
    public async Task ConnectAsync_JumpHostFailureQuotingItsControlCharacters_EscapesThem()
    {
        using KnownHosts home = KnownHosts.Trusting(JumpHost.Host);
        FailingConnection connection = new(new InvalidDataException("The SSH server sent a \u001b[31m\nblob"));

        ConnectResult result = await Connector(new ClosedConnector(ConnectResult.Connected(connection)), home).ConnectAsync(PlainTarget, CancellationToken.None);

        StringAssert.EndsWith(result.ErrorMessage, ": The SSH server sent a \\x1B[31m\\x0Ablob");
    }

    // Curl's own connector for a proxied target, over the jump host's channel; the in-memory jump host for the jump itself.
    private sealed class ProxyRunningConnector(IConnector jump) : IConnector
    {
        private readonly TcpConnector curl = new(new SystemDnsResolver(), new TcpDialer(), new RecordingTlsProvider(), TimeProvider.System);

        public IReadOnlyList<string> HttpOverTlsApplicationProtocols => jump.HttpOverTlsApplicationProtocols;

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            target.OpenFirstHop is null ? jump.ConnectAsync(target, cancellationToken) : curl.ConnectAsync(target, cancellationToken);
    }

    private sealed class FailingConnection(Exception failure) : IConnection
    {
        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => throw failure;

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private static SshJumpConnector Connector(IConnector curlConnector, KnownHosts home) => new(JumpHost, curlConnector, home.Services);

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(part => part)];

    /// <summary>A temporary <c>HOME</c> whose <c>.ssh/known_hosts</c> trusts the conformance server's host key for one host.</summary>
    internal sealed class KnownHosts : IDisposable
    {
        private readonly string home = Directory.CreateTempSubdirectory("ssh-jump-").FullName;

        private KnownHosts(string host)
        {
            Directory.CreateDirectory(Path.Combine(home, ".ssh"));
            File.WriteAllText(Path.Combine(home, ".ssh", "known_hosts"), $"{host} ssh-ed25519 {Convert.ToBase64String(SshServerHostKey.Blob)}\n");
            Services = new SshJumpServices(new PhysicalFileSystem(), name => name == "HOME" ? home : null, new SystemSshRandomSource(), new SystemSshEphemeralKeySource(), null);
        }

        internal SshJumpServices Services { get; }

        internal static KnownHosts Trusting(string host) => new(host);

        public void Dispose() => Directory.Delete(home, recursive: true);
    }

    private sealed class ClosedConnector(ConnectResult result) : IConnector
    {
        public IReadOnlyList<string> HttpOverTlsApplicationProtocols => ["http/1.1"];

        public ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) => ValueTask.FromResult(result);
    }

    private sealed class ClosedConnection : IConnection
    {
        public bool IsSecure => false;

        public System.Net.EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingTlsProvider : ITlsProvider
    {
        public ConnectTarget? TrustedTarget { get; private set; }

        public ITlsProvider TrustedFor(ConnectTarget target)
        {
            TrustedTarget = target;
            return this;
        }

        public string? TargetHost { get; private set; }

        public IConnection? Plaintext { get; private set; }

        public IReadOnlyList<string>? ApplicationProtocols { get; private set; }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken) =>
            AuthenticateAsClientAsync(plaintext, targetHost, NoTransferEvents.Instance, [], cancellationToken);

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, ITransferEvents events, IReadOnlyList<string> applicationProtocols, CancellationToken cancellationToken)
        {
            (Plaintext, TargetHost, ApplicationProtocols) = (plaintext, targetHost, applicationProtocols);
            return ValueTask.FromResult(ConnectResult.Connected(plaintext));
        }
    }
}
