using System.Net;
using System.Net.Sockets;

using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

/// <summary>
/// Drives <see cref="TcpConnector" /> for the forward proxy a <c>tftp://</c> transfer asks for a
/// CONNECT-UDP tunnel (<see cref="ConnectTarget.ConnectFailureDestination" />, BL-6223): curl 8.22.0
/// names the TFTP server in the connect failure and writes the failed dial with no local end, and
/// reports the connection opened only once the tunnel is.
/// </summary>
public sealed partial class TcpConnectorTests
{
    private static readonly ConnectTarget TunnellingProxyTarget =
        new("127.0.0.1", 45099, UseTls: false) { IsForwardProxy = true, ConnectFailureDestination = "127.0.0.1:45069" };

    [TestMethod]
    public async Task ConnectAsync_ForwardProxyWithADestinationRefuses_NamesTheDestinationAndNoLocalEnd()
    {
        // curl 8.22.0 -sS -v -x http://127.0.0.1:45099 tftp://127.0.0.1:45069/hello.txt (BL-6223):
        // *   Trying 127.0.0.1:45099...
        // * connect to 127.0.0.1 port 45099 from  port 0 failed: Connection refused
        // * Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server
        var events = new RecordingTransferEvents();
        var connector = CreateConnector(new FakeDnsResolver(Loopback), new FakeTcpDialer(), new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, TunnellingProxyTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.AreEqual("Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server", result.ErrorMessage);
        CollectionAssert.AreEqual(
            new[]
            {
                "  Trying 127.0.0.1:45099...",
                "connect to 127.0.0.1 port 45099 from  port 0 failed: Connection refused",
                "Failed to connect to 127.0.0.1:45069 over proxy 127.0.0.1 after 0 ms: Could not connect to server",
            },
            events.Info);
    }

    [TestMethod]
    public async Task ConnectAsync_ForwardProxyWithADestinationConnects_ReportsNoConnectionOpened()
    {
        var events = new RecordingTransferEvents();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new FakeConnection() };
        var connector = CreateConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, TunnellingProxyTarget with { Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsEmpty(events.Opened);
    }

    [TestMethod]
    public async Task ConnectAsync_TlsForwardProxyWithADestinationConnects_ReportsNoConnectionOpened()
    {
        var events = new RecordingTransferEvents();
        var dialer = new FakeTcpDialer { DialOutcome = _ => new FakeConnection() };
        var connector = CreateConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, TunnellingProxyTarget with { UseTls = true, Events = events });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsEmpty(events.Opened);
    }

    [TestMethod]
    public async Task ConnectAsync_DestinationOnATargetThatIsNoForwardProxy_IsIgnored()
    {
        var events = new RecordingTransferEvents();
        var dialer = new FakeTcpDialer { DialOutcome = _ => throw new SocketException((int)SocketError.ConnectionRefused) };
        var connector = CreateConnector(new FakeDnsResolver(Loopback), dialer, new FakeTlsProvider());

        var result = await ConnectLoggedAsync(connector, new ConnectTarget("127.0.0.1", 45099, UseTls: false) { ConnectFailureDestination = "127.0.0.1:45069", Events = events });

        Assert.AreEqual("Failed to connect to 127.0.0.1:45099 after 0 ms: Could not connect to server", result.ErrorMessage);
        StringAssert.Contains(events.Info[1], "from 0.0.0.0 port 0 failed");
    }
}
