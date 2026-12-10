using System.Net;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// STD-400 (BL-6632): curl's OpenSSL build starts <c>%{ssl_verify_result}</c> at 1 and changes it only when
/// verification has run, so a <c>--cacert</c> it cannot load (exit 77) or a handshake that fails before the
/// server certificate is judged (exit 35) still prints <c>1</c>; Windows' Schannel build prints <c>0</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd400Tests
{
    private static readonly IPEndPoint ServerEndPoint = new(IPAddress.Loopback, 443);

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildServerEndsBeforeVerification_ReportsVerifyResultOne()
    {
        var (result, events) = await HandshakeWithServerThatHangsUpAsync(caCertificateFile: null, matchesSchannelBuild: false);

        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode, result.ErrorMessage);
        CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_SchannelBuildServerEndsBeforeVerification_ReportsNoVerifyResult()
    {
        var (result, events) = await HandshakeWithServerThatHangsUpAsync(caCertificateFile: null, matchesSchannelBuild: true);

        Assert.IsNull(result.Connection);
        Assert.AreEqual(0, events.VerifyResults.Count);
    }

    [TestMethod]
    public async Task AuthenticateAsClientAsync_OpenSslBuildCaFileCannotBeLoaded_FailsWithExit77AndVerifyResultOne()
    {
        var caFile = Path.Combine(Path.GetTempPath(), $"bl6632-{Guid.NewGuid():N}.pem");
        await File.WriteAllTextAsync(caFile, "not a certificate");
        try
        {
            var (result, events) = await HandshakeWithServerThatHangsUpAsync(caFile, matchesSchannelBuild: false);

            Assert.AreEqual(CurlExitCode.SslCacertBadfile, result.ExitCode, result.ErrorMessage);
            CollectionAssert.AreEqual(new[] { (1L, false) }, events.VerifyResults);
        }
        finally
        {
            File.Delete(caFile);
        }
    }

    private static async Task<(ConnectResult Result, RecordingTransferEvents Events)> HandshakeWithServerThatHangsUpAsync(
        string? caCertificateFile, bool matchesSchannelBuild)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        await server.DisposeAsync();
        var provider = new SslStreamTlsProvider(new TlsClientOptions(CaCertificateFile: caCertificateFile, SkipRevocationCheck: true), matchesSchannelBuild);
        var events = new RecordingTransferEvents();

        var result = await provider.AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), "localhost", events, CancellationToken.None);
        return (result, events);
    }
}
