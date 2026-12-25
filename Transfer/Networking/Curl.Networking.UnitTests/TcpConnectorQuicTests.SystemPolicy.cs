using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>A QUIC handshake of the OpenSSL build under a policy of the system's <c>openssl.cnf</c> (BL-7301, ADR-1879).</summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    public async Task ConnectMultiplexedAsync_UnderASystemPolicy_OffersItsSuitesGroupsAndSchemes()
    {
        string directory = Directory.CreateTempSubdirectory("curl-quic-policy-").FullName;
        var policy = OpenSslSystemPolicyTests.PolicyIn(
            directory, "Ciphersuites = TLS_AES_256_GCM_SHA384\nGroups = X25519:secp384r1\nSignatureAlgorithms = ECDSA+SHA256:RSA-PSS+SHA256");
        Directory.Delete(directory, recursive: true);
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server(cipherSuite: 0x1302) };
        var options = new TlsClientOptions(Insecure: true) { SystemPolicy = policy };

        var result = await ConnectMultiplexedAsync(Connector(opener, new ManualTimeProvider(), options, matchesSchannelBuild: false), Target());

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        await using var connection = result.Connection!;
        var hello = opener.Opened.Single().Server!.Tls!.ClientHello!;
        CollectionAssert.AreEqual(new ushort[] { 0x1302 }, hello.CipherSuites.ToArray());
        CollectionAssert.AreEqual(SupportedGroupsExtension.Encode([TlsNamedGroup.X25519, TlsNamedGroup.Secp384r1]).Data, Data(hello, TlsExtensionType.SupportedGroups));
        CollectionAssert.AreEqual(SignatureAlgorithmsExtension.Encode([0x0403, 0x0804]).Data, Data(hello, TlsExtensionType.SignatureAlgorithms));
    }

    [TestMethod]
    public async Task ConnectMultiplexedAsync_UnderASystemPolicyWithNoSuiteForQuic_Fails()
    {
        string directory = Directory.CreateTempSubdirectory("curl-quic-policy-").FullName;
        var policy = OpenSslSystemPolicyTests.PolicyIn(directory, "Ciphersuites =");
        Directory.Delete(directory, recursive: true);
        var opener = new QuicServerChannelOpener { ServerFor = _ => Server() };

        var result = await ConnectMultiplexedAsync(
            Connector(opener, new ManualTimeProvider(), new TlsClientOptions(Insecure: true) { SystemPolicy = policy }, matchesSchannelBuild: false), Target());

        Assert.AreEqual(CurlExitCode.SslCipher, result.ExitCode);
        Assert.IsEmpty(opener.Opened);
    }
}
