using Curl.Original.Protocol.Telnet.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins STD-432: curl 8.23.0 and 8.18.0 report a telnet transfer's <c>%{size_download}</c> and
/// <c>%{size_upload}</c> by platform. On Linux and macOS every received byte counts twice and
/// the upload bytes read are the size uploaded ([0 14 10] for 7 bytes received and a 10 byte
/// upload); on Windows the download is the bytes received and the upload is 0 ([0 7 0]).
/// </summary>
[TestClass]
public sealed class FitnessStd432Tests
{
    private static readonly CurlUrl TelnetUrl = CurlUrl.Parse("telnet://example.test/");

    private static readonly byte[] Hello = "hello\r\n"u8.ToArray();

    private static readonly byte[] Upload = "ping\nexit\n"u8.ToArray();

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterHelloOnLinuxAndMac_CountsTheDownloadTwiceAndReportsTheUpload()
    {
        TransferResult result = await RunAsync(runsOnWindows: false);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(14, result.Report!.DownloadSize);
        Assert.AreEqual(10, result.Report.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterHelloOnWindows_ReportsTheDownloadOnceAndNoUpload()
    {
        TransferResult result = await RunAsync(runsOnWindows: true);

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(7, result.Report!.DownloadSize);
        Assert.AreEqual(0, result.Report.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public async Task ExecuteAsync_NoUploadOnLinuxAndMac_ReportsNoUpload()
    {
        var connection = new ScriptedConnection(new ScriptedRead(Hello));
        var handler = new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection))) { RunsOnWindows = false };

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = TelnetUrl, Output = new MemoryStream() });

        Assert.AreEqual(14, result.Report!.DownloadSize);
        Assert.AreEqual(0, result.Report.UploadSize);
    }

    [TestMethod]
    public void WithCurlsSizes_TimedOutOnLinuxAndMac_CountsTheDownloadTwiceAndReportsTheUpload()
    {
        TransferResult timedOut = new(CurlExitCode.OperationTimedOut, 7, "Time-out");

        TransferResult result = TelnetProtocolHandler.WithCurlsSizes(timedOut, 10, 20, onWindows: false);

        Assert.AreEqual(CurlExitCode.OperationTimedOut, result.ExitCode);
        Assert.AreEqual(27, result.Report!.DownloadSize);
        Assert.AreEqual(10, result.Report.UploadSize);
        Assert.AreEqual(10, result.Report.RequestSize);
    }

    [TestMethod]
    public void WithCurlsSizes_TimedOutOnWindows_ReportsTheDownloadOnceAndNoUpload()
    {
        TransferResult timedOut = new(CurlExitCode.OperationTimedOut, 7, "Time-out");

        TransferResult result = TelnetProtocolHandler.WithCurlsSizes(timedOut, 10, 20, onWindows: true);

        Assert.AreEqual(7, result.Report!.DownloadSize);
        Assert.AreEqual(0, result.Report.UploadSize);
        Assert.IsTrue(result.Report.UploadSizeIsFinal);
    }

    [TestMethod]
    public void WithCurlsSizes_ReceiveFailure_ReportsTheSizesToo()
    {
        TransferResult failed = new(CurlExitCode.RecvError, 7, "Recv failure");

        TransferResult result = TelnetProtocolHandler.WithCurlsSizes(failed, 10, 20, onWindows: false);

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(10, result.Report!.RequestSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerSendsNegotiationAndEscapedData_CountsRawBytesPlusBytesWrittenAndReportsTheRequest()
    {
        byte[] reply = [0xFF, 0xFD, 0x18, 0xFF, 0xFB, 0x01, 0xFF, 0xFD, 0x1F, (byte)'h', (byte)'i', 0xFF, 0xFF, (byte)'t', (byte)'h', (byte)'e', (byte)'r', (byte)'e', 13, 10];
        var connection = new ScriptedConnection(new ScriptedRead(reply));
        var handler = new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection))) { RunsOnWindows = false };

        TransferResult result = await handler.ExecuteAsync(new TransferContext { Url = TelnetUrl, Output = new MemoryStream(), Upload = new MemoryStream(Upload) });

        Assert.AreEqual(30, result.Report!.DownloadSize);
        // 10 upload bytes plus the 30 bytes of replies curl 8.24.0 sends (WONT TTYPE, DO ECHO, WILL NAWS,
        // its 9-byte window size, then WILL/DO BINARY and SGA), STD-506.
        Assert.AreEqual(40, result.Report.RequestSize);
    }

    private static async Task<TransferResult> RunAsync(bool runsOnWindows)
    {
        var connection = new ScriptedConnection(new ScriptedRead(Hello));
        var handler = new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection))) { RunsOnWindows = runsOnWindows };
        return await handler.ExecuteAsync(new TransferContext { Url = TelnetUrl, Output = new MemoryStream(), Upload = new MemoryStream(Upload) });
    }
}
