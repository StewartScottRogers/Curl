using Curl.Networking.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Networking;

[TestClass]
public sealed class HeldInfoLineEventsTests
{
    [TestMethod]
    public void ReportTo_WritesTheInfoLinesInOrderAndNoOtherEvent()
    {
        var held = new HeldInfoLineEvents();
        var events = new RecordingTransferEvents();

        held.ReportInfo("first");
        held.ReportConnectionOpened(default!);
        held.ReportConnectionReused(default!);
        held.ReportTlsHandshake(default!);
        held.ReportTlsData([1], sent: true);
        held.ReportRequestHeader([1]);
        held.ReportResponseHeader([1]);
        held.ReportDataSent([1]);
        held.ReportDataReceived([1]);
        held.ReportInfo("second");
        Assert.IsEmpty(events.Transcript);
        held.ReportTo(events);

        CollectionAssert.AreEqual(new[] { "* first", "* second" }, events.Transcript);
    }
}
