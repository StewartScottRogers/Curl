using Curl.Original.Protocol.Dict.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Dict;

/// <summary>
/// Pins <c>%{time_starttransfer}</c> of a DICT transfer: when the first read of the reply returned, after the
/// request was sent, as curl 8.22.0 reports it (measured with <c>Record-CurlExchange.ps1 -Script</c> pausing
/// 300 ms before the reply: pretransfer 0.001154, starttransfer 0.690734, total 1.010378; BL-6141).
/// </summary>
[TestClass]
public sealed class DictStartTransferTimingTests
{
    private static readonly ConnectTimings Reached = new(1, 2, 3, null);

    [TestMethod]
    public async Task ExecuteAsync_ReplyArrives_StampsTheFirstByteAfterTheRequestWasSent()
    {
        TransferResult result = await RunAsync(noBody: false);

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.IsGreaterThan(timings.RequestSent!.Value, timings.FirstByteReceived!.Value);
        Assert.IsGreaterThan(timings.FirstByteReceived.Value, timings.Completed);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoBody_StampsTheFirstByteWhenTheRequestStarted()
    {
        TransferResult result = await RunAsync(noBody: true);

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(timings.RequestSent, timings.FirstByteReceived);
    }

    private static async Task<TransferResult> RunAsync(bool noBody)
    {
        var connection = new ScriptedConnection("150 1 definitions\r\n250 ok\r\n"u8.ToArray());
        var context = new TransferContext { Url = CurlUrl.Parse("dict://127.0.0.1:41628/d:x"), Output = new MemoryStream(), NoBody = noBody, TimeProvider = new AdvancingTimeProvider() };
        return await new DictProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection, Reached))).ExecuteAsync(context);
    }

    // A clock that moves 1000 ticks on every reading, so every later stamp is greater than every earlier one.
    private sealed class AdvancingTimeProvider : TimeProvider
    {
        private long now;

        public override long GetTimestamp() => now += 1000;
    }
}
