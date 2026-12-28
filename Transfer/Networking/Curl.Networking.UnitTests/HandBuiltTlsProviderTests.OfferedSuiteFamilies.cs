using System.Net.Security;

using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// BL-7455: without <c>--ciphers</c>, and with <c>DEFAULT</c>, <c>HIGH</c> or <c>ALL</c> at the normal security level, the
/// ClientHello holds no anonymous, no unencrypted and no export suite.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    // curl 8.24.0 on OpenSSL 3.5.10, --tls-max 1.2.
    private const string MeasuredDefaultHello = "c02c c030 009f cca9 cca8 ccaa c02b c02f 009e c024 c028 006b c023 c027 0067 c00a c014 0039 c009 c013 0033 009d 009c 003d 003c 0035 002f";

    private const string MeasuredHighHello = "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 c024 c028 006b 006a c073 c077 00c4 00c3 c023 c027 0067 0040 c072 c076 00be 00bd c00a c014 0039 0038 0088 0087 c009 c013 0033 0032 0045 0044 009d c09d c051 009c c09c c050 003d 00c0 003c 00ba 0035 0084 002f 0041";

    private const string MeasuredAllHello = "c02c c030 00a3 009f cca9 cca8 ccaa c0ad c09f c05d c061 c057 c053 c02b c02f 00a2 009e c0ac c09e c05c c060 c056 c052 c024 c028 006b 006a c073 c077 00c4 00c3 c023 c027 0067 0040 c072 c076 00be 00bd c00a c014 0039 0038 0088 0087 c009 c013 0033 0032 0045 0044 009d c09d c051 009c c09c c050 003d 00c0 003c 00ba 0035 0084 002f 0041";

    [TestMethod]
    [DataRow(null, MeasuredDefaultHello, DisplayName = "no --ciphers")]
    [DataRow("DEFAULT", MeasuredDefaultHello)]
    [DataRow("HIGH", MeasuredHighHello)]
    [DataRow("ALL", MeasuredAllHello)]
    public async Task AuthenticateAsClientAsync_OpenSslBuildAtTheNormalSecurityLevel_NeverOffersAnAnonymousNullOrExportSuite(string? ciphers, string measured)
    {
        var offered = await OfferedSuitesAsync(Tls12Only(new TlsClientOptions(Ciphers: ciphers)));

        var weak = offered.Select(suite => ((TlsCipherSuite)suite).ToString()).Where(name =>
            name.Contains("_anon_", StringComparison.Ordinal) || name.Contains("_NULL_", StringComparison.Ordinal) || name.Contains("EXPORT", StringComparison.Ordinal));
        Assert.AreEqual(string.Empty, string.Join(' ', weak));
        Assert.AreEqual(measured, Hex(offered));
    }

    // Measured with curl 8.24.0 on OpenSSL 3.5.10, --tls-max 1.2 --sigalgs.
    [TestMethod]
    [DataRow("RSA+SHA256", null, "c030 009f cca8 ccaa c02f 009e c028 006b c027 0067 c014 0039 c013 0033 009d 009c 003d 003c 0035 002f")]
    [DataRow("RSA-PSS+SHA256", null, "c030 009f cca8 ccaa c02f 009e c028 006b c027 0067 c014 0039 c013 0033 009d 009c 003d 003c 0035 002f")]
    [DataRow("ECDSA+SHA256", null, "c02c cca9 c02b c024 c023 c00a c009")]
    [DataRow("ed25519", null, "c02c cca9 c02b c024 c023 c00a c009")]
    [DataRow("RSA+SHA256", "ALL:COMPLEMENTOFALL:@SECLEVEL=0", "c030 009f cca8 ccaa c09f c061 c053 00a7 c02f 009e c09e c060 c052 00a6 c0a3 c0a2 c028 006b c077 00c4 006d 00c5 c027 0067 c076 00be 006c 00bf c014 0039 0088 c019 003a 0089 c013 0033 0045 c018 0034 0046 009d c09d c051 009c c09c c050 c0a1 c0a0 003d 00c0 003c 00ba 0035 0084 002f 0041 c010 c015 003b 0002 0001")]
    [DataRow("ECDSA+SHA256", "ALL:COMPLEMENTOFALL:@SECLEVEL=0", "c02c cca9 c0ad c05d 00a7 c02b c0ac c05c 00a6 c0af c0ae c024 c073 006d 00c5 c023 c072 006c 00bf c00a c019 003a 0089 c009 c018 0034 0046 c006 c015")]
    [DataRow("DSA+SHA256", "ALL:COMPLEMENTOFALL:@SECLEVEL=0", "00a3 c057 00a7 00a2 c056 00a6 006a 00c3 006d 00c5 0040 00bd 006c 00bf 0038 0087 c019 003a 0089 0032 0044 c018 0034 0046 c015")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithSignatureAlgorithms_OffersOnlySuitesTheyCanSignFor(string signatureAlgorithms, string? ciphers, string measured)
    {
        var offered = await OfferedSuitesAsync(Tls12Only(new TlsClientOptions(Ciphers: ciphers, SignatureAlgorithms: signatureAlgorithms)));

        Assert.AreEqual(measured, Hex(offered));
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithSignatureAlgorithmsFromOpenSslCnf_OffersOnlySuitesTheyCanSignFor()
    {
        var options = Tls12Only(new TlsClientOptions { SystemPolicy = SystemPolicyOf("SignatureAlgorithms = ECDSA+SHA256") });

        var offered = await OfferedSuitesAsync(options);

        Assert.IsTrue(offered.All(suite => ((TlsCipherSuite)suite).ToString().Contains("_ECDSA_", StringComparison.Ordinal) || Curl.Tls.Tls12CipherSuite.Find(suite) is null));
    }

    [TestMethod]
    [DataRow("DSA+SHA256", null, DisplayName = "DSA+SHA256")]
    [DataRow("DSA+SHA1", "DEFAULT@SECLEVEL=0", DisplayName = "DSA+SHA1 at level 0")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithDsaSignatureAlgorithmsAndNoDssSuite_IsNoCiphersAvailableBeforeTheHello(string signatureAlgorithms, string? ciphers)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var options = Tls12Only(new TlsClientOptions(Ciphers: ciphers, SignatureAlgorithms: signatureAlgorithms));

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, new RecordingTransferEvents(), false, Http11, CancellationToken.None);
        var sentToServer = await ReadUntilClosedAsync(server);

        Assert.AreEqual(Protocol.Abstractions.CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(NoCiphersAvailable, result.ErrorMessage);
        CollectionAssert.AreEqual(InternalErrorAlert, sentToServer);
    }

    // Measured with curl 8.24.0 on OpenSSL 3.5.10: with TLS 1.3 in range, a DSA-only list leaves its suites alone to be offered.
    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithDsaSignatureAlgorithmsAndTls13_OffersTheTls13SuitesOnly()
    {
        var offered = await OfferedSuitesAsync(new TlsClientOptions(SignatureAlgorithms: "DSA+SHA256"));

        Assert.AreEqual("1302 1303 1301", Hex(offered));
    }

    private static async Task<ushort[]> OfferedSuitesAsync(TlsClientOptions options) =>
        [.. DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11)).CipherSuites.Where(suite => suite != 0x00ff)];

    private static string Hex(IEnumerable<ushort> suites) => string.Join(' ', suites.Select(suite => suite.ToString("x4", System.Globalization.CultureInfo.InvariantCulture)));
}
