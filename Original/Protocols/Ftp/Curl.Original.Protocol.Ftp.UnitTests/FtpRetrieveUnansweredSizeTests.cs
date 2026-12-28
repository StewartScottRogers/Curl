using System.Text;
using Curl.Original.Protocol.Ftp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Ftp;

/// <summary>
/// Pins BL-7522: the download's size is reported as received-so-far progress, from which a <c>-m</c> message names it, only
/// once <c>RETR</c> is answered with <c>150</c>, as curl 8.24.0 says <c>0 bytes received</c> until then.
/// </summary>
[TestClass]
public sealed class FtpRetrieveUnansweredSizeTests
{
    private const string Opening = "220 ready\r\n331 pass\r\n230 in\r\n257 \"/\"\r\n229 go (|||50000|)\r\n200 ok\r\n213 26\r\n";

    [TestMethod]
    [DataRow("", false)]
    [DataRow("150 opening\r\n226 done\r\n", true)]
    public async Task ExecuteAsync_Download_ReportsItStartedOnlyAfterTheOpeningReply(string retrieveReplies, bool started)
    {
        var control = new ScriptedConnection(Encoding.Latin1.GetBytes(Opening + retrieveReplies));
        var progress = new RecordingProgress();
        TransferContext context = MutableContext.Build(
            new TransferContext { Url = CurlUrl.Parse("ftp://127.0.0.1:18437/f"), Output = new MemoryStream() },
            mutable => mutable.Progress = progress);
        var connector = new QueuedConnector(ConnectResult.Connected(control), ConnectResult.Connected(new ScriptedConnection()));

        await new FtpProtocolHandler(connector, new QueuedListener(), new QueuedTlsProvider()).ExecuteAsync(context);

        CollectionAssert.AreEqual(new long[] { 26 }, progress.SizesKnown);
        Assert.AreEqual(started, progress.Downloaded.Count > 0);
    }
}
