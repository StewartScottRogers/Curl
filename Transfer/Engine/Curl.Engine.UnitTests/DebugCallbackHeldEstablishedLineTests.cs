using System.Net;
using Curl.Api.Callbacks;
using Curl.Output;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// The debug callback is given no <c>Established connection</c> line for an event whose line the protocol handler
/// writes itself (BL-7052).
/// </summary>
[TestClass]
public sealed class DebugCallbackHeldEstablishedLineTests
{
    [TestMethod]
    public void ReportConnectionOpened_HeldLine_GivesTheCallbackNothing()
    {
        int calls = 0;
        var events = new DebugCallbackTransferEvents(
            (_, _) =>
            {
                calls++;
                return 0;
            },
            TlsBackend.Schannel);

        events.ReportConnectionOpened(new ConnectionOpenedEvent
        {
            HostName = "h",
            RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 21),
            LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
            ConnectionNumber = 0,
            IsInfoLineHeld = true,
        });

        Assert.AreEqual(0, calls);
    }
}
