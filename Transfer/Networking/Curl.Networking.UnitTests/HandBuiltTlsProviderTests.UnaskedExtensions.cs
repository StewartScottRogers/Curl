using Curl.Networking.Fakes;
using Curl.Networking.Fakes.Tls13Server;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// A stapled OCSP response over TCP that was not asked for or cannot be decoded, and an extension OpenSSL does not know, measured
/// with curl 8.24.0 on Linux (OpenSSL 4.1.1) over TLS 1.3 (BL-7282, ADR-1895).
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string UnsolicitedExtension = "TLS connect error: error:0A0000D9:SSL routines::unsolicited extension";

    [TestMethod]
    [DataRow("01020304", false, DisplayName = "unreadable")]
    [DataRow("01020304", true, DisplayName = "unreadable, -k")]
    [DataRow("30030A0103", false, DisplayName = "tryLater")]
    public async Task AuthenticateAsClientAsync_OnTheOpenSslBuildWithAStapleNotAskedFor_FailsWithExit35(string response, bool insecure)
    {
        var result = await HandshakeWithLeafExtensionAsync(StatusRequestExtension.EncodeOcspResponse(Convert.FromHexString(response)), requiresStatus: false, insecure);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(UnsolicitedExtension, result.ErrorMessage);
    }

    [TestMethod]
    [DataRow("01020304", "error:068000A8:asn1 encoding routines::wrong tag", DisplayName = "no SEQUENCE")]
    [DataRow("3003020100", "error:068000A8:asn1 encoding routines::wrong tag", DisplayName = "no status")]
    [DataRow("30030A0500", "error:0680009B:asn1 encoding routines::too long", DisplayName = "a field longer than the response")]
    [DataRow("6E6F74206120726573706F6E7365", "error:0680009B:asn1 encoding routines::too long", DisplayName = "text")]
    [DataRow("30", "error:0680007B:asn1 encoding routines::header too long", DisplayName = "one byte")]
    [DataRow("3000", "error:06800079:asn1 encoding routines::field missing", DisplayName = "no fields")]
    [DataRow("", "error:0A0000F0:SSL routines::bad packet", DisplayName = "empty")]
    public async Task AuthenticateAsClientAsync_WithCertStatusOnTheOpenSslBuildAndAnUndecodableStaple_FailsWithExit35(string response, string error)
    {
        var result = await HandshakeWithLeafExtensionAsync(EncodedStaple(Convert.FromHexString(response)), requiresStatus: true, insecure: false);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual($"TLS connect error: {error}", result.ErrorMessage);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AuthenticateAsClientAsync_WithAnExtensionOpenSslDoesNotKnow_ConnectsOnTheOpenSslBuildOnly(bool matchesSchannelBuild)
    {
        var result = await HandshakeWithLeafExtensionAsync(new TlsExtension((TlsExtensionType)0xFE00, []), requiresStatus: false, insecure: false, matchesSchannelBuild);

        Assert.AreEqual(matchesSchannelBuild ? CurlExitCode.SslConnectError : CurlExitCode.Ok, result.ExitCode, result.ErrorMessage);
        if (result.Connection is { } connection)
        {
            await connection.DisposeAsync();
        }
    }

    [TestMethod]
    [DataRow(TlsExtensionType.SupportedGroups)]
    [DataRow(TlsExtensionType.ExtendedMasterSecret)]
    [DataRow((TlsExtensionType)18)]
    public async Task AuthenticateAsClientAsync_OnTheOpenSslBuildWithAKnownExtensionBesideTheCertificate_FailsWithExit35(TlsExtensionType type)
    {
        var result = await HandshakeWithLeafExtensionAsync(new TlsExtension(type, []), requiresStatus: false, insecure: false);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual("TLS connect error: error:0A00006E:SSL routines::bad extension", result.ErrorMessage);
    }

    // StatusRequestExtension.EncodeOcspResponse writes no empty response, which RFC 6066 section 8 forbids.
    private static TlsExtension EncodedStaple(byte[] response) => new(TlsExtensionType.StatusRequest, [1, 0, 0, (byte)response.Length, .. response]);

    private async Task<ConnectResult> HandshakeWithLeafExtensionAsync(TlsExtension extension, bool requiresStatus, bool insecure, bool matchesSchannelBuild = OpenSslBuild)
    {
        using var pki = new OcspTestPki();
        Diagnostics.Arrange("extension beside the certificate", extension);
        var server = new Tls13TestServer(pki.LeafCredential) { IssuerCertificates = [pki.Ca.RawData], LeafExtensions = [extension] };
        var options = new TlsClientOptions(
            Insecure: insecure,
            CaCertificateFile: WriteFile("ocsp-ca.pem", pki.Ca.ExportCertificatePem()),
            SkipRevocationCheck: true,
            RequireCertificateStatus: requiresStatus);

        var (result, _) = await HandshakeWithTestServerAsync(Provider(options, matchesSchannelBuild), server);

        ActConnectResult(result);
        return result;
    }
}
