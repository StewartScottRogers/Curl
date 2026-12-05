using System.Net;
using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Checks that <see cref="ConnectionEndPointRecorder.Clear" /> forgets the earlier transfer's datagram channel, so a
/// later transfer records its own and is not taken for one that opened a channel (BL-6102).
/// </summary>
[TestClass]
public sealed class ConnectionEndPointRecorderDatagramClearTests
{
    [TestMethod]
    public void Clear_AfterADatagramChannel_ForgetsIt()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordDatagramChannel(new IPEndPoint(IPAddress.Loopback, 50505), 5);

        recorder.Clear();

        Assert.IsNull(recorder.DatagramLocalEndPoint);
        Assert.IsNull(recorder.DatagramOpenedAt);
    }

    [TestMethod]
    public void RecordDatagramChannel_AfterClear_RecordsTheNextChannel()
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordDatagramChannel(new IPEndPoint(IPAddress.Loopback, 50505), 5);
        recorder.Clear();
        IPEndPoint next = new(IPAddress.Loopback, 50506);

        bool recorded = recorder.RecordDatagramChannel(next, 9);

        Assert.IsTrue(recorded);
        Assert.AreEqual(next, recorder.DatagramLocalEndPoint);
        Assert.AreEqual(9, recorder.DatagramOpenedAt);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectFailsAfterAnEarlierTransferOpenedAChannel_StampsThePhasesAtTheEnd()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler datagramTransfer = new(
            new RecordingProtocolHandler("tftp", context =>
            {
                recorder.RecordDatagramChannel(null, context.TimeProvider.GetTimestamp());
                return ValueTask.FromResult(TransferResult.Success(0));
            }),
            recorder);
        EndPointReportingProtocolHandler failedConnect = new(
            new RecordingProtocolHandler("ftp", _ => ValueTask.FromResult(
                TransferResult.Failure(CurlExitCode.CouldntConnect, "x") with { Report = new TransferReport() })),
            recorder);
        await datagramTransfer.ExecuteAsync(ContextOf("tftp", time));
        time.Advance(7);

        TransferResult result = await failedConnect.ExecuteAsync(ContextOf("ftp", time));

        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNull(timings.Connect);
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    private static TransferContext ContextOf(string scheme, TimeProvider time) => new()
    {
        Url = CurlUrl.Parse($"{scheme}://example.test/"),
        Output = Stream.Null,
        TimeProvider = time,
    };
}
