using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What the OpenSSL build offers under a policy of the system's <c>openssl.cnf</c> (BL-7301, ADR-1879), as curl 8.24.0 on
/// OpenSSL 3.5.10 does (measured 2026-12-24): the policy's lists stand until an option replaces them.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const ushort Ecdhe128 = 0xc02f;
    private const ushort Ecdhe256 = 0xc030;
    private const ushort Aes128 = 0x1301;
    private const ushort ChaCha20 = 0x1303;

    [TestMethod]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=4", null, null, "1302 1303 c030", DisplayName = "the policy's level")]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=4", "DEFAULT", null, "1302 1303 c030", DisplayName = "--ciphers keeps the level")]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=4", "DEFAULT:@SECLEVEL=2", null, "1302 1303 1301 c030 c02f", DisplayName = "--ciphers names its own level")]
    [DataRow("CipherString = ECDHE-RSA-AES256-GCM-SHA384", null, null, "1302 1303 1301 c030", DisplayName = "the policy's list")]
    [DataRow("CipherString = ECDHE-RSA-AES256-GCM-SHA384", "ECDHE-RSA-AES128-GCM-SHA256", null, "1302 1303 1301 c02f", DisplayName = "--ciphers replaces the list")]
    [DataRow("CipherString = ECDHE-RSA-AES256-GCM-SHA384", null, "TLS_AES_128_GCM_SHA256", "1301 c030", DisplayName = "--tls13-ciphers leaves the list")]
    [DataRow("CipherString = NOSUCH", null, null, "1302 1303 1301", DisplayName = "an empty list")]
    [DataRow("Ciphersuites = TLS_CHACHA20_POLY1305_SHA256", null, null, "1303 c030 c02f", DisplayName = "the policy's TLS 1.3 list")]
    [DataRow("Ciphersuites = TLS_CHACHA20_POLY1305_SHA256", "DEFAULT", null, "1303 c030 c02f", DisplayName = "--ciphers leaves the TLS 1.3 list")]
    [DataRow("Ciphersuites = TLS_CHACHA20_POLY1305_SHA256", null, "TLS_AES_128_GCM_SHA256", "1301 c030 c02f", DisplayName = "--tls13-ciphers replaces the TLS 1.3 list")]
    public async Task AuthenticateAsClientAsync_ASystemPolicy_OffersItsSuitesUntilAnOptionReplacesThem(string commands, string? ciphers, string? tls13Ciphers, string expected)
    {
        var options = new TlsClientOptions(Ciphers: ciphers, Tls13Ciphers: tls13Ciphers) { SystemPolicy = SystemPolicyOf(commands) };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        Assert.AreEqual(expected, Hexadecimal(hello.CipherSuites.Where(suite => suite is Ecdhe128 or Ecdhe256 or (>= Aes128 and <= ChaCha20))));
    }

    [TestMethod]
    [DataRow("Groups = secp384r1", null, "0018")]
    [DataRow("Groups = secp384r1", "X25519", "001d")]
    [DataRow("CipherString = DEFAULT:@SECLEVEL=4", null, "11ec 001e 0018 0019")]
    public async Task AuthenticateAsClientAsync_ASystemPolicy_OffersItsGroupsUntilCurvesReplacesThem(string commands, string? curves, string expected)
    {
        var options = new TlsClientOptions(Curves: curves) { SystemPolicy = SystemPolicyOf(commands) };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        Assert.AreEqual(expected, Hexadecimal(SupportedGroupsExtension.Decode(ExtensionData(hello, TlsExtensionType.SupportedGroups)).Value));
    }

    [TestMethod]
    [DataRow(null, "0806")]
    [DataRow("RSA-PSS+SHA256", "0804")]
    public async Task AuthenticateAsClientAsync_ASystemPolicy_OffersItsSchemesUntilSigalgsReplacesThem(string? signatureAlgorithms, string expected)
    {
        var options = new TlsClientOptions(SignatureAlgorithms: signatureAlgorithms) { SystemPolicy = SystemPolicyOf("SignatureAlgorithms = RSA-PSS+SHA512") };

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        Assert.AreEqual(expected, Hexadecimal(SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value));
    }

    [TestMethod]
    [DataRow("Ciphersuites =", TlsVersion.SystemDefault, DisplayName = "no TLS 1.3 suite, though TLS 1.2 has some")]
    [DataRow("CipherString = NOSUCH", TlsVersion.Tls12, DisplayName = "no TLS 1.2 suite under a TLS 1.2 ceiling")]
    public async Task AuthenticateAsClientAsync_ASystemPolicyThatLeavesNoSuite_FailsBeforeTheHello(string commands, TlsVersion maximum)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var options = new TlsClientOptions(MaximumVersion: maximum) { SystemPolicy = SystemPolicyOf(commands) };

        var result = await Provider(options, OpenSslBuild).AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error: error:0A0000B5:SSL routines::no ciphers available", result.ErrorMessage);
        CollectionAssert.AreEqual(InternalErrorAlert, await ReadUntilClosedAsync(server));
    }

    private static OpenSslSystemPolicy SystemPolicyOf(string commands)
    {
        string directory = Directory.CreateTempSubdirectory("curl-system-policy-").FullName;
        try
        {
            return OpenSslSystemPolicyTests.PolicyIn(directory, commands);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
