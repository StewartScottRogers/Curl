using System.Security.Cryptography;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// A TLS 1.2 session one connection received is offered by the later ones of the same run, as curl 8.24.0 does, under the
/// same conditions as a TLS 1.3 one (BL-7291, ADR-1877).
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    // curl's OpenSSL build takes no TLS 1.2 ticket, so it resumes by session ID; the Schannel build's hello takes one.
    [TestMethod]
    [DataRow(OpenSslBuild, TlsVersion.SystemDefault, "SSL reusing session with ALPN '-'")]
    [DataRow(OpenSslBuild, TlsVersion.Tls12, "SSL reusing session with ALPN '-'")]
    [DataRow(SchannelBuild, TlsVersion.SystemDefault, "")]
    [DataRow(SchannelBuild, TlsVersion.Tls12, "")]
    public async Task Tls12SessionOfTheRun_TheSameServerAndSettingsAgain_IsResumedEachTime(bool matchesSchannelBuild, TlsVersion maximum, string lines)
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture, matchesSchannelBuild: matchesSchannelBuild);
        TlsClientOptions options = new(Insecure: true, MaximumVersion: maximum);

        var first = await run.ConnectAsync(options, ServerPeer);
        var second = await run.ConnectAsync(options, ServerPeer);
        var third = await run.ConnectAsync(options, ServerPeer);

        Diagnostics.Act("handshakes", $"{first} / {second} / {third}");
        Assert.AreEqual((false, 1, string.Empty), first);
        Assert.AreEqual((true, 0, lines), second);
        Assert.AreEqual((true, 0, lines), third);
        Assert.AreEqual(string.Empty, run.Sessions.Export(), "a TLS 1.2 session is never in the file");
    }

    [TestMethod]
    [DataRow("port")]
    [DataRow("proxy")]
    [DataRow("-k added")]
    [DataRow("another CA file")]
    [DataRow("client certificate")]
    [DataRow("pin added")]
    [DataRow("--no-sessionid")]
    public async Task Tls12SessionOfTheRun_AnotherServerRouteOrSetting_IsNotResumed(string changed)
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture);
        TlsSessionPeer peer = changed switch
        {
            "port" => ServerPeer with { Port = 8443 },
            "proxy" => ServerPeer with { Route = "Http proxy.example:3128" },
            _ => ServerPeer,
        };
        TlsClientOptions options = fixture.WithCaFile;
        TlsClientOptions other = changed switch
        {
            "-k added" => new TlsClientOptions(Insecure: true),
            "another CA file" => options with { CaCertificateFile = WriteFile("same-ca.pem", fixture.Pki.Ca.ExportCertificatePem()) },
            "client certificate" => options with { ClientCertificate = WriteFile("client.pem", fixture.Pki.Leaf.ExportCertificatePem() + "\n" + fixture.Pki.LeafKey.ExportPkcs8PrivateKeyPem()) },
            "pin added" => options with { PinnedPublicKey = fixture.LeafPin },
            "--no-sessionid" => options with { NoSessionId = true },
            _ => options,
        };
        await run.ConnectAsync(options, ServerPeer);

        var second = await run.ConnectAsync(other, peer);

        Diagnostics.Act("second handshake", second);
        Assert.AreEqual((false, 1, string.Empty), second);
    }

    // The OpenSSL build judges the pin and the host name once the handshake is over, and the chain inside it: whichever refuses the
    // server, its session is not held, so the next connection makes a full handshake and refuses it again.
    [TestMethod]
    [DataRow("pin", CurlExitCode.SslPinnedPubKeyNotMatch, OpenSslBuild)]
    [DataRow("pin", CurlExitCode.SslPinnedPubKeyNotMatch, SchannelBuild)]
    [DataRow("host name", CurlExitCode.PeerFailedVerification, OpenSslBuild)]
    [DataRow("host name", CurlExitCode.PeerFailedVerification, SchannelBuild)]
    [DataRow("revoked", CurlExitCode.PeerFailedVerification, OpenSslBuild)]
    public async Task Tls12SessionOfTheRun_OfAServerThatWasRefused_IsNotHeld(string refusedFor, CurlExitCode expected, bool matchesSchannelBuild)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = refusedFor switch
        {
            "pin" => fixture.WithCaFile with { PinnedPublicKey = "sha256//" + Convert.ToBase64String(new byte[32]) },
            "revoked" => fixture.WithCaFile with { CertificateRevocationListFile = fixture.WriteRevocationList("crl.pem", revokesLeaf: true) },
            _ => fixture.WithCaFile,
        };
        string host = refusedFor == "host name" ? "other.example" : CertificateHost;
        Tls12Run run = new(fixture, matchesSchannelBuild: matchesSchannelBuild);

        var first = await run.ConnectToRefusedServerAsync(options, host);
        var second = await run.ConnectToRefusedServerAsync(options, host);

        Diagnostics.Act("handshakes", $"{first} / {second}");
        Assert.AreEqual((expected, string.Empty), first);
        Assert.AreEqual((expected, string.Empty), second);
        Assert.IsNull(run.Sessions.FindTls12(TlsSessionCache.PeerKey(host, ServerPeer, options)));
    }

    // curl offers no session of its cache under --cert-status: a resumed handshake carries no certificate status.
    [TestMethod]
    public async Task Tls12SessionOfTheRun_UnderCertStatus_IsNotOffered()
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = fixture.WithCaFile with { RequireCertificateStatus = true };
        TlsSessionCache sessions = new(TimeProvider.System);
        sessions.HoldTls12(
            TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options),
            new HeldTls12Session(new Tls12Session(TlsProtocolVersion.Tls12, 0xc02b, [1], [2], 0, new byte[48], true), fixture.Pki.Leaf.RawData, DateTimeOffset.UtcNow));

        var (_, lines) = await CaptureReusedSessionLinesAsync(SessionProvider(options, sessions));

        Assert.AreEqual(string.Empty, lines);
    }

    // Resuming a session makes it no younger: only a full handshake checks the server's certificate again.
    [TestMethod]
    [DataRow(60, 60, true)]
    [DataRow(7100, 200, false)]
    public async Task Tls12SessionOfTheRun_IsOfferedForTwoHoursFromItsFullHandshake(int secondsToTheSecond, int secondsToTheThird, bool expected)
    {
        using ResumptionFixture fixture = new();
        AdvancingClock clock = new() { Now = DateTimeOffset.UtcNow };
        Tls12Run run = new(fixture, clock);
        await run.ConnectAsync(fixture.WithCaFile, ServerPeer);
        clock.Now += TimeSpan.FromSeconds(secondsToTheSecond);
        var second = await run.ConnectAsync(fixture.WithCaFile, ServerPeer);
        clock.Now += TimeSpan.FromSeconds(secondsToTheThird);

        var third = await run.ConnectAsync(fixture.WithCaFile, ServerPeer);

        Assert.IsTrue(second.IsResumed);
        Assert.AreEqual(expected, third.IsResumed);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public async Task Tls12SessionOfTheRun_WhoseCertificateIsOutOfDate_IsOfferedOnlyUnderInsecure(bool insecure, bool expected)
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture);
        TlsClientOptions options = insecure ? new TlsClientOptions(Insecure: true) : fixture.WithCaFile;
        await run.ConnectAsync(options, ServerPeer);
        string peerKey = TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options);
        using var expired = new X509CertificateRequest("CN=localhost", fixture.Pki.LeafKey, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-3), DateTimeOffset.UtcNow.AddDays(-1));
        run.Sessions.HoldTls12(peerKey, run.Sessions.FindTls12(peerKey)! with { ServerCertificate = expired.RawData });

        var second = await run.ConnectAsync(options, ServerPeer);

        Assert.AreEqual(expected, second.IsResumed);
    }

    // An FTP data connection resumes its control connection's session, not the cache's, which stays as it was.
    [TestMethod]
    public async Task Tls12SessionOfTheRun_ResumedFromAnotherConnection_LeavesTheHeldOneAlone()
    {
        using ResumptionFixture fixture = new();
        TlsSessionCache sessions = new(TimeProvider.System);
        var provider = SessionProvider(fixture.WithCaFile, sessions);
        ResumingTls12TestServer server = new(fixture.Pki.LeafCredential);
        string peerKey = TlsSessionCache.PeerKey(CertificateHost, ServerPeer, fixture.WithCaFile);

        var (control, _) = await ConnectResumingAsync(provider, server, sessionSource: null);
        var held = sessions.FindTls12(peerKey);
        var (data, dataIsResumed) = await ConnectResumingAsync(provider, server, control.Connection);

        Assert.AreEqual(CurlExitCode.Ok, data.ExitCode, data.ErrorMessage);
        Assert.IsTrue(dataIsResumed);
        Assert.HasCount(1, data.PeerCertificates);
        Assert.IsNotNull(held);
        Assert.AreSame(held, sessions.FindTls12(peerKey));
    }

    // Secures a connection that resumes the session of sessionSource, or of itself, as a control connection does.
    private static async Task<(ConnectResult Result, bool IsResumed)> ConnectResumingAsync(HandBuiltTlsProvider provider, ResumingTls12TestServer server, IConnection? sessionSource, RecordingTransferEvents? events = null)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(() => server.HandshakeAsync(serverStream));
        StreamConnection plaintext = new(client, ServerEndPoint) { TlsSessionPeer = ServerPeer };
        var result = await provider.AuthenticateAsClientResumingSessionOfAsync(plaintext, sessionSource ?? plaintext, CertificateHost, events ?? new RecordingTransferEvents(), CancellationToken.None);
        return (result, await serverTask);
    }

    // Starts a handshake that the server cuts off after the ClientHello.
    private static async Task<(ConnectResult Result, string Lines)> CaptureReusedSessionLinesAsync(HandBuiltTlsProvider provider)
    {
        var (client, serverStream) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            await serverStream.ReadExactlyAsync(new byte[5]);
            await serverStream.DisposeAsync();
        });
        RecordingTransferEvents events = new();
        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = ServerPeer }, CertificateHost, events, CancellationToken.None);
        await serverTask;
        return (result, string.Join('|', ReusedSessionLines(events)));
    }

    // One run's session cache and the TLS 1.2 server its connections reach.
    private sealed class Tls12Run(ResumptionFixture fixture, TimeProvider? clock = null, bool matchesSchannelBuild = OpenSslBuild)
    {
        private readonly TimeProvider _clock = clock ?? TimeProvider.System;

        private ResumingTls12TestServer _server = new(fixture.Pki.LeafCredential);

        internal TlsSessionCache Sessions { get; } = new(clock ?? TimeProvider.System);

        // What the latest accepted connection reported.
        internal RecordingTransferEvents LatestEvents { get; private set; } = new();

        // Puts a server in its place that has the same certificate and none of its sessions.
        internal void ForgetSessionsOfTheServer() => _server = new(fixture.Pki.LeafCredential);

        // Whether the server resumed, how many certificates the result names, and curl's reuse lines.
        internal async Task<(bool IsResumed, int CertificateCount, string Lines)> ConnectAsync(TlsClientOptions options, TlsSessionPeer peer)
        {
            var (client, serverStream) = InMemoryDuplexStream.CreatePair();
            var serverTask = Task.Run(() => _server.HandshakeAsync(serverStream));
            RecordingTransferEvents events = new();
            HandBuiltTlsProvider provider = new(options, matchesSchannelBuild, _clock, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance, Sessions);

            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = peer }, CertificateHost, events, CancellationToken.None);

            Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
            LatestEvents = events;
            bool isResumed = await serverTask;
            await result.Connection!.DisposeAsync();
            return (isResumed, result.PeerCertificates.Count, string.Join('|', ReusedSessionLines(events)));
        }

        // The server's end is let fail: a client that refuses the chain breaks the handshake off.
        internal async Task<(CurlExitCode ExitCode, string Lines)> ConnectToRefusedServerAsync(TlsClientOptions options, string host)
        {
            var (client, serverStream) = InMemoryDuplexStream.CreatePair();
            Task serverTask = Task.Run(() => _server.HandshakeAsync(serverStream));
            RecordingTransferEvents events = new();
            HandBuiltTlsProvider provider = new(options, matchesSchannelBuild, _clock, new FakeClientCertificateStore(), SystemTlsRandomSource.Instance, Sessions);

            var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint) { TlsSessionPeer = ServerPeer }, host, events, CancellationToken.None);

            await serverTask.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            return (result.ExitCode, string.Join('|', ReusedSessionLines(events)));
        }
    }

    private sealed class AdvancingClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
