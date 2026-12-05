using System.Net;
using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// An extended protocol's transfer reports <c>%{time_pretransfer}</c> as its setup time and
/// <c>%{time_starttransfer}</c> as its first body write, while a curl scheme keeps both at the end
/// (EXT-097, ADR-1478).
/// </summary>
[TestClass]
public sealed class Ext097ReceiveTimingsTests
{
    private static readonly IPEndPoint Remote = new(IPAddress.Loopback, 4222);

    [TestMethod]
    public async Task ExecuteAsync_ExtendedReceiveEndedByMaxTime_StampsSetupAndFirstWrite_EXT097()
    {
        TransferTimings timings = await CancelledTimingsOfAsync("nats://127.0.0.1/s", new ConnectTimings(0, 1, 5, null), writes: true);

        Assert.AreEqual(5, timings.RequestReady);
        Assert.AreEqual(25, timings.FirstByteReceived);
        Assert.AreEqual(55, timings.Completed);
    }

    [TestMethod]
    public async Task ExecuteAsync_ExtendedReceiveOverTls_IsReadyWhenTheHandshakeCompletes_EXT097()
    {
        TransferTimings timings = await CancelledTimingsOfAsync("natss://127.0.0.1/s", new ConnectTimings(0, 1, 5, 9), writes: true);

        Assert.AreEqual(9, timings.RequestReady);
    }

    [TestMethod]
    public async Task ExecuteAsync_ExtendedReceiveWithNothingWritten_ReportsNoFirstByte_EXT097()
    {
        TransferTimings timings = await CancelledTimingsOfAsync("nats://127.0.0.1/s", new ConnectTimings(0, 1, 5, null), writes: false);

        Assert.AreEqual(5, timings.RequestReady);
        Assert.IsNull(timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_ExtendedConnectNeverCompleted_IsReadyAtTheEnd_EXT097()
    {
        TransferTimings timings = await CancelledTimingsOfAsync("nats://127.0.0.1/s", new ConnectTimings(0, 1, null, null), writes: false);

        Assert.AreEqual(timings.Completed, timings.RequestReady);
    }

    [TestMethod]
    public async Task ExecuteAsync_CurlSchemeReceiveThatSucceeds_StampsBothAtTheEnd_EXT097()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        MemoryStream body = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("mqtt", async context =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(25);
                await context.Output.WriteAsync("x"u8.ToArray());
                time.Advance(30);
                return TransferResult.Success(1);
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, "mqtt://127.0.0.1/t", new FirstWriteStampingStream(body, time)));

        Assert.AreEqual(55, result.Report!.Timings!.RequestReady);
        Assert.AreEqual(55, result.Report.Timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_ExtendedTransferThatSendsOnlyAndSucceeds_ReceivesItsFirstByteAtTheEnd_EXT097()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(0));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, "nats://127.0.0.1/s", new MemoryStream()));

        Assert.AreEqual(5, result.Report!.Timings!.RequestReady);
        Assert.AreEqual(20, result.Report.Timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task FirstWriteStampingStream_Writes_StampTheFirstNonEmptyOneAndPassEveryByteOn()
    {
        ManualTimeProvider time = new();
        MemoryStream inner = new();
        FirstWriteStampingStream stream = new(inner, time);

        time.Advance(1);
        stream.Write([], 0, 0);
        Assert.IsNull(stream.FirstWriteAt);
        time.Advance(2);
        stream.Write("ab"u8.ToArray(), 0, 2);
        time.Advance(3);
        await stream.WriteAsync("c"u8.ToArray(), 0, 1, CancellationToken.None);
        await stream.WriteAsync("d"u8.ToArray().AsMemory());
        stream.Flush();
        await stream.FlushAsync();

        Assert.AreEqual(3, stream.FirstWriteAt);
        CollectionAssert.AreEqual("abcd"u8.ToArray(), inner.ToArray());
    }

    [TestMethod]
    public void FirstWriteStampingStream_OtherMembers_AreTheInnerStreams()
    {
        MemoryStream inner = new();
        inner.Write("abc"u8);
        FirstWriteStampingStream stream = new(inner, TimeProvider.System);

        stream.Position = 1;
        byte[] read = new byte[1];
        Assert.AreEqual(1, stream.Read(read, 0, 1));
        Assert.AreEqual((byte)'b', read[0]);
        Assert.AreEqual(0, stream.Seek(0, SeekOrigin.Begin));
        Assert.AreEqual(0, stream.Position);
        stream.SetLength(2);

        Assert.AreEqual(2, stream.Length);
        Assert.IsTrue(stream.CanRead);
        Assert.IsTrue(stream.CanSeek);
        Assert.IsTrue(stream.CanWrite);
    }

    // -m ends the receive at 55: connected, a body write at 25 when it writes, then nothing more.
    private static async Task<TransferTimings> CancelledTimingsOfAsync(string url, ConnectTimings connect, bool writes)
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(CurlUrl.Parse(url).Scheme, async context =>
            {
                recorder.Record(null, Remote, false, connect);
                time.Advance(25);
                await context.Output.WriteAsync(writes ? "x"u8.ToArray() : []);
                time.Advance(30);
                throw new OperationCanceledException();
            }),
            recorder);
        TransferContext context = ContextOf(time, url, new FirstWriteStampingStream(new MemoryStream(), time));

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(async () => await handler.ExecuteAsync(context));

        return EndPointReportingProtocolHandler.ReportCarriedBy(cancelled)!.Timings!;
    }

    private static TransferContext ContextOf(TimeProvider time, string url, Stream output) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = output,
        TimeProvider = time,
    };
}
