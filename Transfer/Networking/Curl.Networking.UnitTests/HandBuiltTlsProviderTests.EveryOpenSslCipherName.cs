using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// BL-7420: <c>--ciphers</c> takes every TLS 1.2 suite name of OpenSSL 3.5.10, as curl 8.24.0 on it does. Measured
/// against <c>openssl s_server</c>: the CCM, ARIA, CAMELLIA and RSA ones connect; anonymous, NULL and CCM_8 ones
/// need <c>@SECLEVEL=0</c>; PSK and SRP ones are exit 35 <c>no ciphers available</c> where nothing else is left.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    // `openssl ciphers -v ALL:COMPLEMENTOFALL:@SECLEVEL=0` of OpenSSL 3.5, its TLS 1.3 suites left out.
    private const string EveryOpenSslTls12CipherName =
        "ECDHE-ECDSA-AES256-GCM-SHA384 ECDHE-RSA-AES256-GCM-SHA384 DHE-DSS-AES256-GCM-SHA384 DHE-RSA-AES256-GCM-SHA384 " +
        "ECDHE-ECDSA-CHACHA20-POLY1305 ECDHE-RSA-CHACHA20-POLY1305 DHE-RSA-CHACHA20-POLY1305 ECDHE-ECDSA-AES256-CCM " +
        "DHE-RSA-AES256-CCM ECDHE-ECDSA-ARIA256-GCM-SHA384 ECDHE-ARIA256-GCM-SHA384 DHE-DSS-ARIA256-GCM-SHA384 " +
        "DHE-RSA-ARIA256-GCM-SHA384 ADH-AES256-GCM-SHA384 ECDHE-ECDSA-AES128-GCM-SHA256 ECDHE-RSA-AES128-GCM-SHA256 " +
        "DHE-DSS-AES128-GCM-SHA256 DHE-RSA-AES128-GCM-SHA256 ECDHE-ECDSA-AES128-CCM DHE-RSA-AES128-CCM " +
        "ECDHE-ECDSA-ARIA128-GCM-SHA256 ECDHE-ARIA128-GCM-SHA256 DHE-DSS-ARIA128-GCM-SHA256 DHE-RSA-ARIA128-GCM-SHA256 " +
        "ADH-AES128-GCM-SHA256 ECDHE-ECDSA-AES256-CCM8 ECDHE-ECDSA-AES128-CCM8 DHE-RSA-AES256-CCM8 DHE-RSA-AES128-CCM8 " +
        "ECDHE-ECDSA-AES256-SHA384 ECDHE-RSA-AES256-SHA384 DHE-RSA-AES256-SHA256 DHE-DSS-AES256-SHA256 " +
        "ECDHE-ECDSA-CAMELLIA256-SHA384 ECDHE-RSA-CAMELLIA256-SHA384 DHE-RSA-CAMELLIA256-SHA256 DHE-DSS-CAMELLIA256-SHA256 " +
        "ADH-AES256-SHA256 ADH-CAMELLIA256-SHA256 ECDHE-ECDSA-AES128-SHA256 ECDHE-RSA-AES128-SHA256 DHE-RSA-AES128-SHA256 " +
        "DHE-DSS-AES128-SHA256 ECDHE-ECDSA-CAMELLIA128-SHA256 ECDHE-RSA-CAMELLIA128-SHA256 DHE-RSA-CAMELLIA128-SHA256 " +
        "DHE-DSS-CAMELLIA128-SHA256 ADH-AES128-SHA256 ADH-CAMELLIA128-SHA256 ECDHE-ECDSA-AES256-SHA ECDHE-RSA-AES256-SHA " +
        "DHE-RSA-AES256-SHA DHE-DSS-AES256-SHA DHE-RSA-CAMELLIA256-SHA DHE-DSS-CAMELLIA256-SHA AECDH-AES256-SHA ADH-AES256-SHA " +
        "ADH-CAMELLIA256-SHA ECDHE-ECDSA-AES128-SHA ECDHE-RSA-AES128-SHA DHE-RSA-AES128-SHA DHE-DSS-AES128-SHA " +
        "DHE-RSA-CAMELLIA128-SHA DHE-DSS-CAMELLIA128-SHA AECDH-AES128-SHA ADH-AES128-SHA ADH-CAMELLIA128-SHA " +
        "RSA-PSK-AES256-GCM-SHA384 DHE-PSK-AES256-GCM-SHA384 RSA-PSK-CHACHA20-POLY1305 DHE-PSK-CHACHA20-POLY1305 " +
        "ECDHE-PSK-CHACHA20-POLY1305 DHE-PSK-AES256-CCM RSA-PSK-ARIA256-GCM-SHA384 DHE-PSK-ARIA256-GCM-SHA384 AES256-GCM-SHA384 " +
        "AES256-CCM ARIA256-GCM-SHA384 PSK-AES256-GCM-SHA384 PSK-CHACHA20-POLY1305 PSK-AES256-CCM PSK-ARIA256-GCM-SHA384 " +
        "RSA-PSK-AES128-GCM-SHA256 DHE-PSK-AES128-GCM-SHA256 DHE-PSK-AES128-CCM RSA-PSK-ARIA128-GCM-SHA256 " +
        "DHE-PSK-ARIA128-GCM-SHA256 AES128-GCM-SHA256 AES128-CCM ARIA128-GCM-SHA256 PSK-AES128-GCM-SHA256 PSK-AES128-CCM " +
        "PSK-ARIA128-GCM-SHA256 DHE-PSK-AES256-CCM8 DHE-PSK-AES128-CCM8 AES256-CCM8 AES128-CCM8 PSK-AES256-CCM8 PSK-AES128-CCM8 " +
        "AES256-SHA256 CAMELLIA256-SHA256 AES128-SHA256 CAMELLIA128-SHA256 ECDHE-PSK-AES256-CBC-SHA384 ECDHE-PSK-AES256-CBC-SHA " +
        "SRP-DSS-AES-256-CBC-SHA SRP-RSA-AES-256-CBC-SHA SRP-AES-256-CBC-SHA RSA-PSK-AES256-CBC-SHA384 DHE-PSK-AES256-CBC-SHA384 " +
        "RSA-PSK-AES256-CBC-SHA DHE-PSK-AES256-CBC-SHA ECDHE-PSK-CAMELLIA256-SHA384 RSA-PSK-CAMELLIA256-SHA384 " +
        "DHE-PSK-CAMELLIA256-SHA384 AES256-SHA CAMELLIA256-SHA PSK-AES256-CBC-SHA384 PSK-AES256-CBC-SHA PSK-CAMELLIA256-SHA384 " +
        "ECDHE-PSK-AES128-CBC-SHA256 ECDHE-PSK-AES128-CBC-SHA SRP-DSS-AES-128-CBC-SHA SRP-RSA-AES-128-CBC-SHA " +
        "SRP-AES-128-CBC-SHA RSA-PSK-AES128-CBC-SHA256 DHE-PSK-AES128-CBC-SHA256 RSA-PSK-AES128-CBC-SHA DHE-PSK-AES128-CBC-SHA " +
        "ECDHE-PSK-CAMELLIA128-SHA256 RSA-PSK-CAMELLIA128-SHA256 DHE-PSK-CAMELLIA128-SHA256 AES128-SHA CAMELLIA128-SHA " +
        "PSK-AES128-CBC-SHA256 PSK-AES128-CBC-SHA PSK-CAMELLIA128-SHA256 ECDHE-ECDSA-NULL-SHA ECDHE-RSA-NULL-SHA AECDH-NULL-SHA " +
        "NULL-SHA256 ECDHE-PSK-NULL-SHA384 ECDHE-PSK-NULL-SHA256 ECDHE-PSK-NULL-SHA RSA-PSK-NULL-SHA384 RSA-PSK-NULL-SHA256 " +
        "DHE-PSK-NULL-SHA384 DHE-PSK-NULL-SHA256 RSA-PSK-NULL-SHA DHE-PSK-NULL-SHA NULL-SHA NULL-MD5 PSK-NULL-SHA384 " +
        "PSK-NULL-SHA256 PSK-NULL-SHA";

    [TestMethod]
    public void Select_EveryOpenSslTls12Name_IsTaken()
    {
        var names = EveryOpenSslTls12CipherName.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var refused = names.Where(name => OpenSslCipherSuites.Select(name, null).FailureMessage is not null).ToArray();

        Assert.AreEqual(155, names.Length);
        Assert.AreEqual(string.Empty, string.Join(' ', refused));
    }

    [TestMethod]
    [DataRow("ECDHE-ECDSA-AES128-CCM:@SECLEVEL=0", (ushort)0xc0ac)]
    [DataRow("ECDHE-ECDSA-AES128-CCM8:@SECLEVEL=0", (ushort)0xc0ae)]
    [DataRow("ECDHE-ECDSA-ARIA128-GCM-SHA256:@SECLEVEL=0", (ushort)0xc05c)]
    [DataRow("ECDHE-ECDSA-CAMELLIA128-SHA256:@SECLEVEL=0", (ushort)0xc072)]
    [DataRow("ECDHE-ECDSA-NULL-SHA:@SECLEVEL=0", (ushort)0xc006)]
    [DataRow("ADH-AES128-SHA:@SECLEVEL=0", (ushort)0x0034)]
    [DataRow("DHE-RSA-AES128-CCM", (ushort)0xc09e)]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithANamedSuite_OffersIt(string ciphers, int suite)
    {
        var options = Tls12Only(new TlsClientOptions(Ciphers: ciphers));

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        CollectionAssert.Contains(hello.CipherSuites.ToArray(), (ushort)suite);
    }

    [TestMethod]
    [DataRow("PSK-AES128-CCM", DisplayName = "PSK")]
    [DataRow("TLS_PSK_WITH_AES_128_GCM_SHA256", DisplayName = "PSK by its IANA name")]
    [DataRow("SRP-AES-128-CBC-SHA:@SECLEVEL=0", DisplayName = "SRP")]
    [DataRow("ECDHE-ECDSA-NULL-SHA", DisplayName = "no encryption, level 2")]
    [DataRow("ADH-AES128-SHA:@SECLEVEL=1", DisplayName = "anonymous, level 1")]
    [DataRow("AES128-CCM8:@SECLEVEL=1", DisplayName = "CCM_8, level 1")]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithOnlySuitesItCannotOffer_IsNoCiphersAvailable(string ciphers)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var options = Tls12Only(new TlsClientOptions(Ciphers: ciphers));

        var result = await Provider(options, OpenSslBuild)
            .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, new RecordingTransferEvents(), false, Http11, CancellationToken.None);
        await ReadUntilClosedAsync(server);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(NoCiphersAvailable, result.ErrorMessage);
    }

    [TestMethod]
    public void Expand_StrengthSort_PutsASuiteWithoutEncryptionLast() =>
        CollectionAssert.AreEqual(
            new[] { System.Net.Security.TlsCipherSuite.TLS_RSA_WITH_AES_128_CBC_SHA, System.Net.Security.TlsCipherSuite.TLS_RSA_WITH_NULL_SHA },
            OpenSslCipherString.Expand("NULL-SHA:AES128-SHA:@STRENGTH")!.ToArray());

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildWithCcm8Tls13SuiteAtLevelZero_OffersIt()
    {
        var options = new TlsClientOptions(Ciphers: "DEFAULT:@SECLEVEL=0", Tls13Ciphers: "TLS_AES_128_CCM_8_SHA256");

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        CollectionAssert.Contains(hello.CipherSuites.ToArray(), (ushort)0x1305);
    }
}
