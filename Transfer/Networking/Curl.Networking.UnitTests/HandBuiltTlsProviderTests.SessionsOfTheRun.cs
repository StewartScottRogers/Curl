using System.Security.Cryptography;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A session one connection received is offered by the next one of the same run (BL-7247), as curl 8.24.0 does, and never
/// once the server, the route there or any setting its server was checked with differs (ADR-1877).
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    public async Task SessionOfTheRun_TheSameServerAndSettingsAgain_IsResumed()
    {
        using ResumptionFixture fixture = new();

        bool isResumed = await ResumesInTheRunAsync(fixture, fixture.WithCaFile, ServerPeer, fixture.WithCaFile, ServerPeer);

        Diagnostics.Assert("resumed", true, isResumed);
        Assert.IsTrue(isResumed);
    }

    [TestMethod]
    [DataRow("port")]
    [DataRow("scheme")]
    [DataRow("host")]
    [DataRow("proxy")]
    public async Task SessionOfTheRun_AnotherServerOrRoute_IsNotResumed(string changed)
    {
        using ResumptionFixture fixture = new();
        TlsSessionPeer other = changed switch
        {
            "port" => ServerPeer with { Port = 8443 },
            "scheme" => ServerPeer with { Scheme = "https-proxy" },
            "host" => ServerPeer with { Host = "other.example" },
            _ => ServerPeer with { Route = "Http proxy.example:3128" },
        };

        bool there = await ResumesInTheRunAsync(fixture, fixture.WithCaFile, ServerPeer, fixture.WithCaFile, other);
        bool back = await ResumesInTheRunAsync(fixture, fixture.WithCaFile, other, fixture.WithCaFile, ServerPeer);

        Diagnostics.Act("resumed there, back", (there, back));
        Assert.IsFalse(there);
        Assert.IsFalse(back);
    }

    [TestMethod]
    [DataRow("-k added")]
    [DataRow("-k taken away")]
    [DataRow("pin added")]
    [DataRow("revocation list added")]
    [DataRow("another CA file")]
    [DataRow("ciphers")]
    [DataRow("curves")]
    [DataRow("lowest version")]
    public async Task SessionOfTheRun_AnotherSetting_IsNotResumed(string changed)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions insecure = new(Insecure: true);
        var (first, second) = changed switch
        {
            "-k added" => (fixture.WithCaFile, insecure),
            "-k taken away" => (insecure, fixture.WithCaFile),
            "pin added" => (fixture.WithCaFile, fixture.WithCaFile with { PinnedPublicKey = fixture.LeafPin }),
            "revocation list added" => (fixture.WithCaFile, fixture.WithCaFile with { CertificateRevocationListFile = fixture.WriteRevocationList("crl.pem") }),
            "another CA file" => (fixture.WithCaFile, fixture.WithCaFile with { CaCertificateFile = WriteFile("same-ca.pem", fixture.Pki.Ca.ExportCertificatePem()) }),
            "ciphers" => (fixture.WithCaFile, fixture.WithCaFile with { Tls13Ciphers = "TLS_AES_128_GCM_SHA256" }),
            "curves" => (fixture.WithCaFile, fixture.WithCaFile with { Curves = "X25519" }),
            _ => (fixture.WithCaFile, fixture.WithCaFile with { MinimumVersion = TlsVersion.Tls13 }),
        };

        bool isResumed = await ResumesInTheRunAsync(fixture, first, ServerPeer, second, ServerPeer);

        Diagnostics.Assert("resumed", false, isResumed);
        Assert.IsFalse(isResumed);
    }

    // curl 8.24.0 resumes over another --connect-to destination while it verifies the server, and not under -k (measured).
    [TestMethod]
    [DataRow(false, true)]
    [DataRow(true, false)]
    public async Task SessionOfTheRun_DialledAtAnotherHost_IsResumedOnlyWhileTheServerIsVerified(bool insecure, bool expected)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = insecure ? new TlsClientOptions(Insecure: true) : fixture.WithCaFile;

        bool isResumed = await ResumesInTheRunAsync(fixture, options, ServerPeer, options, ServerPeer with { DialledInstead = "other.example:9443" });

        Diagnostics.Assert("resumed", expected, isResumed);
        Assert.AreEqual(expected, isResumed);
    }

    [TestMethod]
    public async Task SessionOfTheRun_ConnectionWhoseServerIsNotKnown_NeitherKeepsNorOffersOne()
    {
        using ResumptionFixture fixture = new();
        TlsSessionCache sessions = new(TimeProvider.System);

        await ReceiveSessionAsync(fixture, fixture.WithCaFile, peer: null, sessions);

        Assert.AreEqual(string.Empty, sessions.Export());
        Assert.IsFalse(await ResumesInTheRunAsync(fixture, fixture.WithCaFile, ServerPeer, fixture.WithCaFile, second: null));
    }

    // curl offers no session of its cache under --cert-status: a resumed handshake carries no certificate status.
    [TestMethod]
    public async Task SessionOfTheRun_UnderCertStatus_IsNotOffered()
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = fixture.WithCaFile with { RequireCertificateStatus = true };
        byte[] preSharedKey = RandomNumberGenerator.GetBytes(32);
        TlsSessionCache sessions = new(TimeProvider.System);
        sessions.Add(
            TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options),
            EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0) with { PeerCertificate = fixture.Pki.Leaf.RawData });
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };

        await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server);

        Diagnostics.Assert("resumed", false, server.IsResumed);
        Assert.IsFalse(server.IsResumed);
    }

    // curl removes every session of a server whose certificate it refuses.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SessionOfTheRun_ServerRefusedLater_LosesItsSessions(bool isRefusedForItsStatus)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = isRefusedForItsStatus
            ? fixture.WithCaFile with { RequireCertificateStatus = true, SkipRevocationCheck = true }
            : fixture.WithCaFile with { PinnedPublicKey = "sha256//" + Convert.ToBase64String(new byte[32]) };
        TlsSessionCache sessions = new(TimeProvider.System);
        string peerKey = TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options);
        sessions.Add(peerKey, EarlySession(new byte[32], [1], null, maxEarlyDataSize: 0) with { PeerCertificate = fixture.Pki.Leaf.RawData });
        sessions.Add(peerKey, EarlySession(new byte[32], [2], null, maxEarlyDataSize: 0) with { PeerCertificate = fixture.Pki.Leaf.RawData });
        Tls13TestServer server = new(fixture.Pki.LeafCredential);

        var (result, _) = await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server);

        Diagnostics.Act("exit code", result.ExitCode);
        Assert.AreEqual(isRefusedForItsStatus ? CurlExitCode.SslInvalidCertStatus : CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode);
        Assert.AreEqual(string.Empty, sessions.Export());
    }

    // A server that fails the handshake for another reason keeps them: only a refused certificate says anything about it.
    [TestMethod]
    public async Task SessionOfTheRun_HandshakeCutOff_KeepsTheOtherSessions()
    {
        TlsClientOptions options = new(Insecure: true);
        TlsSessionCache sessions = CacheHoldingASessionFor(options);
        sessions.Add(PeerKeyOf(options), EarlySession(new byte[32], [2], null, maxEarlyDataSize: 0));

        await CaptureClientHelloWithSessionsAsync(options, sessions);

        Assert.HasCount(1, sessions.ListSessions());
    }

    // Receives a session on a connection to the first peer, then connects to the second in the same run, to a server that
    // resumes the session when it is offered.
    private static async Task<bool> ResumesInTheRunAsync(ResumptionFixture fixture, TlsClientOptions firstOptions, TlsSessionPeer first, TlsClientOptions secondOptions, TlsSessionPeer? second)
    {
        TlsSessionCache sessions = new(TimeProvider.System);
        var tickets = await ReceiveSessionAsync(fixture, firstOptions, first, sessions);
        Assert.HasCount(1, sessions.ListSessions(), "the first connection's session is held before the run ends");
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = tickets };
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => new Tls13RecordTestServer(serverStream, server).HandshakeAsync());

        var result = await SessionProvider(secondOptions, sessions).AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = second }, CertificateHost, CancellationToken.None);

        await IgnoreServerFailureAsync(serverTask);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        return server.IsResumed;
    }

    // Connects to a server that sends one ticket after its handshake; gives the ticket and its PSK.
    private static async Task<Dictionary<string, byte[]>> ReceiveSessionAsync(ResumptionFixture fixture, TlsClientOptions options, TlsSessionPeer? peer, TlsSessionCache sessions)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        Tls13TestServer server = new(fixture.Pki.LeafCredential);
        Tls13RecordTestServer records = new(serverStream, server);
        var serverTask = Task.Run(async () =>
        {
            await records.HandshakeAsync();
            await records.SendAsync(Curl.Tls.TlsContentType.Handshake, new NewSessionTicket(7200, 0, ControlTicketNonce, ControlTicket, []).Encode());
            await records.SendAsync(Curl.Tls.TlsContentType.ApplicationData, Encoding.ASCII.GetBytes("hello"));
        });
        var result = await SessionProvider(options, sessions).AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = peer }, CertificateHost, CancellationToken.None);
        await serverTask;
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.ReadAsync(new byte[5], CancellationToken.None);
        return new() { [Convert.ToHexString(ControlTicket)] = server.ResumptionPreSharedKey(ControlTicketNonce) };
    }
}
