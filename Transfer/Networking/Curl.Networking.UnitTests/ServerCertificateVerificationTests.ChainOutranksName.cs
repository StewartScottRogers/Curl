using System.Net.Security;

using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Pins the order of a chain refusal and a host name mismatch (BL-6918, ADR-1666). curl 8.24.0's OpenSSL build sets
/// <c>SSL_VERIFY_PEER</c>, so a chain that fails is refused inside the handshake before curl's own name check runs;
/// the Schannel build keeps naming the mismatch.
/// </summary>
[TestClass]
public sealed class ServerCertificateVerificationChainOutranksNameTests
{
    private const SslPolicyErrors ChainAndName =
        SslPolicyErrors.RemoteCertificateChainErrors | SslPolicyErrors.RemoteCertificateNameMismatch;

    private static (PeerVerification Observed, (CurlExitCode ExitCode, string Message)? Failure) Judge(
        TlsClientOptions options, bool matchesSchannelBuild, SslPolicyErrors errors) =>
        new ServerCertificateVerification(options, matchesSchannelBuild, TimeProvider.System)
            .Judge(errors, null, "mismatch.example", [], null, []);

    [TestMethod]
    public void Judge_OpenSslBuildChainFailsAndNameMismatches_IsRefusedForTheChainInsideTheHandshake()
    {
        var (observed, failure) = Judge(new TlsClientOptions(), matchesSchannelBuild: false, ChainAndName);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        StringAssert.StartsWith(failure?.Message, "SSL certificate problem: ");
        Assert.IsTrue(ServerCertificateVerification.IsRefusedInHandshake(failure!.Value.Message));
        Assert.IsFalse(observed.HostNameMismatched);
        Assert.AreNotEqual(OpenSslVerifyResult.Unspecified, observed.VerifyResult);
    }

    [TestMethod]
    public void Judge_OpenSslBuildOnlyTheNameMismatches_KeepsTheNameRefusalAfterTheHandshake()
    {
        var (observed, failure) = Judge(
            new TlsClientOptions(), matchesSchannelBuild: false, SslPolicyErrors.RemoteCertificateNameMismatch);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.AreEqual("SSL: no alternative certificate subject name matches target hostname 'mismatch.example'", failure?.Message);
        Assert.IsFalse(ServerCertificateVerification.IsRefusedInHandshake(failure!.Value.Message));
        Assert.IsTrue(observed.HostNameMismatched);
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, observed.VerifyResult);
    }

    [TestMethod]
    public void Judge_OpenSslBuildChainFailsAndNameMismatchesUnderInsecureHostCheck_IsRefusedForTheName()
    {
        var (_, failure) = Judge(
            new TlsClientOptions(Insecure: true, ChecksHostNameWhenInsecure: true), matchesSchannelBuild: false, ChainAndName);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.AreEqual("SSL: no alternative certificate subject name matches target hostname 'mismatch.example'", failure?.Message);
    }

    [TestMethod]
    public void Judge_SchannelBuildChainFailsAndNameMismatches_StillNamesTheMismatch()
    {
        var (observed, failure) = Judge(new TlsClientOptions(), matchesSchannelBuild: true, ChainAndName);

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, failure?.ExitCode);
        Assert.IsFalse(ServerCertificateVerification.IsRefusedInHandshake(failure!.Value.Message));
        Assert.AreEqual(OpenSslVerifyResult.Unspecified, observed.VerifyResult);
    }
}
