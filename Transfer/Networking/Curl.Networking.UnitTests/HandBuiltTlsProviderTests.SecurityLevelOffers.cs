using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// What the OpenSSL build offers at the security level <c>@SECLEVEL=</c> in <c>--ciphers</c> sets (BL-7075, ADR-1783), as
/// curl 8.24.0 on OpenSSL 4.1.1 does (measured 2026-12-23): suites, groups and signature schemes below the level are left
/// out, and nothing left of one ends the handshake before its ClientHello.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    [TestMethod]
    [DataRow("DEFAULT", "11ec 001d 0017 001e 0018 0019 0100 0101", "11ec 001d", 26, true, true)]
    [DataRow("DEFAULT@SECLEVEL=1", "11ec 001d 0017 001e 0018 0019 0100 0101", "11ec 001d", 26, true, true)]
    [DataRow("DEFAULT@SECLEVEL=3", "11ec 001d 0017 001e 0018 0019 0101", "11ec 001d", 23, true, false)]
    [DataRow("DEFAULT@SECLEVEL=4", "11ec 001e 0018 0019", "11ec", 15, false, false)]
    public async Task AuthenticateAsClientAsync_ASecurityLevel_OffersOnlyWhatReachesIt(string ciphers, string groups, string keyShares, int schemes, bool offersAes128, bool offersStaticRsa)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(Ciphers: ciphers), OpenSslBuild, ProfileHost, Http11));

        Assert.AreEqual(groups, Hexadecimal(SupportedGroupsExtension.Decode(ExtensionData(hello, TlsExtensionType.SupportedGroups)).Value));
        Assert.AreEqual(keyShares, Hexadecimal(KeySharesOf(hello).Select(share => share.Group)));
        Assert.HasCount(schemes, SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value);
        Assert.AreEqual(offersAes128, hello.CipherSuites.Contains((ushort)0x1301));
        Assert.AreEqual(offersAes128, hello.CipherSuites.Contains((ushort)0xc02f));
        Assert.AreEqual(offersStaticRsa, hello.CipherSuites.Contains((ushort)0x009d));
        Assert.IsTrue(hello.CipherSuites.Contains((ushort)0xc030), "ECDHE-RSA-AES256-GCM-SHA384 reaches every level");
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_LevelFiveWithACurveThatReachesIt_KeySharesTheFirstGroupLeft()
    {
        var options = new TlsClientOptions(Ciphers: "DEFAULT@SECLEVEL=5", Curves: "X25519MLKEM768:X25519:P-521");

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        Assert.AreEqual("0019", Hexadecimal(SupportedGroupsExtension.Decode(ExtensionData(hello, TlsExtensionType.SupportedGroups)).Value));
        Assert.AreEqual("0019", Hexadecimal(KeySharesOf(hello).Select(share => share.Group)));
    }

    [TestMethod]
    [DataRow("DEFAULT@SECLEVEL=5", null, null, TlsVersion.SystemDefault, "0A000065:SSL routines::no suitable key share")]
    [DataRow("DEFAULT@SECLEVEL=4", "X25519", null, TlsVersion.SystemDefault, "0A000127:SSL routines::no suitable groups")]
    [DataRow("DEFAULT@SECLEVEL=4", null, "RSA-PSS+SHA256", TlsVersion.SystemDefault, "0A000076:SSL routines::no suitable signature algorithm")]
    [DataRow("DEFAULT@SECLEVEL=4", null, "RSA+SHA256", TlsVersion.Tls12, "0A0000B5:SSL routines::no ciphers available")]
    [DataRow("AES256-GCM-SHA384@SECLEVEL=3", null, null, TlsVersion.Tls12, "0A0000B5:SSL routines::no ciphers available")]
    [DataRow("AES128@SECLEVEL=4", null, null, TlsVersion.Tls12, "0A0000B5:SSL routines::no ciphers available")]
    [DataRow("DEFAULT@SECLEVEL=1", null, "RSA+SHA1", TlsVersion.Tls12, "0A0000B5:SSL routines::no ciphers available")]
    [DataRow("DEFAULT", null, "RSA+SHA1", TlsVersion.SystemDefault, "0A000076:SSL routines::no suitable signature algorithm")]
    public async Task AuthenticateAsClientAsync_NothingReachesTheSecurityLevel_FailsBeforeTheHello(string ciphers, string? curves, string? signatureAlgorithms, TlsVersion maximum, string expected)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var options = new TlsClientOptions(Ciphers: ciphers, Curves: curves, SignatureAlgorithms: signatureAlgorithms, MaximumVersion: maximum);

        var result = await Provider(options, OpenSslBuild).AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), CertificateHost, CancellationToken.None);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual($"TLS connect error: error:{expected}", result.ErrorMessage);
        CollectionAssert.AreEqual(InternalErrorAlert, await ReadUntilClosedAsync(server));
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OnlyTls13SuitesReachTheLevel_StillOffersThem()
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(new TlsClientOptions(Ciphers: "AES256-GCM-SHA384@SECLEVEL=3"), OpenSslBuild, ProfileHost, Http11));

        Assert.IsFalse(hello.CipherSuites.Contains((ushort)0x009d));
        Assert.IsTrue(hello.CipherSuites.Contains((ushort)0x1302));
    }

    // Measured with curl 8.24.0 on OpenSSL 4.1.1 (BL-7142, ADR-1797). --tlsv1.3 keeps the level --ciphers sets from the handshake.
    [TestMethod]
    [DataRow("DEFAULT@SECLEVEL=0", null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, "0303 0203 0301 0201 0302 0202 0402 0502 0602")]
    [DataRow("DEFAULT@SECLEVEL=0", null, TlsVersion.SystemDefault, TlsVersion.Tls12, "0303 0203 0301 0201 0302 0202 0402 0502 0602")]
    [DataRow("DEFAULT@SECLEVEL=1", null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, "0601 0303 0301 0302 0402 0502 0602")]
    [DataRow("DEFAULT", null, TlsVersion.SystemDefault, TlsVersion.SystemDefault, "0601 0303 0301 0302 0402 0502 0602")]
    [DataRow("DEFAULT@SECLEVEL=0", "RSA+SHA1", TlsVersion.SystemDefault, TlsVersion.Tls12, "0201")]
    [DataRow("DEFAULT@SECLEVEL=0", "RSA+SHA1", TlsVersion.SystemDefault, TlsVersion.SystemDefault, "0201")]
    [DataRow("DEFAULT@SECLEVEL=1", "RSA+SHA256:RSA+SHA1", TlsVersion.SystemDefault, TlsVersion.SystemDefault, "0401")]
    public async Task AuthenticateAsClientAsync_ASecurityLevel_OffersSha1SchemesAtLevelZeroAlone(string ciphers, string? signatureAlgorithms, TlsVersion minimum, TlsVersion maximum, string lastSchemes)
    {
        var options = new TlsClientOptions(Ciphers: ciphers, SignatureAlgorithms: signatureAlgorithms, MinimumVersion: minimum, MaximumVersion: maximum);

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        var schemes = Hexadecimal(SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value);
        Assert.EndsWith(lastSchemes, schemes);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_LevelZeroUnderATls13Minimum_OffersNoSha1Scheme()
    {
        var options = new TlsClientOptions(Ciphers: "DEFAULT@SECLEVEL=0", MinimumVersion: TlsVersion.Tls13);

        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));

        var schemes = SignatureAlgorithmsExtension.Decode(ExtensionData(hello, TlsExtensionType.SignatureAlgorithms)).Value;
        Assert.IsFalse(schemes.Any(scheme => scheme is 0x0201 or 0x0202 or 0x0203), Hexadecimal(schemes));
    }

    // curl's -v prints no "SSL connection using" line for a DHE prime it refuses, as for a chain refused inside the handshake.
    [TestMethod]
    [DataRow(false, false, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    public void NegotiatedChain_ARefusedChainOrDhePrime_IsNone(bool refusedInHandshake, bool dhePrimeTooSmall, bool reported)
    {
        var presented = new ServerCertificateChain([[1]], null, null);
        var failure = new TlsHandshakeFailure(TlsAlertDescription.HandshakeFailure, null) { DhePrimeTooSmall = dhePrimeTooSmall };

        Assert.AreSame(reported ? presented : null, HandBuiltTlsProvider.NegotiatedChain(refusedInHandshake, HandBuiltHandshake.Failed(failure), presented));
    }

    private static string Hexadecimal(IEnumerable<ushort> codes) => string.Join(' ', codes.Select(code => code.ToString("x4", System.Globalization.CultureInfo.InvariantCulture)));
}
