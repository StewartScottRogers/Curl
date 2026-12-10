using System.Net.Sockets;
using Curl.Core;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.WebTransport;

/// <summary>Checks that a reset CONNECT-UDP tunnel fails a WebTransport transfer with exit 56, as for coap and dns (EXT-187, BL-6592, ADR-1546).</summary>
[TestClass]
public sealed class FitnessExt187Tests
{
    [TestMethod]
    public async Task ExecuteAsync_TunnelResetSurfacesAsSocketException_IsARecvErrorWithConnectionReset()
    {
        WebTransportProtocolHandler handler = new((_, _) => throw new SocketException((int)SocketError.ConnectionReset));

        TransferResult result = await handler.ExecuteAsync(new TransferContext
        {
            Url = CurlUrl.Parse("webtransport://127.0.0.1:48053/"),
            Output = new MemoryStream(),
            PostData = "hi"u8.ToArray(),
        });

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual("Recv failure: Connection was reset", result.ErrorMessage);
    }
}
