using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What the Schannel build's hand-built client offers when an administrator has turned parts of Windows' TLS off (BL-7590,
/// ADR-2042), as <c>SslStream</c> and curl do by running on Schannel.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string AllSuites = "1302 1301 c02c c02b c030 c02f c024 c023 c028 c027 c00a c009 c014 c013 009d 009c 003d 003c 0035 002f";

    private const string NoVersionLeft =
        "schannel: AcquireCredentialsHandle failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    private const string NoSuiteLeft =
        "schannel: initial InitializeSecurityContext failed: SEC_E_ALGORITHM_MISMATCH (0x80090331) - The client and server cannot communicate, because they do not possess a common algorithm.";

    // The lists as Windows 11 has them by default.
    private static readonly WindowsTlsPolicy DefaultWindows = new()
    {
        CipherSuites =
        [
            "TLS_AES_256_GCM_SHA384", "TLS_AES_128_GCM_SHA256", "TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384", "TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256",
            "TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384", "TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256", "TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA384",
            "TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA256", "TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA384", "TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA256",
            "TLS_ECDHE_ECDSA_WITH_AES_256_CBC_SHA", "TLS_ECDHE_ECDSA_WITH_AES_128_CBC_SHA", "TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA",
            "TLS_ECDHE_RSA_WITH_AES_128_CBC_SHA", "TLS_RSA_WITH_AES_256_GCM_SHA384", "TLS_RSA_WITH_AES_128_GCM_SHA256", "TLS_RSA_WITH_AES_256_CBC_SHA256",
            "TLS_RSA_WITH_AES_128_CBC_SHA256", "TLS_RSA_WITH_AES_256_CBC_SHA", "TLS_RSA_WITH_AES_128_CBC_SHA", "TLS_RSA_WITH_NULL_SHA256",
            "TLS_PSK_WITH_AES_256_GCM_SHA384",
        ],
        Groups = ["curve25519", "NistP256", "NistP384"],
        SignatureAlgorithms =
        [
            "RSAE-PSS/SHA256", "RSAE-PSS/SHA384", "RSAE-PSS/SHA512", "RSA/SHA256", "RSA/SHA384", "RSA/SHA1",
            "ECDSA/SHA256", "ECDSA/SHA384", "ECDSA/SHA1", "DSA/SHA1", "RSA/SHA512", "ECDSA/SHA512",
        ],
    };

    [TestMethod]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.SystemDefault)]
    [DataRow(TlsVersion.Tls10, TlsVersion.SystemDefault)]
    [DataRow(TlsVersion.Tls13, TlsVersion.Tls13)]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.Tls11)]
    public async Task AuthenticateAsClientAsync_WindowsDefaultLists_SendsTheHelloItSendsWithoutLists(TlsVersion minimum, TlsVersion maximum)
    {
        var options = new TlsClientOptions { MinimumVersion = minimum, MaximumVersion = maximum };

        var expected = DecodeClientHello(await CaptureClientHelloAsync(options, SchannelBuild, ProfileHost, Http11));
        var actual = DecodeClientHello(await CaptureClientHelloAsync(options, SchannelBuild, ProfileHost, Http11, windowsPolicy: DefaultWindows));

        CollectionAssert.AreEqual(expected.CipherSuites.ToArray(), actual.CipherSuites.ToArray());
        CollectionAssert.AreEqual(ExtensionTypes(expected), ExtensionTypes(actual));
        foreach (var type in ExtensionTypes(expected).Where(type => type != TlsExtensionType.KeyShare))
        {
            CollectionAssert.AreEqual(ExtensionData(expected, type), ExtensionData(actual, type), type.ToString());
        }

        Assert.AreSame(options, Provider(options, SchannelBuild, windowsPolicy: DefaultWindows).Options);
    }

    [TestMethod]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.SystemDefault, new[] { TlsVersion.Tls13 }, "")]
    [DataRow(TlsVersion.SystemDefault, TlsVersion.SystemDefault, new[] { TlsVersion.Tls12 }, "0304")]
    [DataRow(TlsVersion.Tls10, TlsVersion.SystemDefault, new[] { TlsVersion.Tls10 }, "0304 0303 0302")]
    [DataRow(TlsVersion.Tls10, TlsVersion.SystemDefault, new[] { TlsVersion.Tls12 }, "0304")]
    public async Task AuthenticateAsClientAsync_AVersionTurnedOff_IsNotOffered(TlsVersion minimum, TlsVersion maximum, TlsVersion[] off, string offered)
    {
        var options = new TlsClientOptions { MinimumVersion = minimum, MaximumVersion = maximum };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, SchannelBuild, ProfileHost, Http11, windowsPolicy: DefaultWindows with { DisabledVersions = off }));

        var versions = hello.Extensions.SingleOrDefault(extension => extension.Type == TlsExtensionType.SupportedVersions)?.Data;
        Assert.AreEqual(offered, versions is null ? string.Empty : Hexadecimal(versions[1..].Chunk(2).Select(pair => (ushort)((pair[0] << 8) | pair[1]))));
        Assert.AreEqual(offered.Contains("0304", StringComparison.Ordinal), hello.CipherSuites.Contains((ushort)0x1302));
        Assert.AreEqual(offered != "0304", hello.CipherSuites.Contains((ushort)0xc030));
    }

    [TestMethod]
    [DataRow(new[] { "TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256", "TLS_AES_256_GCM_SHA384" }, "1302 c02f")]
    [DataRow(new[] { "TLS_ECDHE_RSA_WITH_AES_256_CBC_SHA384_P384", "tls_ecdhe_rsa_with_aes_256_cbc_sha384_p256", "TLS_RSA_WITH_RC4_128_SHA" }, "c028")]
    [DataRow(new[] { "TLS_AES_128_GCM_SHA256" }, "1301")]
    public async Task AuthenticateAsClientAsync_ASuiteList_IsAllThatIsOffered(string[] list, string offered)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: DefaultWindows with { CipherSuites = list }));

        Assert.AreEqual(offered, Hexadecimal(hello.CipherSuites));
    }

    [TestMethod]
    [DataRow(new[] { "NistP384", "curve25519" }, false, "0018 001d", "0018 001d")]
    [DataRow(new[] { "nistP521", "secP521r1", "secP160r1" }, false, "0019", "0019")]
    [DataRow(new[] { "x25519_mlkem768", "nistP256" }, false, "11ec 0017", "11ec 0017")]
    [DataRow(new[] { "curve25519", "NistP256", "NistP384" }, true, "0017 0018", "0017 0018")]
    public async Task AuthenticateAsClientAsync_AGroupList_IsAllThatIsOffered(string[] list, bool fips, string groups, string keyShares)
    {
        var policy = DefaultWindows with { Groups = list, AllowsOnlyFipsGroups = fips };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: policy));

        Assert.AreEqual(groups, Hexadecimal(SupportedGroupsExtension.Decode(ExtensionData(hello, TlsExtensionType.SupportedGroups)).Value));
        Assert.AreEqual(keyShares, Hexadecimal(KeySharesOf(hello).Select(share => share.Group)));
        Assert.AreEqual(AllSuites, Hexadecimal(hello.CipherSuites));
    }

    // A group TLS 1.3 has no key share for leaves TLS 1.2; one TLS 1.2 does not know leaves it only RSA key exchange.
    [TestMethod]
    [DataRow("brainpoolP256r1", "c02c c02b c030 c02f c024 c023 c028 c027 c00a c009 c014 c013 009d 009c 003d 003c 0035 002f")]
    [DataRow("mlkem768", "1302 1301 009d 009c 003d 003c 0035 002f")]
    [DataRow("secP160r1", "009d 009c 003d 003c 0035 002f")]
    public async Task AuthenticateAsClientAsync_GroupsThatSomeSuitesCannotUse_LeaveThoseSuitesOut(string group, string offered)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: DefaultWindows with { Groups = [group] }));

        Assert.AreEqual(offered, Hexadecimal(hello.CipherSuites));
    }

    [TestMethod]
    [DataRow(new[] { "RSA/SHA512", "RSAE-PSS/SHA256" }, "0601 0804", "1302 1301 c030 c02f c028 c027 c014 c013 009d 009c 003d 003c 0035 002f")]
    [DataRow(new[] { "RSA/SHA256" }, "0401", "c030 c02f c028 c027 c014 c013 009d 009c 003d 003c 0035 002f")]
    public async Task AuthenticateAsClientAsync_ASignatureList_IsAllThatIsOffered(string[] list, string schemes, string suites)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: DefaultWindows with { SignatureAlgorithms = list }));

        Assert.AreEqual(schemes, Hexadecimal(SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value));
        Assert.AreEqual(suites, Hexadecimal(hello.CipherSuites));
    }

    [TestMethod]
    [DataRow(@"Ciphers\AES 128/128", "1302 c02c c030 c024 c028 c00a c014 009d 003d 0035")]
    [DataRow(@"Ciphers\AES 256/256", "1301 c02b c02f c023 c027 c009 c013 009c 003c 002f")]
    [DataRow(@"Hashes\SHA", "1302 1301 c02c c02b c030 c02f c024 c023 c028 c027 009d 009c 003d 003c")]
    [DataRow(@"Hashes\SHA256", "1302 c02c c030 c024 c028 c00a c009 c014 c013 009d 0035 002f")]
    [DataRow(@"Hashes\SHA384", "1301 c02b c02f c023 c027 c00a c009 c014 c013 009c 003d 003c 0035 002f")]
    [DataRow(@"KeyExchangeAlgorithms\ECDH", "009d 009c 003d 003c 0035 002f")]
    [DataRow(@"KeyExchangeAlgorithms\PKCS", "1302 1301 c02c c02b c030 c02f c024 c023 c028 c027 c00a c009 c014 c013")]
    public async Task AuthenticateAsClientAsync_AnAlgorithmTurnedOff_TakesItsSuitesOut(string algorithm, string offered)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(), SchannelBuild, ProfileHost, Http11, windowsPolicy: new WindowsTlsPolicy { DisabledAlgorithms = [algorithm] }));

        Assert.AreEqual(offered, Hexadecimal(hello.CipherSuites));
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_ACipherListUnderASuiteList_OffersWhatBothAllow()
    {
        var policy = DefaultWindows with { CipherSuites = ["TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384", "TLS_RSA_WITH_AES_128_CBC_SHA"] };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(Ciphers: "CALG_AES_128"), SchannelBuild, ProfileHost, Http11, windowsPolicy: policy));

        Assert.AreEqual("002f", Hexadecimal(hello.CipherSuites));
    }

    public static IEnumerable<object?[]> NothingLeft =>
    [
        [null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, new WindowsTlsPolicy { DisabledVersions = [TlsVersion.Tls12, TlsVersion.Tls13] }, NoVersionLeft],
        [null, TlsVersion.Tls13, TlsVersion.SystemDefault, new WindowsTlsPolicy { DisabledVersions = [TlsVersion.Tls13] }, NoVersionLeft],
        [null, TlsVersion.SystemDefault, TlsVersion.Tls11, new WindowsTlsPolicy { DisabledVersions = [TlsVersion.Tls11] }, NoVersionLeft],
        ["CALG_AES_128", TlsVersion.SystemDefault, TlsVersion.SystemDefault, new WindowsTlsPolicy { DisabledVersions = [TlsVersion.Tls12] }, NoVersionLeft],
        [null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, new WindowsTlsPolicy { CipherSuites = [] }, NoSuiteLeft],
        [null, TlsVersion.Tls13, TlsVersion.SystemDefault, new WindowsTlsPolicy { CipherSuites = ["TLS_RSA_WITH_AES_128_CBC_SHA"] }, NoSuiteLeft],
        [null, TlsVersion.Tls13, TlsVersion.SystemDefault, new WindowsTlsPolicy { Groups = [] }, NoSuiteLeft],
        [null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, new WindowsTlsPolicy { SignatureAlgorithms = [] }, NoSuiteLeft],
    ];

    [TestMethod]
    [DynamicData(nameof(NothingLeft))]
    public async Task AuthenticateAsClientAsync_WindowsLeavesNothingToOffer_IsExit35AndSendsNothing(string? ciphers, TlsVersion minimum, TlsVersion maximum, object policy, string expected)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var options = new TlsClientOptions(Ciphers: ciphers) { MinimumVersion = minimum, MaximumVersion = maximum };

        var result = await Provider(options, SchannelBuild, windowsPolicy: (WindowsTlsPolicy)policy).AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expected, result.ErrorMessage);
        Assert.IsEmpty(await ReadUntilClosedAsync(server));
    }

    // curl reads its own list before it asks Schannel for a credential.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_ARefusedCipherListWhereWindowsLeavesNothing_IsTheListsFailure()
    {
        var (client, _) = InMemoryDuplexStream.CreatePair();
        var options = new TlsClientOptions(Ciphers: "NO_SUCH");

        var result = await Provider(options, SchannelBuild, windowsPolicy: new WindowsTlsPolicy { CipherSuites = [] }).AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslCipher, result.ExitCode);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_TheOpenSslBuild_DoesNotFollowWindowsSettings()
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(
            new TlsClientOptions(), OpenSslBuild, ProfileHost, Http11, windowsPolicy: new WindowsTlsPolicy { CipherSuites = [] }));

        Assert.IsTrue(hello.CipherSuites.Contains((ushort)0x1302));
    }

    private const string UnreadableSuites = "Windows TLS setting could not be read, so nothing of its kind is allowed: "
        + @"HKEY_LOCAL_MACHINE\" + WindowsTlsPolicy.LocalKey + @"\Functions: denied";

    // A certificate from memory takes the SslStream provider's way to the hand-built client, so the log has to go with it (BL-7618).
    [TestMethod]
    [DataRow(false, SchannelBuild, DiagnosticLogLevel.Warning, 1, DisplayName = "hand-built provider")]
    [DataRow(true, SchannelBuild, DiagnosticLogLevel.Warning, 1, DisplayName = "SslStream provider, --cert")]
    [DataRow(false, SchannelBuild, DiagnosticLogLevel.Error, 0, DisplayName = "log below warning")]
    [DataRow(false, OpenSslBuild, DiagnosticLogLevel.Warning, 0, DisplayName = "OpenSSL build")]
    public async Task AuthenticateAsClientAsync_AWindowsSettingThatCannotBeRead_IsNamedInTheDiagnosticLogOnly(bool viaSslStreamProvider, bool schannelBuild, DiagnosticLogLevel level, int lines)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        var policy = WindowsTlsPolicy.Read(new FakeWindowsTlsSettingsReader().With(WindowsTlsPolicy.LocalKey, "Functions", new UnauthorizedAccessException("denied")));
        var (pkcs12, _) = ClientCertificateHandshake.ClientPkcs12("RSA");
        IHandshakeReportingTlsProvider provider = viaSslStreamProvider
            ? new SslStreamTlsProvider(new TlsClientOptions(ClientCertificateBlob: pkcs12, CertificateType: "P12", Passphrase: ClientCertificateHandshake.Passphrase), schannelBuild, TimeProvider.System, new FakeClientCertificateStore(), policy)
            : Provider(new TlsClientOptions(), schannelBuild, windowsPolicy: policy);
        var log = new RecordingDiagnosticLog(level);
        var events = new RecordingTransferEvents();

        await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, events, isProxy: false, [], log, sessionPeer: null, CancellationToken.None);

        CollectionAssert.AreEqual(Enumerable.Repeat(UnreadableSuites, lines).ToArray(), log.At(DiagnosticLogLevel.Warning, DiagnosticLogComponents.Tls));
        Assert.IsFalse(events.Info.Any(line => line.Contains("could not be read", StringComparison.Ordinal)));
    }

    // A provider made without a policy has none to name.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_NoWindowsPolicy_WarnsOfNoSetting()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        var log = new RecordingDiagnosticLog(DiagnosticLogLevel.Warning);

        await Provider(new TlsClientOptions(), SchannelBuild).AuthenticateAsClientAsync(
            new StreamConnection(client, ServerEndPoint), CertificateHost, new RecordingTransferEvents(), isProxy: false, [], log, sessionPeer: null, CancellationToken.None);

        Assert.IsEmpty(log.At(DiagnosticLogLevel.Warning, DiagnosticLogComponents.Tls));
    }

    // A copy made for another trust keeps the policy, or it would offer what Windows turned off.
    [TestMethod]
    public void CopiesOfAProvider_KeepWindowsSettings()
    {
        var policy = new WindowsTlsPolicy { CipherSuites = [] };
        var handBuilt = Provider(new TlsClientOptions(), SchannelBuild, windowsPolicy: policy);
        var sslStream = new SslStreamTlsProvider(new TlsClientOptions(), SchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), policy);

        Assert.AreSame(policy, ((HandBuiltTlsProvider)handBuilt.WithSystemStoreOnlyTrust()).WindowsPolicy);
        Assert.AreSame(policy, ((HandBuiltTlsProvider)handBuilt.WithInsecureIgnored()).WindowsPolicy);
        Assert.AreSame(policy, ((SslStreamTlsProvider)sslStream.WithSystemStoreOnlyTrust()).WindowsPolicy);
        Assert.AreSame(policy, ((SslStreamTlsProvider)sslStream.WithInsecureIgnored()).WindowsPolicy);
    }

    // --cert reaches the hand-built client through the SslStream provider, which has to hand the policy on (BL-7586).
    [TestMethod]
    public async Task AuthenticateAsClientAsync_ACertificateFromMemoryOnTheSslStreamProvider_IsHeldToWindowsSettings()
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var (pkcs12, _) = ClientCertificateHandshake.ClientPkcs12("RSA");
        var options = new TlsClientOptions(ClientCertificateBlob: pkcs12, CertificateType: "P12", Passphrase: ClientCertificateHandshake.Passphrase);
        var policy = new WindowsTlsPolicy { DisabledVersions = [TlsVersion.Tls12, TlsVersion.Tls13] };
        var provider = new SslStreamTlsProvider(options, SchannelBuild, TimeProvider.System, new FakeClientCertificateStore(), policy);

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(NoVersionLeft, result.ErrorMessage);
        Assert.IsEmpty(await ReadUntilClosedAsync(server));
    }
}
