namespace Curl.Protocol.Abstractions;

/// <summary><see cref="InfoLineStoppingTransferEvents" /> tells whether an address was tried after a failed connect (BL-7342).</summary>
[TestClass]
public sealed class InfoLineStoppingTransferEventsTryingAgainTests
{
    private const string Trying = "  Trying 127.0.0.1:443...";

    private const string Failed = "Failed to connect to localhost:443 after 1 ms: Could not connect to server";

    [TestMethod]
    [DataRow(false, DisplayName = "no line")]
    [DataRow(false, Trying, Failed, DisplayName = "tried before the failure only")]
    [DataRow(false, Failed, "Connection timed out after 4000 milliseconds", DisplayName = "no try after the failure")]
    [DataRow(true, Trying, Failed, Trying, DisplayName = "tried after the failure")]
    public void ReportedTryingAfterFailedToConnect_TellsWhetherAnAddressWasTriedAfterAFailure(bool expected, params string[] lines)
    {
        var events = new InfoLineStoppingTransferEvents(NoTransferEvents.Instance);

        foreach (string line in lines)
        {
            events.ReportInfo(line);
        }

        Assert.AreEqual(expected, events.ReportedTryingAfterFailedToConnect);
    }
}
