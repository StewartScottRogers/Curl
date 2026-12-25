using System.Security.Cryptography;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A resumed handshake shows no certificate, so its verify result is the one of the full handshake that made the session, as
/// curl 8.24.0 reports it: <c>20</c> again under <c>-k</c>, <c>0</c> again when the certificate verified (BL-7303).
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [DataRow(true, 20L)]
    [DataRow(false, 0L)]
    public async Task ResumedVerifyResult_OfATls12SessionOfTheRun_IsTheFirstHandshakes(bool insecure, long expected)
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture);
        TlsClientOptions options = insecure ? new(Insecure: true) : fixture.WithCaFile;

        for (var connection = 0; connection < 3; connection++)
        {
            var (isResumed, _, _) = await run.ConnectAsync(options, ServerPeer);

            Assert.AreEqual(connection > 0, isResumed);
            CollectionAssert.AreEqual(new[] { (expected, false) }, run.LatestEvents.VerifyResults);
        }
    }

    [TestMethod]
    public async Task ResumedVerifyResult_InTheSchannelBuild_IsNotReported()
    {
        using ResumptionFixture fixture = new();
        Tls12Run run = new(fixture, matchesSchannelBuild: SchannelBuild);
        await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);

        var (isResumed, _, _) = await run.ConnectAsync(new TlsClientOptions(Insecure: true), ServerPeer);

        Assert.IsTrue(isResumed);
        Assert.IsEmpty(run.LatestEvents.VerifyResults);
    }

    [TestMethod]
    [DataRow(true, 20L)]
    [DataRow(false, 0L)]
    public async Task ResumedVerifyResult_OfATls13SessionReadFromAFile_IsTheFirstHandshakes(bool insecure, long expected)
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
        CollectionAssert.AreEqual(new[] { (expected, false) }, events.VerifyResults);
    }

    [TestMethod]
    public async Task ResumedVerifyResult_OfAnotherConnectionsSession_IsThatConnections()
    {
        using ResumptionFixture fixture = new();
        var provider = SessionProvider(new TlsClientOptions(Insecure: true), new TlsSessionCache(TimeProvider.System));
        ResumingTls12TestServer server = new(fixture.Pki.LeafCredential);
        RecordingTransferEvents events = new();
        var (control, _) = await ConnectResumingAsync(provider, server, sessionSource: null);

        var (_, isResumed) = await ConnectResumingAsync(provider, server, control.Connection, events);

        Assert.IsTrue(isResumed);
        CollectionAssert.AreEqual(new[] { (20L, false) }, events.VerifyResults);
    }

    // A session file can be edited. curl refuses a resumed handshake whose session failed verification; Curl makes a full one.
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, true)]
    public async Task ResumedVerifyResult_ASessionWhoseCertificateFailedVerification_IsOfferedOnlyUnderInsecure(bool insecure, bool expected)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = insecure ? new(Insecure: true) : fixture.WithCaFile;
        byte[] preSharedKey = RandomNumberGenerator.GetBytes(32);
        TlsSessionCache sessions = new(TimeProvider.System);
        sessions.Add(
            TlsSessionCache.PeerKey(CertificateHost, ServerPeer, options),
            EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0) with { PeerCertificate = fixture.Pki.Leaf.RawData, VerifyResult = 20 });
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };

        var (result, _) = await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.AreEqual(expected, server.IsResumed);
    }
}
