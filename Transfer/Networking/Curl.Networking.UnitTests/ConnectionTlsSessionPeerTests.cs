using System.Net;
using System.Net.Security;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins <see cref="IConnection.TlsSessionPeer" /> (BL-7247, ADR-1877): a pooled connection gives what the connector's
/// result named, first use and reuse alike, and each connection over another gives the other's.
/// </summary>
[TestClass]
public sealed class ConnectionTlsSessionPeerTests
{
    private static readonly TlsSessionPeer Peer = new("imap", "mail.example", 143);

    [TestMethod]
    public async Task TlsSessionPeer_OfALease_IsTheConnectorsBothWhenOpenedAndWhenReused()
    {
        await using var pool = new PoolingConnector(new PeerNamingConnector(), new ManualTimeProvider());
        var target = new ConnectTarget("mail.example", 143, UseTls: false) { PoolScheme = "imap" };

        var opened = await pool.ConnectAsync(target, CancellationToken.None);
        var ofOpened = opened.Connection!.TlsSessionPeer;
        opened.Connection.MarkReusable();
        await opened.Connection.DisposeAsync();
        var reused = await pool.ConnectAsync(target, CancellationToken.None);

        Assert.AreSame(Peer, ofOpened);
        Assert.IsTrue(reused.IsReused);
        Assert.AreSame(Peer, reused.Connection!.TlsSessionPeer);
        await reused.Connection.DisposeAsync();
    }

    [TestMethod]
    public async Task TlsSessionPeer_OfAConnectionOverAnother_IsTheOthers()
    {
        StreamConnection plaintext = new(new MemoryStream(), new IPEndPoint(IPAddress.Loopback, 143)) { TlsSessionPeer = Peer };
        using var sslStream = new SslStream(new MemoryStream());
        IConnection[] over =
        [
            new SslStreamConnection(sslStream, new ConnectionStream(plaintext), plaintext, null, string.Empty, matchesOpenSslBuild: false),
            new HandBuiltTlsConnection(new MemoryStream(), plaintext, null, string.Empty, matchesOpenSslBuild: false),
            new EarlyDataTlsConnection(plaintext, (_, _) => ValueTask.FromResult<IConnection>(plaintext)),
            new ReadAheadServedConnection(plaintext, new ConnectionStream(plaintext)),
        ];

        foreach (IConnection connection in over)
        {
            Assert.AreSame(Peer, connection.TlsSessionPeer, connection.GetType().Name);
        }

        await plaintext.DisposeAsync();
    }

    // The session an FTP data connection resumes: its control connection's peer, or that one connection, or none at all.
    [TestMethod]
    public async Task SessionPeerOf_AnFtpControlConnection_IsItsPeerElseTheConnectionItself()
    {
        IPEndPoint server = new(IPAddress.Loopback, 21);
        await using StreamConnection named = new(new MemoryStream(), server) { TlsSessionPeer = Peer };
        await using StreamConnection unnamed = new(new MemoryStream(), server, new IPEndPoint(IPAddress.Loopback, 50000));
        await using StreamConnection unknown = new(new MemoryStream(), server);

        Assert.AreSame(Peer, SslStreamTlsProvider.SessionPeerOf(named));
        Assert.AreEqual(new TlsSessionPeer("connection", "127.0.0.1:21 127.0.0.1:50000", 0), SslStreamTlsProvider.SessionPeerOf(unnamed));
        Assert.IsNull(SslStreamTlsProvider.SessionPeerOf(unknown));
    }

    private sealed class PeerNamingConnector : IConnector
    {
        private readonly FakeConnector _inner = new();

        public async ValueTask<ConnectResult> ConnectAsync(ConnectTarget target, CancellationToken cancellationToken) =>
            (await _inner.ConnectAsync(target, cancellationToken)).WithTlsSessionPeer(Peer);
    }
}
