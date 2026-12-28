using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Quic;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// <see cref="QuicDialer" /> with <c>--cert</c>, <c>--ciphers</c> and <c>--tls13-ciphers</c>, and
/// the OpenSSL build's ClientHello (ADR-0290, ADR-0140): the handshake runs against the in-memory
/// server, which records the ClientHello and any certificate the client presents.
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    private static readonly ECDsa s_clientKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private static readonly X509Certificate2 s_clientCertificate =
        new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=Curl QUIC Client", s_clientKey, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

    private readonly string _certificateDirectory = Path.Combine(Path.GetTempPath(), $"bl847-{Guid.NewGuid():N}");

    private void DeleteCertificateFiles()
    {
        if (Directory.Exists(_certificateDirectory))
        {
            Directory.Delete(_certificateDirectory, recursive: true);
        }
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithCertWhenTheServerAsksForOne_PresentsTheCertificate()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(requestClientCertificate: true) };
        var options = new TlsClientOptions(
            Insecure: true,
            ClientCertificate: WriteFile("client.pem", s_clientCertificate.ExportCertificatePem()),
            PrivateKey: WriteFile("key.pem", s_clientKey.ExportPkcs8PrivateKeyPem()));
        Diagnostics.Arrange("client certificate", "client.pem with key.pem, server asks for one");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var presented = opener.Opened.Single().Server!.Tls!.ClientCertificate!.CertificateList.Single();
        Diagnostics.Diff("presented certificate", s_clientCertificate.RawData, presented.CertificateData);
        CollectionAssert.AreEqual(s_clientCertificate.RawData, presented.CertificateData);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuildWithCertInACertificateFile_PresentsTheCertificate()
    {
        // curl.se's LibreSSL build reads --cert as OpenSSL does, keeping a drive letter's colon.
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(requestClientCertificate: true) };
        var file = WriteFile("both.pem", s_clientCertificate.ExportCertificatePem() + "\n" + s_clientKey.ExportPkcs8PrivateKeyPem());
        var options = new TlsClientOptions(Insecure: true, ClientCertificate: file);
        Diagnostics.Arrange("client certificate", "both.pem holding certificate and key, Schannel build");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: true), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var presented = opener.Opened.Single().Server!.Tls!.ClientCertificate!.CertificateList.Single();
        Diagnostics.Diff("presented certificate", s_clientCertificate.RawData, presented.CertificateData);
        CollectionAssert.AreEqual(s_clientCertificate.RawData, presented.CertificateData);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithACertFileThatDoesNotExist_FailsWithExit58BeforeOpeningAChannel()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, ClientCertificate: Escaped(Path.Combine(_certificateDirectory, "missing.pem")));
        Diagnostics.Arrange("client certificate", "missing.pem, which does not exist");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.SslCertProblem, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslCertProblem, result.ExitCode);
        Assert.AreEqual("Failed to connect to quic.test:443 after 0 ms: Problem with the local SSL certificate", result.ErrorMessage);
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    [DataRow(false, CurlExitCode.SslCertProblem, DisplayName = "OpenSSL build: refused at security level 2, whatever --ciphers says")]
    [DataRow(true, CurlExitCode.Ok, DisplayName = "Windows build, whose QUIC runs on LibreSSL: accepted")]
    public async Task ConnectMultiplexedAsync_WithA1024BitCert_IsRefusedByTheOpenSslBuildAlone(bool matchesSchannelBuild, CurlExitCode expected)
    {
        // curl 8.24.0 --http3-only --cert r1024.pem --ciphers DEFAULT@SECLEVEL=0 (OpenSSL 4.1.1): exit 58 with these -v lines (ADR-1734).
        using var key = System.Security.Cryptography.RSA.Create(1024);
        using var certificate = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=weak", key, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var file = WriteFile("weak.pem", certificate.ExportCertificatePem() + "\n" + key.ExportPkcs8PrivateKeyPem());
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, ClientCertificate: file, Ciphers: "DEFAULT@SECLEVEL=0");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild), Target(events), writesErrorMessage: false);

        ActEvents(events);
        Assert.AreEqual(expected, result.ExitCode, result.ErrorMessage);
        if (result.Connection is { } connection)
        {
            await connection.DisposeAsync();
            return;
        }

        CollectionAssert.IsSubsetOf(
            new[]
            {
                $"could not load PEM client certificate from {file}, OpenSSL error error:0A00018F:SSL routines::ee key too small, (no key found, wrong passphrase, or wrong file format?)",
                "QUIC connect to 127.0.0.1 port 443 failed: Problem with the local SSL certificate",
                "Failed to connect to quic.test:443 after 0 ms: Problem with the local SSL certificate",
            },
            events.Info);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithACertFileThatDoesNotExistAndTwoAddresses_TriesBothAndWritesOneFailedToConnectLine()
    {
        // It fails at every address alike, and curl 8.24.0 tries them all the same (measured, BL-7283).
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, ClientCertificate: Escaped(Path.Combine(_certificateDirectory, "missing.pem")));
        var connector = Connector(
            opener,
            new ManualTimeProvider(),
            options,
            matchesSchannelBuild: false,
            resolver: new FakeDnsResolver(System.Net.IPAddress.Loopback, System.Net.IPAddress.Parse("127.0.0.2")));
        Diagnostics.Arrange("resolver addresses", "127.0.0.1, 127.0.0.2");

        var result = await ConnectMultiplexedAsync(connector, Target(events), writesErrorMessage: false);

        ActEvents(events);
        Diagnostics.Assert("exit code", CurlExitCode.SslCertProblem, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslCertProblem, result.ExitCode);
        Assert.Contains("  Trying 127.0.0.2:443...", events.Info);
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithTls13Ciphers_OffersOnlyTheSuitesItNames()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(cipherSuite: 0x1302) };
        var options = new TlsClientOptions(Insecure: true, Tls13Ciphers: "TLS_AES_256_GCM_SHA384:TLS_CHACHA20_POLY1305_SHA256");
        Diagnostics.Arrange("tls13 ciphers", options.Tls13Ciphers);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        ActCipherSuites(opener);
        CollectionAssert.AreEqual(new ushort[] { 0x1302, 0x1303 }, opener.Opened.Single().Server!.Tls!.ClientHello!.CipherSuites.ToArray());
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuildWithCiphers_OffersTheDefaultTls13SuitesRatherThanRefusing()
    {
        // The Schannel build refuses --ciphers over TCP; curl.se's LibreSSL build, which dials QUIC, does not.
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Ciphers: "ECDHE-RSA-AES128-GCM-SHA256");
        Diagnostics.Arrange("ciphers", options.Ciphers);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: true), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        ActCipherSuites(opener);
        CollectionAssert.AreEqual(new ushort[] { 0x1302, 0x1303, 0x1301, 0x00ff }, opener.Opened.Single().Server!.Tls!.ClientHello!.CipherSuites.ToArray());
    }

    [TestMethod]
    [DataRow("NO-SUCH-SUITE", DisplayName = "no suite it knows")]
    [DataRow("TLS_AES_128_CCM_8_SHA256", DisplayName = "only a suite QUIC cannot protect packets with")]
    public async Task ConnectMultiplexedAsync_WithTls13CiphersThatLeaveNoSuite_FailsWithExit59AndTheHandBuiltProvidersMessage(string tls13Ciphers)
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, Tls13Ciphers: tls13Ciphers);
        Diagnostics.Arrange("tls13 ciphers", tls13Ciphers);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false, new FakeDnsResolver(IPAddress.Loopback, SecondAddress)), Target(events));

        Diagnostics.Assert("exit code", CurlExitCode.SslCipher, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslCipher, result.ExitCode);
        // curl 8.23.0 (STD-428): the QUIC connection filter reports it, so only the verbose lines carry the OpenSSL wording.
        Assert.AreEqual("Failed to connect to quic.test:443 after 0 ms: Could not use specified SSL cipher", result.ErrorMessage);
        // curl 8.24.0 tries every address, though each is refused the same way (measured, BL-7283).
        Assert.Contains("QUIC connect to 127.0.0.2 port 443 failed: Could not use specified SSL cipher", events.Info);
        Assert.AreEqual(1, events.Info.Count(IsFailedToConnectLine));
        Assert.IsEmpty(opener.Opened);
        Assert.IsEmpty(events.TlsEvents);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_WithAnEngineInTheOpenSslBuild_FailsWithoutSendingAnything()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Engine: "dynamic");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target(new RecordingTransferEvents()));

        Assert.AreEqual(CurlExitCode.SslEngineInitFailed, result.ExitCode);
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    [DataRow("B-571", false)]
    [DataRow("X25519:secp160r1", true)]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuildWithACurveLibreSslCannotShare_FailsWithExit55AsCurlDoes(string curves, bool withCertificate)
    {
        // curl 8.24.0's Windows build, --http3-only (measured, BL-7330): the hello fails to be written, so nothing is sent.
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var events = new RecordingTransferEvents();
        var options = new TlsClientOptions(Insecure: true, Curves: curves);
        if (withCertificate)
        {
            options = options with
            {
                ClientCertificate = WriteFile("client.pem", s_clientCertificate.ExportCertificatePem()),
                PrivateKey = WriteFile("key.pem", s_clientKey.ExportPkcs8PrivateKeyPem()),
            };
        }

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: true), Target(events));

        Assert.AreEqual(CurlExitCode.SendError, result.ExitCode);
        Assert.AreEqual("Failed to connect to quic.test:443 after 0 ms: Failed sending data to the peer", result.ErrorMessage);
        Assert.Contains("ngtcp2_conn_writev_stream returned error: ERR_CALLBACK_FAILURE", events.Info);
        Assert.Contains("QUIC connect to 127.0.0.1 port 443 failed: Failed sending data to the peer", events.Info);
        Assert.IsEmpty(opener.Opened);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuildWithAThirdCurveLibreSslCannotShare_OffersItAndConnects()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        var options = new TlsClientOptions(Insecure: true, Curves: "X25519:brainpoolP256r1:B-571");

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: true), Target());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        var groups = hello.Extensions.Single(extension => extension.Type == TlsExtensionType.SupportedGroups);
        CollectionAssert.AreEqual(SupportedGroupsExtension.Encode([0x001d, 0x001a, 0x000e]).Data, groups.Data);
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheOpenSslBuild_SendsTheOpenSslProfilesTls13ClientHello()
    {
        // ADR-0291: the order and extensions BL-957 measured from Fedora's curl 8.18.0 (OpenSSL
        // 3.5.7, ngtcp2 1.22.1) - quic_transport_parameters first, the profile's TLS 1.2
        // extensions kept, supported_versions TLS 1.3 only - over ClientHelloProfile.OpenSsl's lists.
        var profile = ClientHelloProfile.OpenSsl;
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        Diagnostics.Arrange("Schannel build", false);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), matchesSchannelBuild: false), Target());

        Diagnostics.Assert("exit code", CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        Diagnostics.Act("extensions", string.Join(", ", hello.Extensions.Select(extension => extension.Type)));
        Assert.IsEmpty(hello.LegacySessionId);
        CollectionAssert.AreEqual(new ushort[] { 0x1302, 0x1303, 0x1301 }, hello.CipherSuites.ToArray());
        CollectionAssert.AreEqual(
            new[]
            {
                TlsExtensionType.QuicTransportParameters, TlsExtensionType.ServerName, TlsExtensionType.EcPointFormats,
                TlsExtensionType.SupportedGroups, TlsExtensionType.ApplicationLayerProtocolNegotiation, TlsExtensionType.EncryptThenMac,
                TlsExtensionType.ExtendedMasterSecret, TlsExtensionType.PostHandshakeAuth, TlsExtensionType.SignatureAlgorithms,
                TlsExtensionType.SupportedVersions, TlsExtensionType.PskKeyExchangeModes, TlsExtensionType.KeyShare,
                TlsExtensionType.CompressCertificate,
            },
            hello.Extensions.Select(extension => extension.Type).ToArray());
        CollectionAssert.AreEqual(new byte[] { 0x02, 0x03, 0x04 }, Data(hello, TlsExtensionType.SupportedVersions));
        CollectionAssert.AreEqual(new byte[] { 0x03, 0x00, 0x01, 0x02 }, Data(hello, TlsExtensionType.EcPointFormats));
        CollectionAssert.AreEqual(SupportedGroupsExtension.Encode(profile.SupportedGroups).Data, Data(hello, TlsExtensionType.SupportedGroups));
        CollectionAssert.AreEqual(PskKeyExchangeModesExtension.Encode(profile.PskKeyExchangeModes).Data, Data(hello, TlsExtensionType.PskKeyExchangeModes));
        CollectionAssert.AreEqual(CompressCertificateExtension.Encode(profile.CertificateCompressionAlgorithms).Data, Data(hello, TlsExtensionType.CompressCertificate));
        CollectionAssert.AreEqual(ApplicationLayerProtocolNegotiationExtension.Encode(["h3", "h3-29"]).Data, Data(hello, TlsExtensionType.ApplicationLayerProtocolNegotiation));
        CollectionAssert.AreEqual(
            profile.KeyShareGroups.ToArray(),
            KeyShareExtension.DecodeClientShares(Data(hello, TlsExtensionType.KeyShare)).Value!.Select(share => share.Group).ToArray());
        var expectedSchemes = profile.SignatureAlgorithms.Where(scheme => scheme is not (0x0303 or 0x0301 or 0x0302 or 0x0402 or 0x0502 or 0x0602)).ToArray();
        CollectionAssert.AreEqual(SignatureAlgorithmsExtension.Encode(expectedSchemes).Data, Data(hello, TlsExtensionType.SignatureAlgorithms));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_InTheWindowsBuild_SendsCurlSesLibreSslClientHello()
    {
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };
        Diagnostics.Arrange("Schannel build", true);

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), matchesSchannelBuild: true), Target());

        await using var connection = result.Connection!;
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        Diagnostics.Act("extensions", string.Join(", ", hello.Extensions.Select(extension => extension.Type)));
        Diagnostics.Assert("extension count", QuicClientSettings.CreateLibreSslTlsSettings("quic.test").ExtensionOrder.Count(), hello.Extensions.Count());
        CollectionAssert.AreEqual(
            QuicClientSettings.CreateLibreSslTlsSettings("quic.test").ExtensionOrder.ToArray(),
            hello.Extensions.Select(extension => extension.Type).ToArray());

        // Measured with curl 8.24.0 on Windows (LibreSSL): the rsa_pss_pss schemes are offered too (BL-7260).
        Assert.AreEqual("00180806080b060106030805080a050105030804080904010403", Convert.ToHexStringLower(Data(hello, TlsExtensionType.SignatureAlgorithms)));

        // And so is X25519MLKEM768, first and with a key share of its own (BL-7322).
        Assert.AreEqual("000a11ec001d001700180019", Convert.ToHexStringLower(Data(hello, TlsExtensionType.SupportedGroups)));
        Assert.AreEqual("11ec:1216 001d:32", KeyShares(hello));
    }

    private void ActCipherSuites(QuicServerChannelOpener opener) =>
        Diagnostics.Act("offered cipher suites", string.Join(", ", opener.Opened.Single().Server!.Tls!.ClientHello!.CipherSuites.ToArray().Select(suite => $"0x{suite:x4}")));

    // Each key share's group and length.
    private static string KeyShares(ClientHello hello) =>
        string.Join(' ', KeyShareExtension.DecodeClientShares(Data(hello, TlsExtensionType.KeyShare)).Value!.Select(share => $"{share.Group:x4}:{share.KeyExchange.Length}"));

    private static byte[] Data(ClientHello hello, TlsExtensionType type) => hello.Extensions.Single(extension => extension.Type == type).Data;

    // The OpenSSL build splits --cert at an unescaped colon, so a Windows path's drive letter is escaped.
    private static string Escaped(string path) => path.Replace(":", @"\:", StringComparison.Ordinal);

    private string WriteFile(string fileName, string content)
    {
        Directory.CreateDirectory(_certificateDirectory);
        var path = Path.Combine(_certificateDirectory, fileName);
        File.WriteAllText(path, content);
        return path;
    }
}
