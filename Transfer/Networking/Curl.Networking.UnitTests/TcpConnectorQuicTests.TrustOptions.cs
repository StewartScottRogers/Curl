using System.Net;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// <c>--capath</c>, <c>--cacert</c>, <c>--ca-native</c> and <c>--crlfile</c> over QUIC, measured with curl 8.24.0 <c>--http3-only</c> on Windows
/// (LibreSSL) and Linux (OpenSSL 4.1.1) (BL-7138, ADR-1796).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_WithTheRootInAHashedCaDirectory_Connects(bool matchesSchannelBuild)
    {
        using var pki = new OcspTestPki();
        var directory = HashedDirectoryOf(pki.Ca);

        var (result, events) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateDirectory: directory), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        var trust = (TlsTrustEvent)events.TlsEvents[0];
        Assert.AreEqual(directory, trust.CaCertificateDirectory);
        Assert.IsFalse(trust.UsesWindowsSystemStores);
        Assert.AreEqual(matchesSchannelBuild ? null : SslStreamTlsProvider.OpenSslDefaultCaCertificateFile, trust.CaCertificateFile);
    }

    [TestMethod]
    [DataRow(true, false, DisplayName = "Windows build, a directory without the root")]
    [DataRow(false, false, DisplayName = "OpenSSL build, a directory without the root")]
    [DataRow(true, true, DisplayName = "Windows build, no such directory")]
    [DataRow(false, true, DisplayName = "OpenSSL build, no such directory")]
    public async Task ConnectMultiplexedAsync_WithoutTheRootInTheCaDirectory_FailsWithExit60(bool matchesSchannelBuild, bool missing)
    {
        using var pki = new OcspTestPki();
        using var otherPki = new OcspTestPki();
        var directory = missing ? Path.Combine(_certificateDirectory, "no-such-directory") : HashedDirectoryOf(otherPki.Ca);

        var (result, _) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateDirectory: directory), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
    }

    // curl.se's build trusts what --capath holds in place of the Windows stores: a public server is refused (measured against
    // cloudflare-quic.com with an empty directory).
    [TestMethod]
    public void ReadTrustAnchors_WithTheCaDirectoryAlone_TrustsNothingBesideIt()
    {
        using var pki = new OcspTestPki();
        var verification = new ServerCertificateVerification(new TlsClientOptions(CaCertificateDirectory: HashedDirectoryOf(pki.Ca)), matchesSchannelBuild: false, TimeProvider.System)
        {
            TrustsCaCertificateDirectoryAlone = true,
        };

        var (chainPolicy, anchorsBesideSystemStore, _) = verification.ReadTrustAnchors();

        Assert.AreEqual(X509ChainTrustMode.CustomRootTrust, chainPolicy!.TrustMode);
        Assert.AreEqual(pki.Ca.Thumbprint, chainPolicy.CustomTrustStore.Single().Thumbprint);
        Assert.IsEmpty(anchorsBesideSystemStore);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithCaNativeAndACaDirectoryOnTheWindowsBuild_KeepsTheWindowsStores()
    {
        using var pki = new OcspTestPki();
        var options = new TlsClientOptions(CaCertificateDirectory: HashedDirectoryOf(pki.Ca)) { UsesNativeCaStore = true };

        var (_, events) = await ConnectTrustingAsync(pki, options, matchesSchannelBuild: true);

        Assert.IsTrue(((TlsTrustEvent)events.TlsEvents[0]).UsesWindowsSystemStores);
    }

    // curl reports 1 for any chain it refuses over QUIC, one the Windows stores judged included.
    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_WhenTheSystemStoreDoesNotHoldTheRoot_ReportsVerifyResultOne(bool matchesSchannelBuild)
    {
        using var pki = new OcspTestPki();

        var (result, events) = await ConnectTrustingAsync(pki, new TlsClientOptions(), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual((1L, false), events.VerifyResults[^1]);
    }

    // Linux names CApath: /etc/ssl/certs beside --cacert; Windows has no default directory.
    [TestMethod]
    [DataRow(true, null)]
    [DataRow(false, "/etc/ssl/certs")]
    public async Task ConnectMultiplexedAsync_WithACaCertificateFile_NamesTheBuildsDefaultDirectory(bool matchesSchannelBuild, string? directory)
    {
        using var pki = new OcspTestPki();
        var file = WriteFile("trusted-ca.pem", pki.Ca.ExportCertificatePem());

        var (result, events) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateFile: file), matchesSchannelBuild);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        await result.Connection!.DisposeAsync();
        var trust = (TlsTrustEvent)events.TlsEvents[0];
        Assert.AreEqual(file, trust.CaCertificateFile);
        Assert.AreEqual(directory, trust.CaCertificateDirectory);
    }

    [TestMethod]
    [DataRow(true, null, "error adding trust anchors from locations:  CAfile: {0} CApath: none")]
    [DataRow(true, "certs", "error adding trust anchors from locations:  CAfile: {0} CApath: certs")]
    [DataRow(false, null, "error adding trust anchors from file: {0}")]
    [DataRow(false, "certs", "error adding trust anchors from file: {0}")]
    public async Task ConnectMultiplexedAsync_WithACaCertificateFileHoldingNoCertificate_FailsWithExit77AtEveryAddress(bool matchesSchannelBuild, string? directory, string reasonFormat)
    {
        using var pki = new OcspTestPki();
        var file = WriteFile("no-certificate.pem", "nothing here");

        var (result, events) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateFile: file, CaCertificateDirectory: directory), matchesSchannelBuild, SecondAddress);

        var reason = string.Format(System.Globalization.CultureInfo.InvariantCulture, reasonFormat, file);
        AssertRefusedAtBothAddresses(result, events, CurlExitCode.SslCacertBadfile, reason, "Problem with the SSL CA cert (path? access rights?)");
        Assert.IsTrue(events.TlsEvents.Cast<TlsTrustEvent>().All(trust => trust.TrustAnchorsFailedToLoad));
    }

    [TestMethod]
    [DataRow(true, DisplayName = "Windows build")]
    [DataRow(false, DisplayName = "OpenSSL build")]
    public async Task ConnectMultiplexedAsync_WithARevocationListFileHoldingNoList_FailsWithExit82AtEveryAddress(bool matchesSchannelBuild)
    {
        using var pki = new OcspTestPki();
        var caFile = WriteFile("crl-ca.pem", pki.Ca.ExportCertificatePem());
        var listFile = WriteFile("no-list.pem", "nothing here");

        var (result, events) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateFile: caFile, CertificateRevocationListFile: listFile), matchesSchannelBuild, SecondAddress);

        AssertRefusedAtBothAddresses(result, events, CurlExitCode.SslCrlBadfile, "error loading CRL file: " + listFile, "Failed to load CRL file (path? access rights?, format?)");
        var trust = (TlsTrustEvent)events.TlsEvents[0];
        Assert.IsFalse(trust.TrustAnchorsFailedToLoad);
        Assert.AreEqual(caFile, trust.CaCertificateFile);
        Assert.IsNull(trust.CertificateRevocationListFile);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithACaCertificateBlobHoldingNoCertificateOnTheWindowsBuild_FailsWithExit77()
    {
        using var pki = new OcspTestPki();

        var (result, _) = await ConnectTrustingAsync(pki, new TlsClientOptions(CaCertificateBlob: "nothing here"u8.ToArray()), matchesSchannelBuild: true);

        Assert.AreEqual(CurlExitCode.SslCacertBadfile, result.ExitCode);
    }

    private static void AssertRefusedAtBothAddresses(MultiplexedConnectResult result, RecordingTransferEvents events, CurlExitCode exitCode, string reason, string words)
    {
        Assert.AreEqual(exitCode, result.ExitCode);
        Assert.AreEqual($"Failed to connect to localhost:443 after 0 ms: {words}", result.ErrorMessage);
        Assert.AreEqual(2, events.Info.Count(line => line == reason), string.Join('\n', events.Info));
        Assert.Contains($"QUIC connect to 127.0.0.1 port 443 failed: {words}", events.Info);
        Assert.Contains($"QUIC connect to {SecondAddress} port 443 failed: {words}", events.Info);
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
        Assert.AreEqual((1L, false), events.VerifyResults[^1]);
    }

    private async Task<(MultiplexedConnectResult Result, RecordingTransferEvents Events)> ConnectTrustingAsync(OcspTestPki pki, TlsClientOptions options, bool matchesSchannelBuild, params IPAddress[] furtherAddresses)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => new QuicTestServer { PresentedCertificate = (pki.Leaf.RawData, pki.LeafKey), IssuerCertificates = [pki.Ca.RawData] } };
        var events = new RecordingTransferEvents();

        var result = await ConnectMultiplexedAsync(
            Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild, resolver: new FakeDnsResolver([IPAddress.Loopback, .. furtherAddresses])),
            LocalhostTarget(events));

        ActEvents(events);
        return (result, events);
    }

    private string HashedDirectoryOf(X509Certificate2 certificate)
    {
        var name = Path.Combine("hashed-" + certificate.Thumbprint, OpenSslSubjectNameHash.Of(certificate.SubjectName) + ".0");
        Directory.CreateDirectory(Path.Combine(_certificateDirectory, Path.GetDirectoryName(name)!));
        return Path.GetDirectoryName(WriteFile(name, certificate.ExportCertificatePem()))!;
    }
}
