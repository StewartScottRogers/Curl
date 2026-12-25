namespace Curl.Protocol.Abstractions;

/// <summary><see cref="InfoLineStoppingTransferEvents" /> passes a line with its once-only prefix on one time (BL-7299).</summary>
[TestClass]
public sealed class InfoLineStoppingTransferEventsOnceTests
{
    [TestMethod]
    public void ReportInfo_WithAOnceOnlyPrefix_DropsTheSecondSuchLineAndKeepsEveryOther()
    {
        var recorded = new RecordedInfo();
        var events = new InfoLineStoppingTransferEvents(recorded, "Connection timed out after ");

        events.ReportInfo("Connection timed out after 3000 milliseconds");
        events.ReportInfo("Trying");
        events.ReportInfo("Trying");
        events.ReportInfo("Connection timed out after 3009 milliseconds");

        Assert.AreEqual("Connection timed out after 3000 milliseconds", events.WrittenOnceLine);

        CollectionAssert.AreEqual(new[] { "Connection timed out after 3000 milliseconds", "Trying", "Trying" }, recorded.Lines);
    }

    private sealed class RecordedInfo : ITransferEvents
    {
        public List<string> Lines { get; } = [];

        public void ReportInfo(string text) => Lines.Add(text);

        public void ReportConnectionOpened(ConnectionOpenedEvent opened)
        {
        }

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
