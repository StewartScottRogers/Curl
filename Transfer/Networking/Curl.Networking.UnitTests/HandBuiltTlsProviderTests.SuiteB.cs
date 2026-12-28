using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// BL-7460: the ClientHello under OpenSSL's Suite B mode, each row measured from curl 8.24.0 on OpenSSL 3.5.10 as
/// suites, supported groups, signature schemes and key share groups.
/// </summary>
public sealed partial class HandBuiltTlsProviderTests
{
    private const string SuiteB128Hello = "c02b c02c|0017 0018|0403 0503|";

    private const string SuiteB128RangeHello = "1302 1303 1301 c02b c02c|0017 0018|0403 0503|11ec 001d";

    [TestMethod]
    [DataRow(null, "SUITEB128", null, null, TlsVersion.Tls12, SuiteB128Hello)]
    [DataRow(null, "SUITEB128ONLY", null, null, TlsVersion.Tls12, "c02b|0017|0403|")]
    [DataRow(null, "SUITEB192", null, null, TlsVersion.Tls12, "c02c|0018|0503|")]
    [DataRow(null, "SUITEB128C2", null, null, TlsVersion.Tls12, "c02c|0017 0018|0403 0503|")]
    [DataRow(null, "SUITEB128:AES128-SHA", null, null, TlsVersion.Tls12, SuiteB128Hello)]
    [DataRow(null, "SUITEB128xyz", "X25519", "RSA+SHA256", TlsVersion.Tls12, SuiteB128Hello)]
    [DataRow(null, "SUITEB128", null, null, TlsVersion.SystemDefault, SuiteB128RangeHello)]
    [DataRow(null, "SUITEB128", null, "RSA-PSS+SHA256", TlsVersion.SystemDefault, SuiteB128RangeHello)]
    [DataRow(null, "SUITEB128", "X25519", null, TlsVersion.SystemDefault, "1302 1303 1301 c02b c02c|0017 0018|0403 0503|0017")]
    [DataRow(null, "SUITEB192", "X25519", null, TlsVersion.SystemDefault, "1302 1303 1301 c02c|0018|0503|0018")]
    [DataRow("CipherString = SUITEB128", null, null, null, TlsVersion.SystemDefault, SuiteB128RangeHello)]
    [DataRow("CipherString = SUITEB128", "AES128-SHA", null, null, TlsVersion.Tls12, SuiteB128Hello)]
    [DataRow("CipherString = SUITEB128", "BOGUS", "X25519", "RSA+SHA256", TlsVersion.Tls12, SuiteB128Hello)]
    [DataRow("CipherString = SUITEB128", "SUITEB192", null, null, TlsVersion.Tls12, "c02c|0018|0503|")]
    [DataRow("CipherString = SUITEB192\nGroups = X25519\nSignatureAlgorithms = RSA+SHA256", null, null, null, TlsVersion.SystemDefault, "1302 1303 1301 c02c|0018|0503|0018")]
    public async Task AuthenticateAsClientAsync_InSuiteBMode_OffersItsSuitesGroupsSchemesAndShares(
        string? openSslCnf, string? ciphers, string? curves, string? signatureAlgorithms, TlsVersion maximum, string measured)
    {
        var options = new TlsClientOptions(Ciphers: ciphers, Curves: curves, SignatureAlgorithms: signatureAlgorithms, MaximumVersion: maximum);
        if (openSslCnf is not null)
        {
            options = options with { SystemPolicy = SystemPolicyOf(openSslCnf) };
        }

        Assert.AreEqual(measured, await SuiteBHelloAsync(options));
    }

    // Under --tlsv1.3 curl never hands OpenSSL the --ciphers value, so it turns nothing on; openssl.cnf's still holds.
    [TestMethod]
    [DataRow(null, "SUITEB192", "1302 1303 1301|11ec 001d 0017 001e 0018 0019 0100 0101|")]
    [DataRow("CipherString = SUITEB128", null, "1302 1303 1301|0017 0018|0403 0503|11ec 001d")]
    public async Task AuthenticateAsClientAsync_UnderATls13Floor_TakesSuiteBFromOpenSslCnfAlone(string? openSslCnf, string? ciphers, string measured)
    {
        var options = new TlsClientOptions(Ciphers: ciphers, MinimumVersion: TlsVersion.Tls13);
        if (openSslCnf is not null)
        {
            options = options with { SystemPolicy = SystemPolicyOf(openSslCnf) };
        }

        var hello = await SuiteBHelloAsync(options);

        StringAssert.StartsWith(hello, measured);
    }

    private static async Task<string> SuiteBHelloAsync(TlsClientOptions options)
    {
        var hello = DecodeClientHello(await CaptureClientHelloAsync(options, OpenSslBuild, ProfileHost, Http11));
        var groups = hello.Extensions.FirstOrDefault(extension => extension.Type == TlsExtensionType.SupportedGroups)?.Data;
        var schemes = hello.Extensions.FirstOrDefault(extension => extension.Type == TlsExtensionType.SignatureAlgorithms)?.Data;
        var shares = hello.Extensions.FirstOrDefault(extension => extension.Type == TlsExtensionType.KeyShare)?.Data;
        return string.Join('|', Hex(hello.CipherSuites.Where(suite => suite != 0x00ff)), HexList(groups), HexList(schemes), ShareGroups(shares));
    }

    // A two-byte length and the two-byte code points.
    private static string HexList(byte[]? data) =>
        data is null ? string.Empty : Hex(data.Skip(2).Chunk(2).Select(pair => (ushort)((pair[0] << 8) | pair[1])));

    // A two-byte length, then each share's group, two-byte key length and key.
    private static string ShareGroups(byte[]? data)
    {
        List<ushort> groups = [];
        for (var at = 2; data is not null && at < data.Length; at += 4 + ((data[at + 2] << 8) | data[at + 3]))
        {
            groups.Add((ushort)((data[at] << 8) | data[at + 1]));
        }

        return Hex(groups);
    }
}
