using Curl.Extension.Masque.Wire;
using Curl.Extension.Masque.Tunnel;
using Curl.Protocol.Abstractions;

namespace Curl.Extension.Masque;

/// <summary>
/// EXT-151 (BL-6412): a proxy that closes without answering the upgrade fails the open with exit 7 and the
/// words TFTP gives, for the IP-literal target the QUIC dialer now hands the connector by name.
/// </summary>
[TestClass]
public sealed class MasqueProxyRefusalExitCodeTests
{
    private const string Template = "http://127.0.0.1:39944/masque?h={target_host}&p={target_port}";

    [TestMethod]
    public async Task OpenAsync_ProxyClosesWithoutAnswering_IpLiteralTargetFailsWithExit7AndTheClosedMessage()
    {
        var connection = new ScriptedProxyConnection();
        var connector = new RecordingConnector(ConnectResult.Connected(connection));

        var result = await new MasqueDatagramConnector(connector, Template, MasqueTunnelKind.ConnectUdp)
            .OpenAsync("127.0.0.1", 39943, CancellationToken.None);

        Assert.IsNull(result.Channel);
        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("MASQUE proxy closed the connection before answering the connect-udp upgrade", result.ErrorMessage);
    }
}
