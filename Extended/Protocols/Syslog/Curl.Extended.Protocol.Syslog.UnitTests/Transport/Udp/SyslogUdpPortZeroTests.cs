using Curl.Extended.Protocol.Syslog.Client;
using Curl.Protocol.Abstractions;

namespace Curl.Extended.Protocol.Syslog.UnitTests.Transport.Udp;

/// <summary>A datagram to port 0 reaches nothing, and Windows sends it without an error (EXT-323).</summary>
[TestClass]
public sealed class SyslogUdpPortZeroTests
{
    [TestMethod]
    public async Task ExecuteAsync_PortZero_EndsWithExit7AndOpensNothing()
    {
        FakeSyslogNetwork network = new();
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("syslog://collector:0/"),
            Output = new MemoryStream(),
            PostData = "one"u8.ToArray(),
        };

        TransferResult result = await new SyslogProtocolHandler(new(network, network, null!, null!), () => "box").ExecuteAsync(context);

        Assert.AreEqual(TransferResult.Failure(CurlExitCode.CouldntConnect, "Failed to connect to collector:0: Could not connect to server"), result);
        Assert.IsEmpty(network.Actions);
    }
}
