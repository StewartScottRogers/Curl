using System.Net.Sockets;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>
/// EXT-197: the refusal of a closed UDP port (the connector's own <see cref="SocketException" /> subtype) is left to the engine,
/// which reports the connect failure, exit 7, where Windows used to report it as the exit 56 of a reset tunnel.
/// </summary>
[TestClass]
public sealed class FitnessExt197PortUnreachableTests
{
    [TestMethod]
    public async Task ExecuteAsync_ClosedUdpPortRefusal_IsNotMistakenForAResetTunnel()
    {
        WebTransportProtocolHandler handler = new((_, _) => throw new PortRefusal());

        await Assert.ThrowsExactlyAsync<PortRefusal>(async () => await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("webtransport://127.0.0.1:48053/"),
            Output = new MemoryStream(),
            PostData = "hi"u8.ToArray(),
        }));
    }

    private sealed class PortRefusal() : SocketException((int)SocketError.ConnectionReset);
}
