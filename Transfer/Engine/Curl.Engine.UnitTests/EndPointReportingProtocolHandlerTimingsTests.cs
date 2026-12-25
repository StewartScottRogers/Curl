using System.Net;
using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Checks that the engine path gives a report without timings its connect time, total time and upload size (BL-5410).
/// </summary>
[TestClass]
public sealed class EndPointReportingProtocolHandlerTimingsTests
{
    private static readonly IPEndPoint Remote = new(IPAddress.Loopback, 6379);

    [TestMethod]
    public async Task ExecuteAsync_ReportHasNoTimings_StampsConnectTotalAndUploadSize()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("redis", _ =>
            {
                time.Advance(5);
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(2));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2, 3]));

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(25, timings.Completed - timings.Started);
        Assert.AreEqual(5, timings.Connect!.Connected);
        Assert.AreEqual(3, result.Report.UploadSize);
        Assert.AreEqual(2, result.Report.DownloadSize);
    }

    // EXT-227 (BL-6905): a handler that upgrades its own connection in-stream reports when, and that is %{time_appconnect}.
    [TestMethod]
    public async Task ExecuteAsync_HandlerReportsAnInStreamTlsUpgrade_StampsItAsTheHandshakeEndAndTheTransferReadyAfterIt()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { TlsUpgradeCompletedAt = 12 } });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time));

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(12, timings.Connect!.TlsHandshakeCompleted);
        Assert.AreEqual(12, timings.RequestReady);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectorSecuredTheConnectionItself_KeepsItsHandshakeEnd()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, 8));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(0) with { Report = new TransferReport { TlsUpgradeCompletedAt = 12 } });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time));

        Assert.AreEqual(8, result.Report!.Timings!.Connect!.TlsHandshakeCompleted);
    }

    [TestMethod]
    public async Task ExecuteAsync_UploadStream_CountsTheBytesItGave()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("kafka", async context =>
            {
                byte[] buffer = new byte[10];
                _ = await context.Upload!.ReadAsync(buffer);
                return TransferResult.Success(0);
            }),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, upload: new MemoryStream(new byte[4])));

        Assert.AreEqual(4, result.Report!.UploadSize);
        Assert.IsNull(result.Report.Timings!.Connect);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandlerStampedItsOwnTimings_KeepsThem()
    {
        ManualTimeProvider time = new();
        TransferTimings own = new(1, null, null, null, null, 2);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("smb", _ => ValueTask.FromResult(
                TransferResult.Success(0) with { Report = new TransferReport { Timings = own, UploadSize = 9 } })),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2, 3]));

        Assert.AreSame(own, result.Report!.Timings);
        Assert.AreEqual(9, result.Report.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferFailsWithNoReport_LeavesNoReport()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ =>
            {
                time.Advance(7);
                return ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "x"));
            }),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2]));

        Assert.AreEqual(CurlExitCode.CouldntConnect, result.ExitCode);
        Assert.IsNull(result.Report);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledAfterConnecting_CarriesTimingsAndEndPointsOnTheCancellation_BL5491()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        IPEndPoint remote = new(IPAddress.Loopback, 4222);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ =>
            {
                recorder.Record(new IPEndPoint(IPAddress.Loopback, 50000), remote, timings: new ConnectTimings(1, null, 5, null));
                time.Advance(7);
                throw new OperationCanceledException();
            }),
            recorder);

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await handler.ExecuteAsync(ContextOf(time)));

        TransferReport report = EndPointReportingProtocolHandler.ReportCarriedBy(cancelled)!;
        Assert.AreEqual(remote, report.RemoteEndPoint);
        Assert.IsNotNull(report.Timings);
        Assert.AreEqual(1, report.ConnectionCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledWithHandlerReport_KeepsTheHandlersTimingsAndHeaders_BL5862()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        TransferTimings timings = new(1, new ConnectTimings(1, null, 5, null), 6, 7, null, 9);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("http", _ =>
            {
                recorder.Record(new IPEndPoint(IPAddress.Loopback, 50000), new IPEndPoint(IPAddress.Loopback, 80), timings: new ConnectTimings(1, null, 5, null));
                OperationCanceledException cancelled = new();
                cancelled.Data["Curl.Engine.TransferReport"] = new TransferReport { Timings = timings, InformationalHeaderCount = 2 };
                throw cancelled;
            }),
            recorder);

        OperationCanceledException thrown = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await handler.ExecuteAsync(ContextOf(time)));

        TransferReport report = EndPointReportingProtocolHandler.ReportCarriedBy(thrown)!;
        Assert.AreEqual(timings, report.Timings);
        Assert.AreEqual(2, report.InformationalHeaderCount);
        Assert.IsNotNull(report.RemoteEndPoint);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledNonHttpTransferWithHandlerReport_CountsItsConnectionsAndTimesIt_BL6016()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("ftp", _ =>
            {
                recorder.Record(new IPEndPoint(IPAddress.Loopback, 50000), new IPEndPoint(IPAddress.Loopback, 21), timings: new ConnectTimings(1, null, 5, null));
                OperationCanceledException cancelled = new();
                cancelled.Data["Curl.Engine.TransferReport"] = new TransferReport { ResponseCode = 227 };
                throw cancelled;
            }),
            recorder);

        OperationCanceledException thrown = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await handler.ExecuteAsync(ContextOf(time, url: "ftp://127.0.0.1/f")));

        TransferReport report = EndPointReportingProtocolHandler.ReportCarriedBy(thrown)!;
        Assert.AreEqual(227, report.ResponseCode);
        Assert.AreEqual(1, report.ConnectionCount);
        Assert.IsNotNull(report.Timings);
    }

    [TestMethod]
    public async Task ExecuteAsync_CancelledBeforeConnecting_CarriesTimingsOnly_BL5843()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ => throw new OperationCanceledException()),
            new ConnectionEndPointRecorder());

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await handler.ExecuteAsync(ContextOf(time)));

        TransferReport report = EndPointReportingProtocolHandler.ReportCarriedBy(cancelled)!;
        Assert.IsNotNull(report.Timings);
        Assert.IsNull(report.RemoteEndPoint);
    }

    [TestMethod]
    public async Task ExecuteAsync_FailureWithReportAndNoConnection_ReportsNoUpload()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("nats", _ => ValueTask.FromResult(
                TransferResult.Failure(CurlExitCode.CouldntConnect, "x") with { Report = new TransferReport() })),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1]));

        Assert.AreEqual(0, result.Report!.UploadSize);
        Assert.IsNotNull(result.Report.Timings);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandlerSaysItsZeroUploadSizeIsFinal_KeepsZeroOverTheStreamBytes()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("telnet", _ => ValueTask.FromResult(
                TransferResult.Failure(CurlExitCode.OperationTimedOut, "Time-out") with { Report = new TransferReport { UploadSizeIsFinal = true } })),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2, 3]));

        Assert.AreEqual(0, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_HandlerSentItsOwnUploadSize_KeepsIt()
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("mqtt", _ => ValueTask.FromResult(
                TransferResult.Success(0) with { Report = new TransferReport { UploadSize = 8 } })),
            new ConnectionEndPointRecorder());

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1]));

        Assert.AreEqual(8, result.Report!.UploadSize);
        Assert.IsNotNull(result.Report.Timings);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectedNonHttpTransferFailsWithReport_ReportsNoUploadOfDashDData()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("redis", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                return ValueTask.FromResult(
                    TransferResult.Failure(CurlExitCode.LoginDenied, "x") with { Report = new TransferReport() });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2, 3]));

        Assert.AreEqual(0, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectedHttpTransferFailsWithReport_KeepsDashDDataAsUploaded()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("http", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                return ValueTask.FromResult(
                    TransferResult.Failure(CurlExitCode.OperationTimedOut, "x") with { Report = new TransferReport() });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, postData: [1, 2, 3], url: "http://127.0.0.1/"));

        Assert.AreEqual(3, result.Report!.UploadSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectedMqttTransferSucceeds_ReportsPretransferPosttransferAndStarttransferAtTheEnd_BL6101()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("mqtt", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(4));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, url: "mqtt://127.0.0.1/t"));

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
        Assert.AreEqual(5, timings.Connect!.Connected);
    }

    [TestMethod]
    [DataRow("dict", null, 5L)]
    [DataRow("ws", null, 5L)]
    [DataRow("wss", 9L, 9L)]
    public async Task ExecuteAsync_ConnectedDictOrWsTransferFails_ReportsPretransferAndPosttransferOnceConnected_BL6101(string scheme, long? handshakeCompleted, long ready)
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, handshakeCompleted));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Failure(CurlExitCode.GotNothing, "x") with { Report = new TransferReport() });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, url: scheme + "://127.0.0.1/"));

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(ready, timings.RequestReady);
        Assert.AreEqual(ready, timings.RequestSent);
        Assert.IsNull(timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_ConnectedTransferFails_ReportsNoStarttransfer_BL5493()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("redis", _ =>
            {
                recorder.Record(null, Remote, false, new ConnectTimings(0, 1, 5, null));
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "x") with { Report = new TransferReport() });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time));

        Assert.IsNotNull(result.Report!.Timings!.RequestReady);
        Assert.IsNull(result.Report.Timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_UdpChannelOpenedThroughTheRecordingConnector_StampsTheOpenOnTheTransfersClock_BL5535()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointRecordingDatagramConnector connector = new(new ScriptedDatagramConnector(Remote, Remote), recorder);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("coap", async _ =>
            {
                time.Advance(7);
                await connector.OpenAsync("h", 5683, CancellationToken.None);
                time.Advance(20);
                return TransferResult.Success(10);
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, url: "coap://127.0.0.1/res"));

        Assert.AreEqual(7, result.Report!.Timings!.Connect!.Connected - result.Report.Timings.Started);
    }

    [TestMethod]
    public async Task ExecuteAsync_UdpChannelOpenedForCoap_ReportsItsLocalEndAndConnectTime_BL5493()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        IPEndPoint local = new(IPAddress.Loopback, 50505);
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("coap", _ =>
            {
                time.Advance(7);
                recorder.Record(null, Remote);
                recorder.RecordDatagramChannel(local, time.GetTimestamp());
                time.Advance(20);
                return ValueTask.FromResult(TransferResult.Success(10));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, url: "coap://127.0.0.1/res"));

        Assert.AreEqual(local, result.Report!.LocalEndPoint);
        Assert.AreEqual(7, result.Report.Timings!.Connect!.Connected - result.Report.Timings.Started);
        Assert.IsNotNull(result.Report.Timings.FirstByteReceived);
    }

    [TestMethod]
    public async Task ExecuteAsync_UdpChannelOpenedForTftp_ReportsNoLocalEndAndNoPhases_BL5493()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("tftp", _ =>
            {
                recorder.Record(null, Remote);
                recorder.RecordDatagramChannel(new IPEndPoint(IPAddress.Loopback, 50505), time.GetTimestamp());
                return ValueTask.FromResult(TransferResult.Success(10));
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf(time, url: "tftp://127.0.0.1/f"));

        Assert.IsNull(result.Report!.LocalEndPoint);
        Assert.IsNull(result.Report.Timings!.RequestReady);
        Assert.IsNull(result.Report.Timings.Connect);
    }

    [TestMethod]
    public void RecordDatagramChannel_SecondChannel_KeepsTheFirst()
    {
        ConnectionEndPointRecorder recorder = new();
        IPEndPoint first = new(IPAddress.Loopback, 1);

        recorder.RecordDatagramChannel(first, 5);
        recorder.RecordDatagramChannel(new IPEndPoint(IPAddress.Loopback, 2), 9);

        Assert.AreEqual(first, recorder.DatagramLocalEndPoint);
        Assert.AreEqual(5, recorder.DatagramOpenedAt);
    }

    private static TransferContext ContextOf(TimeProvider time, byte[]? postData = null, Stream? upload = null, string url = "redis://127.0.0.1/") => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
        TimeProvider = time,
        PostData = postData is null ? null : (ReadOnlyMemory<byte>?)postData,
        Upload = upload,
    };
}
