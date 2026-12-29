using Curl.Testing;

namespace Curl.Networking;

/// <summary>
/// Pins ADR-0140's routing rule, one data row per option set: <c>SslStream</c> for every
/// option set it can honour, the hand-built client for each row of the ADR's table whose
/// option reaches <see cref="TlsClientOptions" />.
/// </summary>
[TestClass]
public sealed class TlsClientRoutingTests
{
    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    private const string OpenSslBehaviourReason = "the OpenSSL build renegotiates and resumes sessions as OpenSSL does, which SslStream does not";

    public static IEnumerable<object[]> PlainOptionSets =>
    [
        [new TlsClientOptions()],
        [new TlsClientOptions(Insecure: true)],
        [new TlsClientOptions(CaCertificateFile: "ca.pem", CaCertificateDirectory: "certs", SkipRevocationCheck: true)],
        [new TlsClientOptions(Tls13Ciphers: "TLS_AES_128_GCM_SHA256")],
        [new TlsClientOptions(SkipRevocationCheck: true, RevocationCheckBestEffort: true, UseAlpn: false)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls12)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls13)],
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls12)],
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls13)],
        [new TlsClientOptions(AutoClientCertificate: true)],
    ];

    // ADR-0191's row: --cert-status, whose stapled response SslStream never exposes.
    public static IEnumerable<object[]> CertificateStatusOptionSets =>
    [
        [new TlsClientOptions(RequireCertificateStatus: true)],
        [new TlsClientOptions(Insecure: true, RequireCertificateStatus: true)],
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls12, RequireCertificateStatus: true)],
        [new TlsClientOptions(RequireCertificateStatus: true, AutoClientCertificate: true)],
    ];

    // ADR-0140's legacy-versions row: the range's maximum (--tls-max) is TLS 1.0 or 1.1.
    public static IEnumerable<object[]> LegacyVersionOptionSets =>
    [
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls10)],
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls11)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls10, MaximumVersion: TlsVersion.Tls10)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls10, MaximumVersion: TlsVersion.Tls11)],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls11, MaximumVersion: TlsVersion.Tls11)],
        [new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls11)],
    ];

    // ADR-0151's row: --curves or --sigalgs, whose lists SslStream leaves to the operating system.
    public static IEnumerable<object[]> CurvesAndSigalgsOptionSets =>
    [
        [new TlsClientOptions(Curves: "X25519")],
        [new TlsClientOptions(SignatureAlgorithms: "ECDSA+SHA256")],
        [new TlsClientOptions(Curves: "P-384", SignatureAlgorithms: "rsa_pss_rsae_sha256")],
        [new TlsClientOptions(Insecure: true, MaximumVersion: TlsVersion.Tls12, Curves: "bogus")],
    ];

    [TestMethod]
    [DynamicData(nameof(CurvesAndSigalgsOptionSets))]
    public void Choose_WithCurvesOrSigalgs_IsTheHandBuiltClient(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(options));
    }

    // ADR-0319's row: --ssl-sessions, since SslStream can neither export nor import a session.
    // The --tls-earlydata row (BL-1105): SslStream sends no 0-RTT early data.
    [TestMethod]
    public void Choose_WithTlsEarlyData_IsTheHandBuiltClient()
    {
        var options = new TlsClientOptions(AllowEarlyData: true);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(AllowEarlyData: true)));
    }

    [TestMethod]
    public void Choose_WithSslSessions_IsTheHandBuiltClient()
    {
        var options = new TlsClientOptions(SslSessionsFile: "sessions.txt");
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(SslSessionsFile: "sessions.txt")));
    }

    // ADR-0151's --no-sessionid row (BL-713): SslStream cannot stop the system's session cache.
    [TestMethod]
    public void Choose_WithNoSessionId_IsTheHandBuiltClient()
    {
        var options = new TlsClientOptions(NoSessionId: true);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(NoSessionId: true)));
    }

    // ADR-0151's --ssl-allow-beast row (BL-713): only a range reaching TLS 1.0 can split, and a
    // TLS 1.0 or 1.1 ceiling is hand-built already, so a TLS 1.0 minimum below a higher one routes.
    [TestMethod]
    [DataRow(TlsVersion.Tls10, TlsClientRoute.HandBuilt)]
    [DataRow(TlsVersion.SystemDefault, TlsClientRoute.SslStream)]
    [DataRow(TlsVersion.Tls12, TlsClientRoute.SslStream)]
    public void ChooseInBuild_WithSslAllowBeastInTheSchannelBuild_IsTheHandBuiltClientOnlyWhenTheRangeReachesTls10(TlsVersion minimum, TlsClientRoute expected)
    {
        var options = new TlsClientOptions(MinimumVersion: minimum, AllowBeast: true);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.ChooseInBuild(options, matchesSchannelBuild: true);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    // ADR-0360's row (BL-1143): a TLS 1.0 or 1.1 minimum, alone or under a modern ceiling, since an
    // operating-system stack may refuse those versions.
    [TestMethod]
    [DataRow(TlsVersion.Tls10, TlsVersion.SystemDefault)]
    [DataRow(TlsVersion.Tls11, TlsVersion.SystemDefault)]
    [DataRow(TlsVersion.Tls10, TlsVersion.Tls12)]
    [DataRow(TlsVersion.Tls11, TlsVersion.Tls13)]
    public void Choose_WithATls10OrTls11Minimum_IsTheHandBuiltClient(TlsVersion minimum, TlsVersion maximum)
    {
        var options = new TlsClientOptions(MinimumVersion: minimum, MaximumVersion: maximum);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(MinimumVersion: minimum, MaximumVersion: maximum)));
    }

    // ADR-0327's row: --ech in any mode but false, since SslStream offers no Encrypted Client Hello.
    [TestMethod]
    [DataRow("grease", null)]
    [DataRow("true", null)]
    [DataRow("hard", null)]
    [DataRow(null, "AAA=")]
    [DataRow("false", "AAA=")]
    public void Choose_WithEch_IsTheHandBuiltClient(string? mode, string? configList)
    {
        var options = new TlsClientOptions(Ech: mode, EchConfigList: configList);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(Ech: mode, EchConfigList: configList)));
    }

    // ADR-0359: pn: alone is hard, as libcurl's setopt_ech makes it.
    [TestMethod]
    public void Choose_WithOnlyAnEchPublicName_IsTheHandBuiltClient()
    {
        var options = new TlsClientOptions(EchPublicName: "pn.test");
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions(EchPublicName: "pn.test")));
    }

    [TestMethod]
    [DataRow("false")]
    [DataRow("bogus")]
    [DataRow(null)]
    public void ChooseInBuild_WithEchOffInTheSchannelBuild_IsSslStream(string? mode)
    {
        var options = new TlsClientOptions(Ech: mode);
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.ChooseInBuild(options, matchesSchannelBuild: true);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.SslStream, actual);
        Assert.AreEqual(TlsClientRoute.SslStream, actual);
    }

    [TestMethod]
    [DynamicData(nameof(PlainOptionSets))]
    public void ChooseInBuild_WithAPlainOptionSetInTheSchannelBuild_IsSslStream(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.ChooseInBuild(options, matchesSchannelBuild: true);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.SslStream, actual);
        Assert.AreEqual(TlsClientRoute.SslStream, actual);
    }

    // BL-7274, ADR-1878: SslStream on Linux fails a renegotiation curl 8.24.0 completes, so no OpenSSL-build connection runs on it.
    [TestMethod]
    [DynamicData(nameof(PlainOptionSets))]
    public void ChooseInBuild_WithAPlainOptionSetInTheOpenSslBuild_IsTheHandBuiltClient(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.ChooseInBuild(options, matchesSchannelBuild: false);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);
        Assert.AreEqual(TlsClientRoute.HandBuilt, actual);
        Assert.AreEqual(OpenSslBehaviourReason, TlsClientRouting.ReasonInBuild(options, matchesSchannelBuild: false));
    }

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    public void Choose_WithPlainOptionsOnWindows_IsSslStream() =>
        Assert.AreEqual(TlsClientRoute.SslStream, TlsClientRouting.Choose(new TlsClientOptions()));

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    public void Choose_WithPlainOptionsOffWindows_IsTheHandBuiltClient() =>
        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(new TlsClientOptions()));

    [TestMethod]
    [DynamicData(nameof(LegacyVersionOptionSets))]
    public void Choose_WithACeilingOfTls10OrTls11_IsTheHandBuiltClient(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(options));
    }

    [TestMethod]
    [DynamicData(nameof(CertificateStatusOptionSets))]
    public void Choose_WithCertStatus_IsTheHandBuiltClient(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Choose(options);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", TlsClientRoute.HandBuilt, actual);

        Assert.AreEqual(TlsClientRoute.HandBuilt, TlsClientRouting.Choose(options));
    }

    [TestMethod]
    public void Choose_WithNullOptions_ThrowsArgumentNullException()
    {
        Diagnostics.Arrange("options", "null");

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => TlsClientRouting.Choose(null!));

        Diagnostics.Act("exception", exception.GetType().Name);
        Diagnostics.Assert("exception type", nameof(ArgumentNullException), exception.GetType().Name);
    }

    // BL-968: each row of ADR-0140's table names its option, the first row that holds winning.
    public static IEnumerable<object[]> ReasonsByRow =>
    [
        [new TlsClientOptions(MaximumVersion: TlsVersion.Tls11, RequireCertificateStatus: true), "--tls-max caps the versions below TLS 1.2"],
        [new TlsClientOptions(RequireCertificateStatus: true), "--cert-status asks for the stapled certificate status"],
        [new TlsClientOptions(Curves: "X25519"), "--curves or --sigalgs names the groups or signature algorithms"],
        [new TlsClientOptions(SslSessionsFile: "sessions.txt"), "--ssl-sessions imports and exports sessions"],
        [new TlsClientOptions(Ech: "grease"), "--ech offers Encrypted Client Hello"],
        [new TlsClientOptions(NoSessionId: true), "--no-sessionid turns off the session cache"],
        [new TlsClientOptions(ResumesOnlyFtpControlSession: true), "a certificate check lets no session but an FTP control connection's be resumed"],
        [new TlsClientOptions(AllowBeast: true, MinimumVersion: TlsVersion.Tls10), "--ssl-allow-beast with a TLS 1.0 minimum turns off the CBC split"],
        [new TlsClientOptions(AllowEarlyData: true), "--tls-earlydata sends 0-RTT early data"],
        [new TlsClientOptions(MinimumVersion: TlsVersion.Tls11), "--tlsv1.0 or --tlsv1.1 lets the versions reach below TLS 1.2"],
        [new TlsClientOptions(KeyLogFile: "keys.log"), "SSLKEYLOGFILE logs the TLS secrets"],
    ];

    [TestMethod]
    [DynamicData(nameof(ReasonsByRow))]
    public void Reason_WhenARowHolds_NamesItsOption(TlsClientOptions options, string expected)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.Reason(options);

        Diagnostics.Act("reason", actual);
        Diagnostics.Assert("reason", expected, actual);

        Assert.AreEqual(expected, TlsClientRouting.Reason(options));
    }

    [TestMethod]
    [DataRow(true, "client.p12", TlsClientRoute.HandBuilt)]
    [DataRow(true, @"CurrentUser\MY\0123456789abcdef0123456789abcdef01234567", TlsClientRoute.SslStream)]
    [DataRow(false, "client.p12", TlsClientRoute.HandBuilt)]
    [DataRow(false, @"CurrentUser\MY\0123456789abcdef0123456789abcdef01234567", TlsClientRoute.HandBuilt)]
    public void ChooseInBuild_WithAClientCertificate_IsSslStreamOnlyForAStoresInTheSchannelBuild(bool matchesSchannelBuild, string path, TlsClientRoute expected)
    {
        var options = new TlsClientOptions(ClientCertificate: path, Passphrase: "secret");
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);

        var actual = TlsClientRouting.ChooseInBuild(options, matchesSchannelBuild);

        Diagnostics.Act("route", actual);
        Diagnostics.Assert("route", expected, actual);
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    [DynamicData(nameof(PlainOptionSets))]
    public void ReasonInBuild_WithAPlainOptionSetInTheSchannelBuild_IsNull(TlsClientOptions options)
    {
        Diagnostics.Arrange("options", options);

        var actual = TlsClientRouting.ReasonInBuild(options, matchesSchannelBuild: true);

        Diagnostics.Act("reason", actual ?? "null");
        Diagnostics.Assert("reason", "null", actual ?? "null");
        Assert.IsNull(actual);
    }

    // ADR-1245 (BL-4964): a Schannel --ciphers list runs on the hand-built client, which filters the suites.
    [TestMethod]
    [DataRow(true, "CALG_AES_128", "the Schannel build offers only the cipher suites the --ciphers algorithm list allows")]
    [DataRow(true, null, null)]
    [DataRow(false, "CALG_AES_128", OpenSslBehaviourReason)]
    public void ReasonInBuild_WhenCiphersAreListed_NamesTheAlgorithmListInTheSchannelBuildOnly(bool matchesSchannelBuild, string? ciphers, string? expected)
    {
        var options = new TlsClientOptions(Ciphers: ciphers);

        var actual = TlsClientRouting.ReasonInBuild(options, matchesSchannelBuild);

        Assert.AreEqual(expected, actual);
    }

    // BL-7075, ADR-1783: SslStream keeps the operating system's level, so any other one runs on the hand-built client.
    [TestMethod]
    [DataRow(false, "DEFAULT@SECLEVEL=2", OpenSslBehaviourReason)]
    [DataRow(false, "DEFAULT@SECLEVEL=3", "--ciphers sets a security level, which SslStream does not hold the handshake to")]
    [DataRow(false, "DEFAULT@SECLEVEL=0", "--ciphers sets a security level, which SslStream does not hold the handshake to")]
    public void ReasonInBuild_WhenCiphersSetASecurityLevel_NamesItInTheOpenSslBuild(bool matchesSchannelBuild, string ciphers, string? expected) =>
        Assert.AreEqual(expected, TlsClientRouting.ReasonInBuild(new TlsClientOptions(Ciphers: ciphers), matchesSchannelBuild));

    // ADR-0985 (BL-4010): the OpenSSL build's traced handshake messages run on the hand-built
    // client, which reports them; the Schannel build traces none, so its route stays SslStream.
    [TestMethod]
    [DataRow(false, true, "the OpenSSL build traces the handshake messages, which SslStream does not show")]
    [DataRow(true, true, null)]
    [DataRow(false, false, OpenSslBehaviourReason)]
    public void ReasonInBuild_WhenTheHandshakeMessagesAreTraced_NamesTheTraceInTheOpenSslBuildOnly(bool matchesSchannelBuild, bool tracesHandshakeMessages, string? expected)
    {
        var options = new TlsClientOptions(TracesHandshakeMessages: tracesHandshakeMessages);
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);
        Diagnostics.Arrange("traces handshake messages", tracesHandshakeMessages);

        var actual = TlsClientRouting.ReasonInBuild(options, matchesSchannelBuild);

        Diagnostics.Act("reason", actual ?? "null");
        Diagnostics.Assert("reason", expected ?? "null", actual ?? "null");

        Assert.AreEqual(expected, actual);
    }

    private const string SchannelClientCertificateReason =
        "the client certificate's private key is kept in memory alone, and SslStream signs on Windows only with a key Windows stores";

    // STD-471 (BL-6880): curl 8.24.0's OpenSSL build refuses an unverified server before it sends the client certificate,
    // which SslStream on Linux sends first, so an OpenSSL-build connection with --cert runs on the
    // hand-built client; under -k too, because SslStream leaves out the intermediates of the --cert file (STD-518, BL-6974).
    // In the Schannel build the key of a file or blob is in memory alone (BL-7586, ADR-2034).
    [TestMethod]
    [DataRow(false, "cli.pem", false, false, "the OpenSSL build verifies the server before it sends the client certificate, and sends the certificate's whole chain, which SslStream does not")]
    [DataRow(false, null, true, false, "the OpenSSL build verifies the server before it sends the client certificate, and sends the certificate's whole chain, which SslStream does not")]
    [DataRow(false, "cli.pem", false, true, "the OpenSSL build verifies the server before it sends the client certificate, and sends the certificate's whole chain, which SslStream does not")]
    [DataRow(false, null, false, false, OpenSslBehaviourReason)]
    [DataRow(true, "cli.p12", false, false, SchannelClientCertificateReason)]
    [DataRow(true, null, true, false, SchannelClientCertificateReason)]
    [DataRow(true, null, false, false, null)]
    public void ReasonInBuild_WithAClientCertificate_NamesWhyItRunsByHand(bool matchesSchannelBuild, string? clientCertificate, bool hasBlob, bool insecure, string? expected)
    {
        var options = new TlsClientOptions(ClientCertificate: clientCertificate, ClientCertificateBlob: hasBlob ? new ReadOnlyMemory<byte>([1]) : (ReadOnlyMemory<byte>?)null, Insecure: insecure);
        Diagnostics.Arrange("Schannel build", matchesSchannelBuild);
        Diagnostics.Arrange("client certificate", clientCertificate ?? (hasBlob ? "(blob)" : "none"));
        Diagnostics.Arrange("insecure", insecure);

        var actual = TlsClientRouting.ReasonInBuild(options, matchesSchannelBuild);

        Diagnostics.Act("reason", actual ?? "null");
        Diagnostics.Assert("reason", expected ?? "null", actual ?? "null");
        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void Reason_WithNullOptions_ThrowsArgumentNullException()
    {
        Diagnostics.Arrange("options", "null");

        var exception = Assert.ThrowsExactly<ArgumentNullException>(() => TlsClientRouting.Reason(null!));

        Diagnostics.Act("exception", exception.GetType().Name);
        Diagnostics.Assert("exception type", nameof(ArgumentNullException), exception.GetType().Name);
    }
}
