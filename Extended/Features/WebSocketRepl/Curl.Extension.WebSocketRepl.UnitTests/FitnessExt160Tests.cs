using Curl.Extension.Abstractions.Transfer;
using Curl.Extension.WebSocketRepl.Session;
using Curl.Extension.WebSocketRepl.Transfer;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.WebSocketRepl;

/// <summary>EXT-160: a failed <c>--ws-repl</c> connect gives the connector's message unchanged, as plain <c>wss://</c> does.</summary>
[TestClass]
public sealed class FitnessExt160Tests
{
    private const string TlsMessage = "schannel: SEC_E_UNTRUSTED_ROOT (0x80090325) - The certificate chain was issued by an authority that is not trusted.";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task ExecuteAsync_TlsConnectFails_KeepsTheConnectorsMessageAndExitCode()
    {
        RecordingConnector connector = new(ConnectResult.Failed(CurlExitCode.PeerFailedVerification, TlsMessage));
        WebSocketReplTransferHook hook = new(_ => new WebSocketReplLineReader(new StringReader(string.Empty)), new FixedRandomSource([1, 2, 3, 4]));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("wss://127.0.0.1:27445/"),
            Output = new MemoryStream(),
            CancellationToken = TestContext.CancellationToken,
        };

        TransferResult result = await hook.ExecuteAsync(
            context, new TransferHookServices(connector, new UnusedListener()), _ => throw new AssertFailedException("curl's handler ran."));

        Assert.AreEqual(CurlExitCode.PeerFailedVerification, result.ExitCode);
        Assert.AreEqual(TlsMessage, result.ErrorMessage);
    }
}
