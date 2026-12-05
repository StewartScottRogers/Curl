using System.Net;
using Curl.Protocol.Abstractions;
using Curl.Testing;

namespace Curl.Engine;

/// <summary>
/// Pins that transfers of one parallel run (<c>-Z</c>) sharing the connection recorder each report the
/// connections they opened themselves, not the whole batch's: three FTP downloads of control and data connection
/// count two apiece, as curl 8.23.0 prints (BL-6227, STD-267).
/// </summary>
[TestClass]
public sealed class EndPointReportingProtocolHandlerParallelConnectionCountTests
{
    private static readonly IPEndPoint Local = new(IPAddress.Loopback, 64515);

    private static readonly IPEndPoint Remote = new(IPAddress.Loopback, 21);

    private const int TransferCount = 3;

    public TestContext TestContext { get; set; } = null!;

    private TestDiagnostics Diagnostics => TestDiagnostics.For(TestContext);

    [TestMethod]
    public async Task ExecuteAsync_ThreeFtpTransfersInterleaveOverOneRecorder_EachCountsItsOwnTwoConnections()
    {
        ConnectionEndPointRecorder recorder = new();
        TaskCompletionSource allControlConnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int controlConnected = 0;
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("ftp", async _ =>
            {
                recorder.Record(Local, Remote);
                if (Interlocked.Increment(ref controlConnected) == TransferCount)
                {
                    allControlConnected.SetResult();
                }

                await allControlConnected.Task;
                recorder.Record(Local, Remote);
                return TransferResult.Success(5);
            }),
            recorder);

        TransferResult[] results = await Task.WhenAll(
            Enumerable.Range(0, TransferCount).Select(index => Task.Run(() => handler.ExecuteAsync(ContextOf($"ftp://h/{index}")).AsTask())));
        int[] counts = [.. results.Select(result => result.Report!.ConnectionCount)];
        Diagnostics.Act("connection counts", string.Join(",", counts));

        Diagnostics.Assert("connection counts", "2,2,2", string.Join(",", counts));
        CollectionAssert.AreEqual(new[] { 2, 2, 2 }, counts);
    }

    [TestMethod]
    public async Task ExecuteAsync_SecondTransferAfterTheFirst_CountsOnlyItsOwnConnection()
    {
        ConnectionEndPointRecorder recorder = new();
        EndPointReportingProtocolHandler handler = new(
            new RecordingProtocolHandler("dict", _ =>
            {
                recorder.Record(Local, Remote);
                return ValueTask.FromResult(TransferResult.Success(3));
            }),
            recorder);

        int first = (await handler.ExecuteAsync(ContextOf("dict://h/a"))).Report!.ConnectionCount;
        int second = (await handler.ExecuteAsync(ContextOf("dict://h/b"))).Report!.ConnectionCount;
        Diagnostics.Act("connection counts", $"{first},{second}");

        Diagnostics.Assert("connection counts", "1,1", $"{first},{second}");
        Assert.AreEqual(1, first);
        Assert.AreEqual(1, second);
    }

    private static TransferContext ContextOf(string url) => new()
    {
        Url = CurlUrl.Parse(url),
        Output = new MemoryStream(),
    };
}
