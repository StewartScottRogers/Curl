using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

using X509CertificateRequest = System.Security.Cryptography.X509Certificates.CertificateRequest;

namespace Curl.Networking;

/// <summary>
/// A session file never makes a certificate check pass (STD-591, ADR-1801): a run that reads the sessions of an earlier
/// one resumes only under the settings that run had, and otherwise makes a full handshake, whose checks all run.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string WrongPin = "sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    [TestMethod]
    public async Task SessionFile_SameSettings_Resumes()
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = fixture.WithCaFile with { CertificateRevocationListFile = fixture.WriteRevocationList("crl.pem"), PinnedPublicKey = fixture.LeafPin };

        var (result, isResumed) = await ResumeFromFileAsync(fixture, options, options);

        Diagnostics.Act("exit code, resumed", (result.ExitCode, isResumed));
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        Assert.IsTrue(isResumed);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SessionFile_ThenAWrongPin_IsRefusedWithExit90(bool insecure)
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = insecure ? new TlsClientOptions(Insecure: true) : fixture.WithCaFile;

        var (result, isResumed) = await ResumeFromFileAsync(fixture, options, options with { PinnedPublicKey = WrongPin });

        Diagnostics.Act("exit code, resumed", (result.ExitCode, isResumed));
        Assert.IsFalse(isResumed);
        Assert.AreEqual(CurlExitCode.SslPinnedPubKeyNotMatch, result.ExitCode);
    }

    [TestMethod]
    public async Task SessionFile_ThenARevocationListNamingTheServer_IsRefusedWithExit60()
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions revoked = fixture.WithCaFile with { CertificateRevocationListFile = fixture.WriteRevocationList("crl.pem", revokesLeaf: true) };

        var (result, isResumed) = await ResumeFromFileAsync(fixture, fixture.WithCaFile, revoked);

        Diagnostics.Act("exit code, resumed", (result.ExitCode, isResumed));
        Assert.IsFalse(isResumed);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task SessionFile_ThenTheSameRevocationListFileNowNamingTheServer_IsRefusedWithExit60()
    {
        using ResumptionFixture fixture = new();
        TlsClientOptions options = fixture.WithCaFile with { CertificateRevocationListFile = fixture.WriteRevocationList("crl.pem") };

        var (result, isResumed) = await ResumeFromFileAsync(fixture, options, options, betweenRuns: () => fixture.WriteRevocationList("crl.pem", revokesLeaf: true));

        Diagnostics.Act("exit code, resumed", (result.ExitCode, isResumed));
        Assert.IsFalse(isResumed);
        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    [TestMethod]
    public async Task SessionFile_ThenASecurityLevel_MakesAFullHandshake()
    {
        using ResumptionFixture fixture = new();

        var (_, isResumed) = await ResumeFromFileAsync(fixture, fixture.WithCaFile, fixture.WithCaFile with { Ciphers = "DEFAULT@SECLEVEL=3" });

        Diagnostics.Act("resumed", isResumed);
        Assert.IsFalse(isResumed);
    }

    [TestMethod]
    public async Task SessionFile_ServerCertificateExpiredSince_IsNotResumed()
    {
        using ResumptionFixture fixture = new();
        using X509Certificate2 expired = new X509CertificateRequest("CN=localhost", fixture.Pki.LeafKey, HashAlgorithmName.SHA256)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-3), DateTimeOffset.UtcNow.AddDays(-1));

        Assert.IsFalse(await ResumesSessionMadeWithAsync(fixture, fixture.WithCaFile, expired.RawData));
        Assert.IsTrue(await ResumesSessionMadeWithAsync(fixture, fixture.WithCaFile, fixture.Pki.Leaf.RawData), "a session whose certificate is in date");
        Assert.IsTrue(await ResumesSessionMadeWithAsync(fixture, new TlsClientOptions(Insecure: true), expired.RawData), "-k checks no dates");
    }

    [TestMethod]
    public void ServerCertificateIsInDate_ByTheCertificateTheSessionHolds()
    {
        using OcspTestPki pki = new();
        var session = EarlySession(new byte[32], ControlTicket, null, maxEarlyDataSize: 0);
        var held = session with { PeerCertificate = pki.Leaf.RawData };
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Assert.IsTrue(HandBuiltTlsProvider.ServerCertificateIsInDate(held, now));
        Assert.IsFalse(HandBuiltTlsProvider.ServerCertificateIsInDate(held, now.AddDays(-60)), "not yet valid");
        Assert.IsFalse(HandBuiltTlsProvider.ServerCertificateIsInDate(held, now.AddDays(60)), "expired");
        Assert.IsFalse(HandBuiltTlsProvider.ServerCertificateIsInDate(session, now), "no certificate held");
        Assert.IsFalse(HandBuiltTlsProvider.ServerCertificateIsInDate(session with { PeerCertificate = [1, 2, 3] }, now), "not a certificate");
    }

    // One run gets a ticket under the first options and saves its sessions; a second reads them and connects under the
    // other options to a server that resumes that ticket.
    private static async Task<(ConnectResult Result, bool IsResumed)> ResumeFromFileAsync(ResumptionFixture fixture, TlsClientOptions first, TlsClientOptions second, Action? betweenRuns = null)
    {
        TlsSessionCache firstRun = new(TimeProvider.System);
        var control = await ControlConnectionAsync(SessionProvider(first, firstRun), fixture.Pki, ControlLocalEndPoint);
        string file = firstRun.Export();
        Assert.AreNotEqual(string.Empty, file);
        betweenRuns?.Invoke();

        TlsSessionCache secondRun = new(TimeProvider.System);
        Assert.IsEmpty(secondRun.Import(file, "sessions"));
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = control.Tickets };
        var (result, _) = await HandshakeWithTestServerAsync(SessionProvider(second, secondRun), server);
        return (result, server.IsResumed);
    }

    private static async Task<bool> ResumesSessionMadeWithAsync(ResumptionFixture fixture, TlsClientOptions options, byte[] serverCertificate)
    {
        byte[] preSharedKey = RandomNumberGenerator.GetBytes(32);
        TlsSessionCache sessions = new(TimeProvider.System);
        sessions.Track(
            TlsSessionCache.PeerKey(CertificateHost, ServerEndPoint.Port, options),
            () => [EarlySession(preSharedKey, ControlTicket, null, maxEarlyDataSize: 0) with { PeerCertificate = serverCertificate }]);
        _ = sessions.Export();
        Tls13TestServer server = new(fixture.Pki.LeafCredential) { Tickets = new() { [Convert.ToHexString(ControlTicket)] = preSharedKey } };
        await HandshakeWithTestServerAsync(SessionProvider(options, sessions), server);
        return server.IsResumed;
    }

    // A private CA, its server certificate, and a directory holding the CA file and the revocation lists a test writes.
    private sealed class ResumptionFixture : IDisposable
    {
        private readonly string _directory = Directory.CreateTempSubdirectory("curl-resumption-").FullName;

        internal ResumptionFixture()
        {
            string caFile = Path.Combine(_directory, "ca.pem");
            File.WriteAllText(caFile, Pki.Ca.ExportCertificatePem());
            WithCaFile = new TlsClientOptions(CaCertificateFile: caFile);
        }

        internal OcspTestPki Pki { get; } = new();

        internal TlsClientOptions WithCaFile { get; }

        internal string LeafPin => "sha256//" + Convert.ToBase64String(SHA256.HashData(Pki.Leaf.PublicKey.ExportSubjectPublicKeyInfo()));

        internal string WriteRevocationList(string fileName, bool revokesLeaf = false)
        {
            CertificateRevocationListBuilder builder = new();
            if (revokesLeaf)
            {
                builder.AddEntry(Pki.Leaf);
            }

            byte[] list = builder.Build(Pki.Ca, 1, DateTimeOffset.UtcNow.AddDays(7), HashAlgorithmName.SHA256, thisUpdate: DateTimeOffset.UtcNow.AddDays(-1));
            string path = Path.Combine(_directory, fileName);
            File.WriteAllText(path, PemEncoding.WriteString("X509 CRL", list), Encoding.ASCII);
            return path;
        }

        public void Dispose()
        {
            Pki.Dispose();
            Directory.Delete(_directory, recursive: true);
        }
    }
}
