using System.Net;
using System.Text;
using Curl.Extended.Protocol.Syslog.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Transport.Tls;

/// <summary><c>syslogs://</c> (RFC 5425) through the handler, over a TLS provider that records the order of what happens.</summary>
[TestClass]
public sealed class SyslogTlsTransportTests
{
    private const string Url = "syslogs://collector/?host=web1&time=2026-12-25T10:00:00Z";
    private const string One = "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - one";
    private const string Two = "46 <13>1 2026-12-25T10:00:00Z web1 curl - - - two";

    private static TransferContext Context(string url = Url, ProxyEndpoint? proxy = null) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Upload = new MemoryStream(Encoding.UTF8.GetBytes("one\n\ntwo\n")),
            SslLevel = TransportSecurityLevel.Required,
            Proxy = proxy,
        };

    private static ValueTask<TransferResult> ExecuteAsync(FakeSyslogNetwork network, FakeTlsProvider tls, ITransferContext context) =>
        new SyslogProtocolHandler(new(network, network, tls, null!), () => "box").ExecuteAsync(context);

    [TestMethod]
    [DataRow(null)]
    [DataRow("udp")]
    [DataRow("tcp")]
    public async Task ExecuteAsync_Syslogs_SendsOverTlsAndEndsSendingAfterTheLastMessageBeforeClosing(string? transport)
    {
        FakeSyslogNetwork network = new();
        FakeTlsProvider tls = new(network);
        ITransferContext context = Context();

        TransferResult result = await ExecuteAsync(network, tls, transport is null ? context : new SyslogContext(context, transport));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[] { "tcp collector:6514", "handshake collector", $"write {One}", $"write {Two}", "close_notify", "close" },
            network.Actions);
        Assert.IsEmpty(tls.ApplicationProtocols!);
    }

    [TestMethod]
    public async Task ExecuteAsync_PortInUrl_Wins()
    {
        FakeSyslogNetwork network = new();

        await ExecuteAsync(network, new(network), Context("syslogs://collector:10514/"));

        Assert.AreEqual("tcp collector:10514", network.Actions[0]);
    }

    [TestMethod]
    public async Task ExecuteAsync_ProxyThatCarriesNoDatagram_StillSendsThroughIt()
    {
        FakeSyslogNetwork network = new();
        ProxyEndpoint proxy = new(ProxyKind.Socks4, "proxy", 1080, null);

        TransferResult result = await ExecuteAsync(network, new(network), Context(proxy: proxy));

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreSame(proxy, network.ConnectProxy);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandshakeRefused_EndsWithItsExitCodeSendsNothingAndClosesTheConnection()
    {
        FakeSyslogNetwork network = new();
        FakeTlsProvider tls = new(network) { Failure = ConnectResult.Failed(CurlExitCode.PeerFailedVerification, "untrusted") };

        TransferResult result = await ExecuteAsync(network, tls, Context());

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.PeerFailedVerification, "untrusted"), result);
        CollectionAssert.AreEqual(new[] { "tcp collector:6514", "handshake collector", "dispose" }, network.Actions);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectionRefused_EndsWithExit7WithoutAHandshake()
    {
        FakeSyslogNetwork network = new() { ConnectFailure = ConnectResult.Refused("Failed to connect") };

        TransferResult result = await ExecuteAsync(network, new(network), Context());

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        CollectionAssert.AreEqual(new[] { "tcp collector:6514" }, network.Actions);
    }

    private sealed class FakeTlsProvider(FakeSyslogNetwork network) : ITlsProvider
    {
        public ConnectResult? Failure { get; init; }

        public IReadOnlyList<string>? ApplicationProtocols { get; private set; }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(IConnection plaintext, string targetHost, CancellationToken cancellationToken)
        {
            network.Actions.Add($"handshake {targetHost}");
            return ValueTask.FromResult(Failure ?? ConnectResult.Connected(new SecureConnection(network)));
        }

        public ValueTask<ConnectResult> AuthenticateAsClientAsync(
            IConnection plaintext,
            string targetHost,
            ITransferEvents events,
            IReadOnlyList<string> applicationProtocols,
            CancellationToken cancellationToken)
        {
            ApplicationProtocols = applicationProtocols;
            return AuthenticateAsClientAsync(plaintext, targetHost, cancellationToken);
        }
    }

    /// <summary>A TLS connection, whose shutting down of its sending side is where <c>close_notify</c> goes out.</summary>
    private sealed class SecureConnection(FakeSyslogNetwork network) : IConnection
    {
        public bool IsSecure => true;

        public EndPoint? RemoteEndPoint => null;

        public ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken) => ValueTask.FromResult(0);

        public ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken)
        {
            network.Actions.Add($"write {Encoding.UTF8.GetString(buffer.Span)}");
            return ValueTask.CompletedTask;
        }

        public ValueTask FlushAsync(CancellationToken cancellationToken) => ValueTask.CompletedTask;

        public ValueTask ShutDownSendingAsync(CancellationToken cancellationToken)
        {
            network.Actions.Add("close_notify");
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            network.Actions.Add("close");
            return ValueTask.CompletedTask;
        }
    }
}
