using System.Net;
using System.Net.Sockets;
using Curl.Original.Protocol.Tftp.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Tftp;

/// <summary>
/// BL-6404 (STD-298): a download whose first resolved address (<c>::1</c>) answers with an ICMP port
/// unreachable ends with exit 7 and <c>Received too short packet</c>, as curl 8.23.0 on Windows does for
/// <c>tftp://localhost</c> when the server listens only on IPv4. The handler sends only to that address and
/// reports only that address, never another one.
/// </summary>
[TestClass]
public sealed class TftpIcmpUnreachableAddressFallbackTests
{
    private static readonly IPEndPoint FirstAddress = new(IPAddress.IPv6Loopback, 39607);

    private readonly ManualTimeProvider clock = new();

    [TestMethod]
    public async Task ExecuteAsync_FirstAddressRefusesEveryDatagram_EndsWithExit7TooShortPacketAndNamesOnlyThatAddress()
    {
        var refusals = Enumerable.Repeat(FallsSilentDatagramChannel.Refusal(SocketError.ConnectionReset), 60).ToArray();
        var channel = new FallsSilentDatagramChannel(FirstAddress, clock, refusals);
        var events = new RecordingTransferEvents();
        var context = new TransferContext
        {
            Events = events,
            Url = CurlUrl.Parse("tftp://localhost:39607/hello.txt"),
            Output = new MemoryStream(),
            TimeProvider = clock,
        };

        var result = await new TftpProtocolHandler(new RecordingDatagramConnector(DatagramOpenResult.Opened(channel))).ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Received too short packet", result.ErrorMessage);
        Assert.IsTrue(channel.Sent.All(sent => FirstAddress.Equals(sent.Destination)));
        Assert.IsTrue(events.Steps.Any(step => step.Contains("Established connection to localhost (::1 port 39607)", StringComparison.Ordinal)));
        Assert.IsTrue(events.Steps.Count(step => step == "Received too short packet") > 1);
        Assert.IsFalse(events.Steps.Any(step => step.Contains("127.0.0.1", StringComparison.Ordinal)));
    }
}
