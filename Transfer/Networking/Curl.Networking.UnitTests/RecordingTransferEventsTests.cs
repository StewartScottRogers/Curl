using Curl.Networking.Fakes;

namespace Curl.Networking;

/// <summary>
/// Pins that <see cref="RecordingTransferEvents" /> keeps every line two dials of a race report at the same moment
/// (BL-7392).
/// </summary>
[TestClass]
public sealed class RecordingTransferEventsTests
{
    private const int LinesEach = 50_000;

    [TestMethod]
    public async Task ReportInfo_TwoThreadsAtOnce_KeepsEveryLine()
    {
        var events = new RecordingTransferEvents();
        using var start = new Barrier(2);

        void Report(string line)
        {
            start.SignalAndWait();
            for (var index = 0; index < LinesEach; index++)
            {
                events.ReportInfo(line);
            }
        }

        await Task.WhenAll(Task.Run(() => Report("first")), Task.Run(() => Report("second")));

        Assert.HasCount(2 * LinesEach, events.Info);
        Assert.HasCount(2 * LinesEach, events.Transcript);
        Assert.AreEqual(LinesEach, events.Info.Count(line => line == "first"));
        Assert.AreEqual(LinesEach, events.Info.Count(line => line == "second"));
    }
}
