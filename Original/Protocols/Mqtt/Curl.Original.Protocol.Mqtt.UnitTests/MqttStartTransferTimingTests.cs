using System.Text;
using Curl.Original.Protocol.Mqtt.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Mqtt;

/// <summary>
/// Pins STD-269 (BL-6229): an mqtt transfer's starttransfer is when the first PUBLISH body byte
/// arrived, as curl 8.23.0 prints it (measured against a loopback broker: 0.16 s for a retained
/// message that arrived after the connect), and a transfer that receives nothing, such as a
/// publish, prints 0.
/// </summary>
[TestClass]
public sealed class MqttStartTransferTimingTests
{
    [TestMethod]
    public async Task ExecuteAsync_Subscribe_ReportsStarttransferAtTheFirstPublishWrite()
    {
        ScriptedConnection connection = new(Bytes(0x20, 2, 0, 0), Bytes(0x90, 3, 0, 1, 0), Bytes(0x30, 4, 0, 1), "tA"u8.ToArray());
        TransferContext context = new() { Url = CurlUrl.Parse("mqtt://h/t"), Output = new RecordingStream(), TimeProvider = new TickingClock() };

        TransferResult result = await new MqttProtocolHandler(FakeConnector.For(connection), () => "PBadK4E3").ExecuteAsync(context);

        TransferTimings timings = result.Report!.Timings!;
        Assert.IsGreaterThan(timings.RequestReady!.Value, timings.FirstByteReceived!.Value);
        Assert.IsGreaterThan(timings.FirstByteReceived.Value, timings.Completed);
    }

    [TestMethod]
    public async Task ExecuteAsync_Publish_ReportsNoStarttransfer()
    {
        ScriptedConnection connection = new(Bytes(0x20, 2, 0, 0));
        TransferContext context = new()
        {
            Url = CurlUrl.Parse("mqtt://h/t"),
            Output = new RecordingStream(),
            PostData = Encoding.ASCII.GetBytes("hi"),
            TimeProvider = new TickingClock(),
        };

        TransferResult result = await new MqttProtocolHandler(FakeConnector.For(connection), () => "PBadK4E3").ExecuteAsync(context);

        Assert.IsNull(result.Report!.Timings!.FirstByteReceived);
        Assert.IsNotNull(result.Report.Timings.RequestReady);
    }

    private static byte[] Bytes(params byte[] bytes) => bytes;

    // A clock one millisecond further on at every reading.
    private sealed class TickingClock : TimeProvider
    {
        private long now;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Add(ref now, TimeSpan.TicksPerMillisecond);
    }
}
