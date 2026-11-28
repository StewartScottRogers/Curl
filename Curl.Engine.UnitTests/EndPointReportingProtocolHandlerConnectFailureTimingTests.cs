using Curl.Console;
using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Checks that a connect that failed to resolve or timed out, which leaves no report, is given its elapsed
/// total time and no connection, as curl 8.22.0 reports <c>%{time_total}</c> and <c>%{num_connects}</c> (BL-6041),
/// and that a failed connect of curl's own non-HTTP schemes stamps <c>%{time_pretransfer}</c>,
/// <c>%{time_posttransfer}</c> and <c>%{time_starttransfer}</c> at the end (BL-6097).
/// </summary>
[TestClass]
public sealed class EndPointReportingProtocolHandlerConnectFailureTimingTests
{
    [TestMethod]
    [DataRow("ftp", CurlExitCode.CouldntResolveProxy)]
    [DataRow("ftp", CurlExitCode.CouldntResolveHost)]
    [DataRow("ftp", CurlExitCode.OperationTimedOut)]
    [DataRow("ws", CurlExitCode.CouldntResolveHost)]
    [DataRow("wss", CurlExitCode.CouldntResolveHost)]
    [DataRow("wss", CurlExitCode.OperationTimedOut)]
    public async Task ExecuteAsync_ConnectFailsWithNoReport_ReportsTheElapsedTotalAndNoConnection(string scheme, CurlExitCode exitCode)
    {
        TransferResult result = await FailAfterSevenTicksAsync(scheme, exitCode);

        TransferTimings timings = result.Report!.Timings!;
        Assert.AreEqual(7, timings.Completed - timings.Started);
        Assert.IsNull(timings.Connect);
        AssertStampedAtTheEnd(timings);
        Assert.AreEqual(0, result.Report.ConnectionCount);
        Assert.AreEqual(0, result.Report.UploadSize);
        Assert.AreEqual(exitCode, result.ExitCode);
    }

    [TestMethod]
    [DataRow("http", CurlExitCode.CouldntResolveHost)]
    [DataRow("https", CurlExitCode.OperationTimedOut)]
    [DataRow("ftp", CurlExitCode.LoginDenied)]
    public async Task ExecuteAsync_HttpFailureOrAnotherExitCodeWithNoReport_LeavesNoReport(string scheme, CurlExitCode exitCode)
    {
        TransferResult result = await FailAfterSevenTicksAsync(scheme, exitCode);

        Assert.IsNull(result.Report);
    }

    [TestMethod]
    [DataRow("ftp", CurlExitCode.CouldntConnect)]
    [DataRow("wss", CurlExitCode.CouldntConnect)]
    [DataRow("wss", CurlExitCode.OperationTimedOut)]
    [DataRow("tftp", CurlExitCode.CouldntResolveHost)]
    public async Task ExecuteAsync_ConnectFailsWithAReport_StampsPretransferPosttransferAndStarttransferAtTheEnd(string scheme, CurlExitCode exitCode)
    {
        TransferResult result = await FailAfterSevenTicksAsync(scheme, exitCode, new TransferReport());

        AssertStampedAtTheEnd(result.Report!.Timings!);
    }

    [TestMethod]
    [DataRow("ftp", CurlExitCode.CouldntConnect)]
    [DataRow("wss", CurlExitCode.OperationTimedOut)]
    public async Task ExecuteAsync_ConnectCancelledByTheWatchdog_CarriesPretransferAndStarttransferAtTheEnd(string scheme, CurlExitCode exitCode)
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, _ =>
            {
                time.Advance(7);
                throw new OperationCanceledException(exitCode.ToString());
            }),
            new ConnectionEndPointRecorder());

        OperationCanceledException cancelled = await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            async () => await handler.ExecuteAsync(ContextOf(scheme, time)));

        AssertStampedAtTheEnd(EndPointReportingProtocolHandler.ReportCarriedBy(cancelled)!.Timings!);
    }

    [TestMethod]
    [DataRow("http", CurlExitCode.CouldntConnect)]
    [DataRow("https", CurlExitCode.OperationTimedOut)]
    [DataRow("nats", CurlExitCode.CouldntConnect)]
    [DataRow("ftp", CurlExitCode.LoginDenied)]
    public async Task ExecuteAsync_HttpAnExtendedSchemeOrAnotherExitCodeWithAReport_ReportsNoPhases(string scheme, CurlExitCode exitCode)
    {
        TransferResult result = await FailAfterSevenTicksAsync(scheme, exitCode, new TransferReport());

        AssertNoPhases(result.Report!.Timings!);
    }

    [TestMethod]
    public async Task ExecuteAsync_TftpFailsAfterOpeningItsChannel_ReportsNoPhases()
    {
        ManualTimeProvider time = new();
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("tftp", context =>
            {
                recorder.RecordDatagramChannel(null, context.TimeProvider.GetTimestamp());
                return ValueTask.FromResult(TransferResult.Failure(CurlExitCode.CouldntConnect, "x") with { Report = new TransferReport() });
            }),
            recorder);

        TransferResult result = await handler.ExecuteAsync(ContextOf("tftp", time));

        AssertNoPhases(result.Report!.Timings!);
    }

    private static void AssertStampedAtTheEnd(TransferTimings timings)
    {
        Assert.AreEqual(timings.Completed, timings.RequestReady);
        Assert.AreEqual(timings.Completed, timings.RequestSent);
        Assert.AreEqual(timings.Completed, timings.FirstByteReceived);
    }

    private static void AssertNoPhases(TransferTimings timings)
    {
        Assert.IsNull(timings.RequestReady);
        Assert.IsNull(timings.RequestSent);
        Assert.IsNull(timings.FirstByteReceived);
    }

    private static TransferContext ContextOf(string scheme, TimeProvider time) => new()
    {
        Url = CurlUrl.Parse($"{scheme}://example.test/"),
        Output = Stream.Null,
        PostData = new byte[] { 1, 2 },
        TimeProvider = time,
    };

    private static async Task<TransferResult> FailAfterSevenTicksAsync(string scheme, CurlExitCode exitCode, TransferReport? report = null)
    {
        ManualTimeProvider time = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler(scheme, _ =>
            {
                time.Advance(7);
                return ValueTask.FromResult(TransferResult.Failure(exitCode, "x") with { Report = report });
            }),
            new ConnectionEndPointRecorder());

        return await handler.ExecuteAsync(ContextOf(scheme, time));
    }
}
