using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// The sessions offered while a certificate check of an extension is active (BL-7069, ADR-1690): an FTPS data
/// connection resumes the session of its own control connection and reports the chain that connection's server proved
/// itself with, and no other connection resumes anything.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private static readonly byte[] ControlTicket = [9, 9, 1];

    private static readonly byte[] ControlTicketNonce = [1];

    private static readonly IPEndPoint ControlLocalEndPoint = new(IPAddress.Loopback, 50001);

    private static readonly IPEndPoint OtherLocalEndPoint = new(IPAddress.Loopback, 50002);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ResumesOnlyFtpControlSession_ServerResumesTheControlSession_ReportsTheControlConnectionsChain(bool isCheckActive)
    {
        using var pki = new OcspTestPki();
        var provider = SessionProvider(isCheckActive);
        var control = await ControlConnectionAsync(provider, pki, ControlLocalEndPoint);

        var data = await DataConnectionAsync(provider, pki, control.Result.Connection!, control.Tickets);

        Diagnostics.Assert("server resumed", true, data.Server.IsResumed);
        Assert.IsTrue(data.Server.IsResumed);
        Assert.HasCount(1, data.ReuseLines);
        AssertChainIs(pki.LeafCredential.Certificate, control.Result);
        AssertChainIs(pki.LeafCredential.Certificate, data.Result);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_ServerDeclinesTheControlSession_ReportsTheChainTheDataServerSent()
    {
        using var pki = new OcspTestPki();
        using var otherPki = new OcspTestPki();
        var provider = SessionProvider(isCheckActive: true);
        var control = await ControlConnectionAsync(provider, pki, ControlLocalEndPoint);

        var data = await DataConnectionAsync(provider, otherPki, control.Result.Connection!, []);

        Diagnostics.Assert("server resumed", false, data.Server.IsResumed);
        Assert.IsFalse(data.Server.IsResumed);
        Assert.HasCount(1, data.ReuseLines);
        AssertChainIs(otherPki.LeafCredential.Certificate, data.Result);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_SourceIsAnotherConnectionToTheSameHostAndPort_OffersNoSession()
    {
        using var pki = new OcspTestPki();
        var provider = SessionProvider(isCheckActive: true);
        var control = await ControlConnectionAsync(provider, pki, ControlLocalEndPoint);
        var other = await ControlConnectionAsync(provider, pki, OtherLocalEndPoint, sendsTicket: false);

        var data = await DataConnectionAsync(provider, pki, other.Result.Connection!, control.Tickets);

        AssertFullHandshake(pki, data);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_ConnectionNamesItself_OffersNoSessionOfAnEarlierOneWithItsAddresses()
    {
        using var pki = new OcspTestPki();
        var provider = SessionProvider(isCheckActive: true);
        var earlier = await ControlConnectionAsync(provider, pki, ControlLocalEndPoint);

        var control = await DataConnectionAsync(provider, pki, null, earlier.Tickets, ControlLocalEndPoint);

        AssertFullHandshake(pki, control);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_ControlConnectionDoesNotKnowItsOwnAddress_OffersNoSession()
    {
        using var pki = new OcspTestPki();
        var provider = SessionProvider(isCheckActive: true);
        var control = await ControlConnectionAsync(provider, pki, localEndPoint: null);

        var data = await DataConnectionAsync(provider, pki, control.Result.Connection!, control.Tickets);

        AssertFullHandshake(pki, data);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_UnderNoSessionId_OffersNoSession()
    {
        using var pki = new OcspTestPki();
        var provider = SessionProvider(new TlsClientOptions(Insecure: true, NoSessionId: true, ResumesOnlyFtpControlSession: true), null);
        var control = await ControlConnectionAsync(provider, pki, ControlLocalEndPoint);

        var data = await DataConnectionAsync(provider, pki, control.Result.Connection!, control.Tickets);

        AssertFullHandshake(pki, data);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_RunsCacheHoldsASession_NeitherOffersNorTakesIt()
    {
        using var pki = new OcspTestPki();
        byte[] preSharedKey = RandomNumberGenerator.GetBytes(32);
        var sessions = SessionsHolding(EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0));
        var provider = SessionProvider(isCheckActive: true, sessions);
        var server = new Tls13TestServer(pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };

        var (result, _) = await HandshakeWithTestServerAsync(provider, server);

        Diagnostics.Assert("server resumed", false, server.IsResumed);
        Assert.IsFalse(server.IsResumed);
        AssertChainIs(pki.LeafCredential.Certificate, result);
        Assert.AreNotEqual(string.Empty, sessions.Export(), "the cached session is left for a run without a check");
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ResumesOnlyFtpControlSession_ServerSendsATicket_KeepsItInTheRunsCacheOnlyWithoutACheck(bool isCheckActive)
    {
        using var pki = new OcspTestPki();
        var sessions = new TlsSessionCache(TimeProvider.System);

        await ControlConnectionAsync(SessionProvider(isCheckActive, sessions), pki, ControlLocalEndPoint);

        bool isEmpty = sessions.Export().Length == 0;
        Diagnostics.Assert("cache is empty", isCheckActive, isEmpty);
        Assert.AreEqual(isCheckActive, isEmpty);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_ServerResumesASessionOfTheRunsCache_ReportsNoChain()
    {
        using var pki = new OcspTestPki();
        byte[] preSharedKey = RandomNumberGenerator.GetBytes(32);
        var provider = SessionProvider(isCheckActive: false, SessionsHolding(EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0)));
        var server = new Tls13TestServer(pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };

        var (result, _) = await HandshakeWithTestServerAsync(provider, server);

        Diagnostics.Assert("server resumed", true, server.IsResumed);
        Assert.IsTrue(server.IsResumed);
        Assert.IsEmpty(result.PeerCertificates);
    }

    [TestMethod]
    public async Task ResumesOnlyFtpControlSession_ServerResumesATls11Session_ReportsTheControlConnectionsChain()
    {
        using var rsaKey = s_serverCertificate.GetRSAPrivateKey()!;
        var provider = SessionProvider(
            new TlsClientOptions(Insecure: true, MinimumVersion: TlsVersion.Tls11, MaximumVersion: TlsVersion.Tls11, Ciphers: "DEFAULT@SECLEVEL=0", ResumesOnlyFtpControlSession: true), null);
        var (controlClient, controlServer) = InMemoryDuplexStream.CreatePair();
        var control = new LegacyTlsTestServer(controlServer, TlsProtocolVersion.Tls11, rsaKey, s_serverCertificate.RawData);
        var controlTask = Task.Run(control.HandshakeAsync);
        var secured = await provider.AuthenticateAsClientAsync(
            new StreamConnection(controlClient, ServerEndPoint, ControlLocalEndPoint) { TlsSessionPeer = ServerPeer }, CertificateHost, new RecordingTransferEvents(), CancellationToken.None);
        await controlTask;

        var (dataClient, dataServer) = InMemoryDuplexStream.CreatePair();
        var data = new LegacyTlsTestServer(dataServer, TlsProtocolVersion.Tls11, rsaKey, s_serverCertificate.RawData) { ResumedServer = control };
        var dataTask = Task.Run(data.HandshakeAsync);
        var resumed = await provider.AuthenticateAsClientResumingSessionOfAsync(
            new StreamConnection(dataClient, ServerEndPoint, OtherLocalEndPoint) { TlsSessionPeer = ServerPeer }, secured.Connection!, CertificateHost, new RecordingTransferEvents(), CancellationToken.None);
        await dataTask;

        AssertChainIs(s_serverCertificate.RawData, secured);
        AssertChainIs(s_serverCertificate.RawData, resumed);
    }

    private static HandBuiltTlsProvider SessionProvider(bool isCheckActive, TlsSessionCache? sessions = null) =>
        SessionProvider(new TlsClientOptions(Insecure: true, ResumesOnlyFtpControlSession: isCheckActive), sessions);

    private static HandBuiltTlsProvider SessionProvider(TlsClientOptions options, TlsSessionCache? sessions) =>
        new(options, OpenSslBuild, TimeProvider.System, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance, sessions);

    // Secures a control connection as AUTH does, itself as its session source, whose server then sends a ticket; gives
    // the ticket and its PSK, with which a later server resumes the session.
    private static async Task<(ConnectResult Result, Dictionary<string, byte[]> Tickets)> ControlConnectionAsync(
        HandBuiltTlsProvider provider,
        OcspTestPki pki,
        EndPoint? localEndPoint,
        bool sendsTicket = true)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var server = new Tls13TestServer(pki.LeafCredential);
        var records = new Tls13RecordTestServer(serverStream, server);
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            if (sendsTicket)
            {
                await records.SendAsync(Curl.Tls.TlsContentType.Handshake, new NewSessionTicket(7200, 0, ControlTicketNonce, ControlTicket, []).Encode());
            }

            await records.SendAsync(Curl.Tls.TlsContentType.ApplicationData, Encoding.ASCII.GetBytes("hello"));
        });
        var plaintext = new StreamConnection(client, ServerEndPoint, localEndPoint) { TlsSessionPeer = ServerPeer };
        var control = await provider.AuthenticateAsClientResumingSessionOfAsync(plaintext, plaintext, CertificateHost, new RecordingTransferEvents(), CancellationToken.None);
        await serverTask;
        Assert.AreEqual(CurlExitCode.Ok, control.ExitCode, control.ErrorMessage);
        await control.Connection!.ReadAsync(new byte[5], CancellationToken.None);
        return (control, new() { [Convert.ToHexString(ControlTicket)] = server.ResumptionPreSharedKey(ControlTicketNonce) });
    }

    // Secures a data connection naming source as its session source, or itself when there is none, with a server that resumes tickets.
    private static async Task<(ConnectResult Result, Tls13TestServer Server, string[] ReuseLines)> DataConnectionAsync(
        HandBuiltTlsProvider provider,
        OcspTestPki pki,
        IConnection? source,
        Dictionary<string, byte[]> tickets,
        EndPoint? localEndPoint = null)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var server = new Tls13TestServer(pki.LeafCredential) { Tickets = tickets };
        var serverTask = Task.Run(() => new Tls13RecordTestServer(serverStream, server).HandshakeAsync());
        var plaintext = new StreamConnection(client, ServerEndPoint, localEndPoint ?? new IPEndPoint(IPAddress.Loopback, 50100)) { TlsSessionPeer = ServerPeer };
        var events = new RecordingTransferEvents();
        var data = await provider.AuthenticateAsClientResumingSessionOfAsync(plaintext, source ?? plaintext, CertificateHost, events, CancellationToken.None);
        await serverTask;
        Assert.AreEqual(CurlExitCode.Ok, data.ExitCode, data.ErrorMessage);
        return (data, server, ReusedSessionLines(events));
    }

    private void AssertFullHandshake(OcspTestPki pki, (ConnectResult Result, Tls13TestServer Server, string[] ReuseLines) connection)
    {
        Diagnostics.Assert("server resumed", false, connection.Server.IsResumed);
        Assert.IsFalse(connection.Server.IsResumed);
        Assert.IsEmpty(connection.ReuseLines);
        AssertChainIs(pki.LeafCredential.Certificate, connection.Result);
    }

    private static void AssertChainIs(byte[] leaf, ConnectResult result)
    {
        Assert.HasCount(1, result.PeerCertificates);
        CollectionAssert.AreEqual(leaf, result.PeerCertificates[0].ToArray());
    }
}
