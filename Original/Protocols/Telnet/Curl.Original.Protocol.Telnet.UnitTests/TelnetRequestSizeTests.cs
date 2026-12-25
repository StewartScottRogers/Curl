using Curl.Original.Protocol.Telnet.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Telnet;

/// <summary>
/// Pins STD-576: <c>%{size_request}</c> counts the bytes a telnet transfer sent, each uploaded
/// 0xFF twice as it goes out, and is reported for a failed transfer too (curl 8.24.0, measured
/// on Windows: 5 for a 4-byte upload holding one 0xFF, 15 after exit 63).
/// </summary>
[TestClass]
public sealed class TelnetRequestSizeTests
{
    private static readonly CurlUrl TelnetUrl = CurlUrl.Parse("telnet://example.test/");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ExecuteAsync_UploadHoldingAnInterpretAsCommandByte_CountsItTwice(bool runsOnWindows)
    {
        var connection = new ScriptedConnection(new ScriptedRead("ok"u8.ToArray()));

        TransferResult result = await RunAsync(
            connection, runsOnWindows, new TransferContext { Url = TelnetUrl, Output = new MemoryStream(), Upload = new MemoryStream([(byte)'a', 0xFF, (byte)'b', 10]) });

        Assert.AreEqual(CurlExitCode.Ok, result.ExitCode);
        Assert.AreEqual(5, result.Report!.RequestSize);
    }

    [TestMethod]
    public async Task ExecuteAsync_TransferFailingAfterItsReplies_ReportsTheBytesSent()
    {
        var connection = new ScriptedConnection(new ScriptedRead([0xFF, 0xFD, 0x18]), new ScriptedRead("hi"u8.ToArray()));

        TransferResult result = await RunAsync(
            connection, true, new TransferContext { Url = TelnetUrl, Output = new MemoryStream(), MaxFileSize = 1 });

        Assert.AreEqual(CurlExitCode.FilesizeExceeded, result.ExitCode);
        Assert.AreEqual(15, result.Report!.RequestSize);
        Assert.AreEqual(1, result.Report.DownloadSize);
    }

    private static async Task<TransferResult> RunAsync(ScriptedConnection connection, bool runsOnWindows, TransferContext context)
    {
        var handler = new TelnetProtocolHandler(new RecordingConnector(ConnectResult.Connected(connection))) { RunsOnWindows = runsOnWindows };
        return await handler.ExecuteAsync(context);
    }
}
