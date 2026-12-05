using Curl.Original.Protocol.Mqtt.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Mqtt;

/// <summary>
/// Pins the timings of an mqtt subscribe that the <c>-m</c> limit ends (BL-6406, fitness finding
/// STD-269). Measured with curl 8.23.0 against a loopback broker: with no retained message,
/// <c>-m 2</c> prints <c>pt = st = total</c> (2.011); with one that arrived at once, <c>pt</c> is
/// about the total and <c>st</c> is when the message arrived (0.045).
/// </summary>
[TestClass]
public sealed class MqttSubscribeTimeoutTimingsTests
{
    [TestMethod]
    public async Task ExecuteAsync_SubscribeTimedOutWithNothingReceived_StampsPretransferAndStarttransferAtTheTotal()
    {
        ScriptedConnection connection = new(new byte[] { 0x20, 2, 0, 0 });
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("mqtt://h/t"),
            Output = new RecordingStream(),
            MaxTime = TimeSpan.FromSeconds(2),
            CancellationToken = new CancellationToken(canceled: true),
            TimeProvider = new TickingClock(),
        };

        TransferResult result = await new MqttProtocolHandler(FakeConnector.For(connection), () => "PBadK4E3").ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_SubscribeTimedOutAfterAMessage_StampsPretransferAtTheTotalAndStarttransferAtTheMessage()
    {
        using CancellationTokenSource timeout = new();
        ScriptedConnection connection = new(new byte[] { 0x20, 2, 0, 0 }, new byte[] { 0x90, 3, 0, 1, 0 }, new byte[] { 0x30, 4, 0, 1, (byte)'t', (byte)'A' });
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("mqtt://h/t"),
            Output = new RecordingStream(),
            MaxTime = TimeSpan.FromSeconds(2),
            CancellationToken = timeout.Token,
            Progress = new CancellingProgress(timeout),
            TimeProvider = new TickingClock(),
        };

        TransferResult result = await new MqttProtocolHandler(FakeConnector.For(connection), () => "PBadK4E3").ExecuteAsync(context);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.IsLessThan(timings.Completed, timings.FirstByteReceived!.Value);
        Assert.IsGreaterThan(timings.Started, timings.FirstByteReceived.Value);
    }

    // A clock one millisecond further on at every reading.
    private sealed class TickingClock : TimeProvider
    {
        private long now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Add(ref now, TimeSpan.TicksPerMillisecond);
    }

    private sealed class CancellingProgress(CancellationTokenSource source) : ITransferProgress
    {
        public void ReportTransferStarted()
        {
        }

        public void ReportDownloaded(long bytesSoFar, long? expectedTotal) => source.Cancel();

        public void ReportUploaded(long bytesSoFar, long? expectedTotal)
        {
        }
    }
}
