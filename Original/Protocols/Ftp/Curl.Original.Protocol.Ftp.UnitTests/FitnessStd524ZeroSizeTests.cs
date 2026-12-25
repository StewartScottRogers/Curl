using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// A <c>SIZE</c> answered <c>213 0</c> before a download leaves the size unknown, as curl 8.24.0 and 8.23.0
/// were measured: the data is read to its end, <c>-v</c> says <c>Getting file with size: -1</c>, and no size is
/// announced to the progress sink (finding STD-524, BL-6980).
/// </summary>
[TestClass]
public sealed class FitnessStd524ZeroSizeTests
{
    private const string Url = "ftp://127.0.0.1:47161/f";

    private const string Replies =
        "220 Ready\r\n331 Password required\r\n230 Logged in\r\n257 \"/\" is current directory\r\n"
        + "229 Entering Extended Passive Mode (|||61744|)\r\n200 Type set\r\n213 0\r\n150 Opening\r\n226 Done\r\n221 Bye\r\n";

    [TestMethod]
    [DataRow("abcdefghijklmnopqrstuvwxyz", DisplayName = "a file with data, sized 0")]
    [DataRow("", DisplayName = "a truly empty file")]
    public async Task ExecuteAsync_SizeZero_ReadsTheDataToItsEndAsAnUnknownSize(string data)
    {
        RecordingTransferEvents events = new();
        RecordingProgress progress = new();

        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            Replies,
            data,
            context => new TransferContext { Url = context.Url, Output = context.Output, Events = events, Progress = progress });

        Assert.AreEqual(TransferResult.Success(data.Length), run.Result);
        Assert.AreEqual(data, run.OutputText);
        CollectionAssert.Contains(events.Info, "Getting file with size: -1");
        Assert.IsEmpty(progress.SizesKnown);
    }

    [TestMethod]
    public async Task ExecuteAsync_SizeZeroWithARangeFromTheStart_WritesTheRange()
    {
        FtpRun run = await FtpRun.ExecuteAsync(
            Url,
            Replies,
            "abcdefghijklmnopqrstuvwxyz",
            context => new TransferContext { Url = context.Url, Output = context.Output, Range = ByteRange.Bounded(0, 4) });

        Assert.AreEqual(CurlExitCode.Ok, run.Result.ExitCode);
        Assert.AreEqual("abcde", run.OutputText);
    }
}
