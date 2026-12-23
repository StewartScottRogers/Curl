using System.Net;

namespace Curl.Protocol.Abstractions;

/// <summary>
/// <see cref="ConnectionOpenedCapturingTransferEvents.HoldsInfoLine" /> marks the event passed on and keeps the
/// one reported (BL-7052).
/// </summary>
[TestClass]
public sealed class ConnectionOpenedHeldInfoLineTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ReportConnectionOpened_PassesTheEventOnHeldOnlyWhenAskedTo(bool holds)
    {
        var inner = new OpenedRecordingEvents();
        var capturing = new ConnectionOpenedCapturingTransferEvents(inner) { HoldsInfoLine = holds };
        var opened = new ConnectionOpenedEvent
        {
            HostName = "h",
            RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 21),
            LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
            ConnectionNumber = 0,
        };

        capturing.ReportConnectionOpened(opened);

        Assert.AreEqual(holds, inner.Opened!.IsInfoLineHeld);
        Assert.AreEqual(opened, capturing.Opened);
    }

    private sealed class OpenedRecordingEvents : ITransferEvents
    {
        public ConnectionOpenedEvent? Opened { get; private set; }

        public void ReportInfo(string text)
        {
        }

        public void ReportConnectionOpened(ConnectionOpenedEvent opened) => Opened = opened;

        public void ReportConnectionReused(ConnectionReusedEvent reused)
        {
        }

        public void ReportTlsHandshake(TlsHandshakeEvent handshake)
        {
        }

        public void ReportTlsData(ReadOnlySpan<byte> bytes, bool sent)
        {
        }

        public void ReportRequestHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportResponseHeader(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataSent(ReadOnlySpan<byte> bytes)
        {
        }

        public void ReportDataReceived(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
