using System.Net;
using Curl.Protocol.Abstractions;

namespace Curl.Output;

/// <summary>
/// A <see cref="ConnectionOpenedEvent" /> marked <see cref="ConnectionOpenedEvent.IsInfoLineHeld" /> writes no
/// line: the protocol handler writes it itself, later (BL-7052).
/// </summary>
[TestClass]
public sealed class HeldEstablishedLineTests
{
    private static readonly ConnectionOpenedEvent Held = new()
    {
        HostName = "h",
        RemoteEndPoint = new IPEndPoint(IPAddress.Loopback, 21),
        LocalEndPoint = new IPEndPoint(IPAddress.Loopback, 50000),
        ConnectionNumber = 0,
        IsInfoLineHeld = true,
    };

    [TestMethod]
    public void ReportConnectionOpened_HeldLineOnTheVerboseWriter_WritesNothing()
    {
        var output = new MemoryStream();

        new VerboseTransferEventWriter(output, writesDataLines: true, TlsBackend.Schannel).ReportConnectionOpened(Held);

        Assert.AreEqual(0, output.Length);
    }

    [TestMethod]
    public void ReportConnectionOpened_HeldLineOnTheTraceWriter_WritesNothing()
    {
        var output = new MemoryStream();

        new TraceTransferEventWriter(output, TraceDumpFormat.TextOnly, writesTimestamps: false, TimeProvider.System, TlsBackend.Schannel)
            .ReportConnectionOpened(Held);

        Assert.AreEqual(0, output.Length);
    }
}
