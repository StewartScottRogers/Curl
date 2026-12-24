using System.Security.Authentication;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What <c>-v</c> is given of a resumed handshake in the OpenSSL build, as curl 8.24.0 on OpenSSL 4.1.1 writes it for an origin
/// and an HTTPS proxy: the server's certificate, the verify result and the pin's hash come from the session (BL-7319).
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private static readonly string[] OfferedHttp11 = ["http/1.1"];

    [TestMethod]
    [DataRow(true, false, "14")]
    [DataRow(false, false, "0")]
    [DataRow(true, true, "14")]
    [DataRow(false, true, "0")]
    public async Task ResumedHandshake_OverTls12_ReportsWhatTheFirstOneFound(bool insecure, bool isProxy, string code)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = (insecure ? new TlsClientOptions(Insecure: true) : fixture.WithCaFile) with { PinnedPublicKey = fixture.LeafPin, Ciphers = "HIGH" };
        ResumingTls12TestServer server = new(fixture.Pki.LeafCredential);
        var provider = SessionProvider(options, new TlsSessionCache(TimeProvider.System));

        var first = await HandshakeWithTls12ServerAsync(provider, server, isProxy);
        await HandshakeWithTls12ServerAsync(provider, server, isProxy);
        var third = await HandshakeWithTls12ServerAsync(provider, server, isProxy);

        CollectionAssert.AreEqual(new[] { "Cipher selection: HIGH", "ALPN: curl offers http/1.1" }, first.Info);
        CollectionAssert.AreEqual(
            new[] { "Cipher selection: HIGH", "SSL reusing session with ALPN '-'", "SSL verify result: " + code, "ALPN: curl offers http/1.1" },
            third.Info);
        var full = first.Handshakes.Single();
        var resumed = third.Handshakes.Single();
        Assert.AreEqual(isProxy, resumed.IsProxy);
        Assert.IsNotNull(full.NegotiatedGroupName);
        Assert.AreEqual(full.NegotiatedGroupName, resumed.NegotiatedGroupName);
        Assert.IsNull(resumed.PeerSignatureTypeName);
        AssertReportsTheCertificateOf(fixture, resumed, insecure);
        Assert.AreEqual(fixture.LeafPin, resumed.PinnedPublicKeyHash);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ResumedHandshake_OverTls13FromASessionFile_ReportsWhatTheFirstOneFound(bool insecure)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = insecure ? new(Insecure: true) : fixture.WithCaFile;
        TlsSessionCache firstRun = new(TimeProvider.System);
        var control = await ControlConnectionAsync(SessionProvider(options, firstRun), fixture.Pki, ControlLocalEndPoint);
        TlsSessionCache secondRun = new(TimeProvider.System);
        Assert.IsEmpty(secondRun.Import(firstRun.Export(), "sessions"));
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = control.Tickets };
        RecordingTransferEvents events = new();

        await HandshakeWithTestServerAsync(SessionProvider(options, secondRun), server, events);

        Assert.IsTrue(server.IsResumed);
        AssertReportsTheCertificateOf(fixture, events.Handshakes.Single(), insecure);
    }

    // Measured with curl 8.24.0 against servers that do not know each other's tickets (BL-7292).
    [TestMethod]
    [DataRow(true, false, false)]
    [DataRow(true, true, true)]
    [DataRow(false, false, false)]
    public async Task ResumedHandshake_ASessionTheServerMayNotKnow_IsReportedAsNotResumedOnlyWhenItWasOffered(bool offersSession, bool serverKnowsIt, bool isResumed)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = new(Insecure: true);
        byte[] preSharedKey = new byte[32];
        TlsSessionCache sessions = new(TimeProvider.System);
        if (offersSession)
        {
            sessions.Add(
                TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options),
                EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0) with { PeerCertificate = fixture.Pki.Leaf.RawData, VerifyResult = 20 });
        }

        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = serverKnowsIt ? new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } : [] };
        RecordingTransferEvents events = new();

        var (result, _) = await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server, events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(isResumed, server.IsResumed);
        Assert.AreEqual(offersSession && !isResumed, events.Handshakes.Single().OfferedSessionNotResumed);
    }

    [TestMethod]
    [DataRow(OpenSslBuild, true)]
    [DataRow(SchannelBuild, false)]
    public async Task ResumedHandshake_ATls12SessionTheServerForgot_IsReportedAsNotResumedInTheOpenSslBuild(bool matchesSchannelBuild, bool expected)
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture, matchesSchannelBuild: matchesSchannelBuild);
        await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);
        run.ForgetSessionsOfTheServer();

        var (isResumed, _, _) = await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);

        Assert.IsFalse(isResumed);
        Assert.AreEqual(expected, run.LatestEvents.Handshakes.Single().OfferedSessionNotResumed);
    }

    // An FTP data connection resumes its control connection's session, whose own handshake may have been a resumed one.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ResumedHandshake_OfAnotherConnectionsSession_ReportsWhatTheFullOneFound(bool thatOneWasResumed)
    {
        using ResumptionFixture fixture = new();
        var provider = SessionProvider(fixture.WithCaFile, new TlsSessionCache(TimeProvider.System));
        ResumingTls12TestServer server = new(fixture.Pki.LeafCredential);
        RecordingTransferEvents events = new();
        var (control, _) = await ConnectResumingAsync(provider, server, sessionSource: null);
        if (thatOneWasResumed)
        {
            (control, _) = await ConnectResumingAsync(provider, server, sessionSource: null);
        }

        var (_, isResumed) = await ConnectResumingAsync(provider, server, control.Connection, events);

        Assert.IsTrue(isResumed);
        Assert.IsNotNull(events.Handshakes.Single().NegotiatedGroupName);
        AssertReportsTheCertificateOf(fixture, events.Handshakes.Single(), insecure: false);
    }

    // A session file can hold a certificate that does not parse, or none; -k offers such a session, and nothing is told of it.
    [TestMethod]
    [DataRow(new byte[] { 0x30, 0x00 })]
    [DataRow(null)]
    public async Task ResumedHandshake_OfASessionWithoutAReadableCertificate_ReportsNone(byte[]? certificate)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = new(Insecure: true);
        byte[] preSharedKey = new byte[32];
        TlsSessionCache sessions = new(TimeProvider.System);
        sessions.Add(
            TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options),
            EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0) with { PeerCertificate = certificate });
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };
        RecordingTransferEvents events = new();

        var (result, _) = await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server, events);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(server.IsResumed);
        Assert.IsNull(events.Handshakes.Single().ServerCertificate);
    }

    [TestMethod]
    public async Task ResumedHandshake_InTheSchannelBuild_ReportsNoCertificate()
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture, matchesSchannelBuild: SchannelBuild);
        await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);

        var (isResumed, _, _) = await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);

        Assert.IsTrue(isResumed);
        Assert.IsNull(run.LatestEvents.Handshakes.Single().ServerCertificate);
    }

    private static void AssertReportsTheCertificateOf(ResumptionFixture fixture, TlsHandshakeEvent resumed, bool insecure)
    {
        CollectionAssert.AreEqual(fixture.Pki.Leaf.RawData, resumed.ServerCertificate?.RawData);
        Assert.IsEmpty(resumed.PeerCertificateChain);
        Assert.AreEqual(!insecure, resumed.CertificateVerified);
        Assert.AreEqual(insecure ? 20 : 0, resumed.CertificateVerifyResult);
    }

    private static async Task<RecordingTransferEvents> HandshakeWithTls12ServerAsync(HandBuiltTlsProvider provider, ResumingTls12TestServer server, bool isProxy)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => server.HandshakeAsync(serverStream));
        RecordingTransferEvents events = new();
        var result = await provider.AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = ServerPeer }, CertificateHost, events, isProxy, OfferedHttp11, CancellationToken.None);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await serverTask;
        Assert.AreEqual(SslProtocols.Tls12, events.Handshakes.Single().ProtocolVersion);
        return events;
    }
}
