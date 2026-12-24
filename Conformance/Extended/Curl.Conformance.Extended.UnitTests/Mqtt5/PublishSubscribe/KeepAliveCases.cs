using Curl.Conformance.Extended.Harness;
using Curl.Conformance.Extended.Mqtt5;
using Curl.Conformance.Extended.Mqtt5.Connack;
using Curl.Conformance.Extended.Mqtt5.PublishSubscribe;
using Curl.Conformance.Extended.UnitTests.Harness;
using Curl.Console;

namespace Curl.Conformance.Extended.UnitTests.Mqtt5.PublishSubscribe;

/// <summary>
/// PINGREQ and PINGRESP while a subscribing curl waits (OASIS MQTT Version 5.0 sections 3.1.2.10, 3.12 and 3.13,
/// BL-4485), on a CONNACK's Server Keep Alive of one or two seconds, so curl pings every half or whole second of a clock
/// that passes each interval when the case says so.
/// </summary>
[TestClass]
public sealed class KeepAliveCases
{
    private static readonly byte[] KeepAliveOneSecond =
        Mqtt5ConnAckBytes.Build(0, 0, Mqtt5ConnAckBytes.TwoByteProperty(Mqtt5ConnAckBytes.ServerKeepAlive, 1));

    // Nothing shows when curl has read a PINGRESP, so the case gives it this long on the computer's own clock (BL-7324).
    private static readonly TimeSpan PingResponseReadTime = TimeSpan.FromSeconds(2);

    private static readonly byte[] KeepAliveTwoSeconds =
        Mqtt5ConnAckBytes.Build(0, 0, Mqtt5ConnAckBytes.TwoByteProperty(Mqtt5ConnAckBytes.ServerKeepAlive, 2));

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT5-3.12-1")]
    public async Task Subscribe_ServerKeepAlive_PingsAgainEachIntervalAndAcceptsEachPingresp()
    {
        int pings = 0;
        Dictionary<int, Func<Mqtt5WirePacket, byte[]>> responders = new()
        {
            [Mqtt5WirePacket.Subscribe] = _ => Mqtt5PublishSubscribeBytes.SubAck(1, 0x00),
            [PublishSubscribeRun.PingReq] = _ => ++pings == 2 ? PublishSubscribeRun.NormalDisconnect : Mqtt5PublishSubscribeBytes.PingResp,
        };
        Mqtt5ReferenceBroker broker = new(KeepAliveTwoSeconds, responders);
        CurlRunResult result = await RunPassingTwoPingIntervalsAsync(broker, TimeSpan.FromSeconds(1), afterFirstPing: PingResponseReadTime);

        PublishSubscribeRun.AssertSucceeded(result, string.Empty);
        CollectionAssert.AreEqual(
            new[] { Mqtt5WirePacket.Connect, Mqtt5WirePacket.Subscribe, PublishSubscribeRun.PingReq, PublishSubscribeRun.PingReq },
            PublishSubscribeRun.TypesOf(broker));
        CollectionAssert.AreEqual(new byte[] { 0xC0, 0x00, 0xC0, 0x00 }, result.Exchanges.Single().ClientBytes[^4..]);
    }

    [TestMethod]
    [SpecRequirement("Mqtt5:MQTT5-3.1.2.10-1")]
    public Task Subscribe_NoPingrespWithinTheInterval_ClosesTheConnectionWithDisconnect0x8D() =>
        PublishSubscribeRun.Known.RunCaseAsync(["Mqtt5:MQTT5-3.1.2.10-1"], async () =>
        {
            Dictionary<int, Func<Mqtt5WirePacket, byte[]>> responders = new()
            {
                [Mqtt5WirePacket.Subscribe] = _ => Mqtt5PublishSubscribeBytes.SubAck(1, 0x00),
            };
            Mqtt5ReferenceBroker broker = new(KeepAliveOneSecond, responders);
            CurlRunResult result = await RunPassingTwoPingIntervalsAsync(broker, TimeSpan.FromSeconds(0.5), afterFirstPing: TimeSpan.Zero);

            Assert.AreEqual(8, result.ExitCode, System.Text.Encoding.UTF8.GetString(result.StandardError));
            CollectionAssert.AreEqual(
                new[] { Mqtt5WirePacket.Connect, Mqtt5WirePacket.Subscribe, PublishSubscribeRun.PingReq, Mqtt5WirePacket.Disconnect },
                PublishSubscribeRun.TypesOf(broker));
            PublishSubscribeRun.AssertEndedWithDisconnect(broker, 0x8D);
        });

    private static Task<CurlRunResult> RunPassingTwoPingIntervalsAsync(Mqtt5ReferenceBroker broker, TimeSpan pingInterval, TimeSpan afterFirstPing)
    {
        string[] arguments = ["-sS", "mqtt5://localhost/t"];
        return UnmovingClockRun.EndingAsync(PassTwoPingIntervalsAsync(), arguments, UnmovingClockRun.HangLimit);

        async Task<CurlRunResult> PassTwoPingIntervalsAsync()
        {
            PingTimerClock clock = new(pingInterval);
            Task<CurlRunResult> run = ExtendedConformanceHarness.RunAsync(InProcessCurl.RunAsync, [ReferenceRoute.Tcp(1883, broker)], arguments, timeProvider: clock);
            await clock.PassNextPingIntervalAsync(run);
            await clock.WaitForNextPingIntervalAsync(run);
            await Task.Delay(afterFirstPing);
            await clock.PassNextPingIntervalAsync(run);
            return await run;
        }
    }
}
