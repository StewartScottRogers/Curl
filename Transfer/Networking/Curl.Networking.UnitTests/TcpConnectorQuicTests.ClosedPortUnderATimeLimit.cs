using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Tls;

namespace Curl.Networking;

/// <summary>
/// curl's Schannel build under <c>--http3-only</c> to a UDP port nothing listens on ends with exit 56 whatever time limit
/// is set, when the limit is not spent first (BL-7333; measured, the official curl 8.24.0 with <c>-k</c> or <c>--cacert</c>).
/// </summary>
public sealed partial class TcpConnectorQuicTests
{
    [TestMethod]
    [DataRow(false, DisplayName = "--connect-timeout")]
    [DataRow(true, DisplayName = "-m")]
    public async Task ConnectMultiplexedAsync_WhenNothingListensAndATimeLimitIsSet_FailsWithExit56AsWithout(bool limitIsMaxTime)
    {
        var limit = TimeSpan.FromSeconds(3);
        var opener = new QuicServerChannelOpener { ReceiveFailure = new SocketException((int)SocketError.ConnectionReset) };
        var clock = new ManualTimeProvider();
        var connector = new TcpConnector(
            new FakeDnsResolver(System.Net.IPAddress.Loopback),
            new FakeTcpDialer(),
            new FakeTlsProvider(),
            clock,
            connectTimeout: limit,
            quicDialer: new QuicDialer(opener, new TlsClientOptions(Insecure: true), true, clock, SystemTlsRandomSource.Instance))
        {
            IsConnectLimitMaxTime = limitIsMaxTime,
            GivenConnectTimeout = limitIsMaxTime ? null : limit,
        };

        var result = await ConnectMultiplexedAsync(connector, Target(), writesErrorMessage: false);

        Assert.AreEqual(
            (CurlExitCode.RecvError, "Failed to connect to quic.test:443 after 0 ms: Failure when receiving data from the peer"),
            (result.ExitCode, result.ErrorMessage));
    }
}
