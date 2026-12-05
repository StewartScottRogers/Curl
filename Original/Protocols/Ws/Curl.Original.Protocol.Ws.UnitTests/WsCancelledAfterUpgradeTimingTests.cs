using Curl.Original.Protocol.Ws.Fakes;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Original.Protocol.Ws;

/// <summary>
/// Pins the report a <c>ws</c> transfer that <c>-m</c> ends after the <c>101</c> carries on its cancellation, which
/// the engine reads for <c>%{time_starttransfer}</c>: the first byte is when the <c>101</c>'s head arrived, as curl
/// 8.22.0 reports it (measured with <c>Record-CurlExchange.ps1 -Script</c>: starttransfer 0.639278 after a
/// 300 ms pause before the reply; BL-6101, BL-6141).
/// </summary>
[TestClass]
public sealed class WsCancelledAfterUpgradeTimingTests
{
    private const string Head101 = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n\r\n";

    [TestMethod]
    public async Task ExecuteAsync_CancelledAfterTheUpgrade_CarriesTheUpgradeTimingsOnTheCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        byte[] reply = [.. (Head101 + "\x81\x02ok").Select(character => (byte)character)];
        var handler = new WsProtocolHandler(new RecordingConnector(ConnectResult.Connected(new ScriptedConnection(reply), null)), new RecordingAuthenticator(), new FixedRandomSource());
        var context = new TransferContext { Url = CurlUrl.Parse("ws://h/"), Output = new CancellingStream(cancellation), TimeProvider = new CountingTimeProvider(), CancellationToken = cancellation.Token };

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        var report = (TransferReport)cancelled.Data["Curl.Engine.TransferReport"]!;
        TransferTimings timings = report.Timings!;
        Assert.AreEqual(101, report.ResponseCode);
        Assert.AreEqual(4, report.DownloadSize);
        Assert.IsGreaterThan(timings.RequestSent!.Value, timings.FirstByteReceived!.Value);
        Assert.IsGreaterThan(timings.FirstByteReceived.Value, timings.Completed);
    }

    // Each timestamp is one later than the one before, so the order they were taken in shows.
    private sealed class CountingTimeProvider : TimeProvider
    {
        private long ticks;

        public override long GetTimestamp() => Interlocked.Increment(ref ticks);
    }
}
