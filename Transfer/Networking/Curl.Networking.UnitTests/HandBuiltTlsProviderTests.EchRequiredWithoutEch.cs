using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

// BL-6538: a server's ech_required alert (fatal alert 121) when no --ech was given is any other
// fatal alert: exit 35 with the build's own text, not exit 101 and not a null reference.
// Measured against a stand-in sending 15 03 03 00 02 02 79: curl 8.23.0 (Schannel) prints
// SEC_E_ILLEGAL_MESSAGE, curl 8.18.0 (OpenSSL 3.5.5) prints reason(1121).
public sealed partial class HandBuiltTlsProviderTests
{
    private const string SchannelIllegalMessageText =
        "schannel: next InitializeSecurityContext failed: SEC_E_ILLEGAL_MESSAGE (0x80090326) - This error usually occurs when a fatal SSL/TLS alert is received (e.g. handshake failed). More detail may be available in the Windows System event log.";

    [TestMethod]
    [DataRow(true, SchannelIllegalMessageText)]
    [DataRow(false, "TLS connect error: error:0A000461:SSL routines::reason(1121)")]
    public async Task AuthenticateAsClientAsync_WithAnEchRequiredAlertAndNoEchOffered_FailsWithExit35AndTheBuildsAlertText(bool schannelBuild, string expectedMessage)
    {
        var (client, server) = InMemoryDuplexStream.CreatePair();
        var serverTask = Task.Run(async () =>
        {
            var header = new byte[5];
            await server.ReadExactlyAsync(header);
            await server.ReadExactlyAsync(new byte[(header[3] << 8) | header[4]]);
            await server.WriteAsync(new byte[] { 0x15, 0x03, 0x03, 0x00, 0x02, 0x02, 0x79 });
            await server.CopyToAsync(Stream.Null);
        });
        var events = new RecordingTransferEvents();
        Diagnostics.Arrange("build", schannelBuild ? "Schannel" : "OpenSSL");
        Diagnostics.Arrange("Ech", "(none)");
        Diagnostics.Arrange("server answer", "fatal alert 121 ech_required");

        ConnectResult result;
        using (Diagnostics.Phase("TLS handshake"))
        {
            result = await Provider(new TlsClientOptions(Insecure: true), schannelBuild ? SchannelBuild : OpenSslBuild)
                .AuthenticateAsClientAsync(new StreamConnection(client, ServerEndPoint), EchHost, events, false, Http11, CancellationToken.None);
        }

        ActConnectResult(result);
        Diagnostics.Assert("exit code", CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(CurlExitCode.SslConnectError, result.ExitCode);
        Assert.AreEqual(expectedMessage, result.ErrorMessage);
        Assert.IsFalse(events.Info.Any(line => line.StartsWith("ECH:", StringComparison.Ordinal)));
        await IgnoreFailureAsync(serverTask);
    }
}
