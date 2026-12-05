using System.Net;
using System.Text;
using Curl.Original.Protocol.Imap.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Imap;

/// <summary>
/// Pins <c>%{time_starttransfer}</c> of an IMAP fetch that fails after login (BL-6407, fitness
/// finding STD-271). Measured with curl 8.23.0 against a loopback server that answers the fetch
/// with a tagged OK and no message: <c>curl -u alice:pass imap://127.0.0.1:P/INBOX/;UID=99 -w
/// "pre=%{time_pretransfer} start=%{time_starttransfer}"</c> exits 78 and prints the same value
/// for both (<c>pre=0.018975 start=0.018975</c>); a refused login (exit 67) does too.
/// </summary>
[TestClass]
public sealed class ImapFailedFetchStarttransferTests
{
    [TestMethod]
    public async Task ExecuteAsync_FetchFailsAfterLogin_StampsStarttransferEqualToPretransfer()
    {
        var connection = new ScriptedConnection(Bytes(
            "* OK ready\r\n", "* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n", "A002 OK LOGIN completed\r\n", "* 1 EXISTS\r\nA003 OK [READ-WRITE] done\r\n", "A004 OK done\r\n", "* BYE\r\nA005 OK LOGOUT completed\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new ImapProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context("imap://127.0.0.1:18143/INBOX/;UID=99"));

        Assert.AreEqual(CurlExitCode.RemoteFileNotFound, result.ExitCode);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNotNull(timings.RequestReady);
        Assert.AreEqual(timings.RequestReady, timings.FirstByteReceived);
        Assert.AreEqual(timings.RequestReady, timings.RequestSent);
        Assert.IsGreaterThan(0L, timings.FirstByteReceived!.Value);
    }

    [TestMethod]
    public async Task ExecuteAsync_LoginRefused_StampsStarttransferEqualToPretransfer()
    {
        var connection = new ScriptedConnection(Bytes("* OK ready\r\n", "* CAPABILITY IMAP4rev1\r\nA001 OK done\r\n", "A002 NO [AUTHENTICATIONFAILED] bad\r\n"));
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));

        TransferResult result = await new ImapProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(Context("imap://127.0.0.1:18143/"));

        Assert.IsFalse(result.IsSuccess);
        TransferTimings timings = result.Report!.Timings!;
        Assert.IsNotNull(timings.FirstByteReceived);
        Assert.AreEqual(timings.RequestReady, timings.FirstByteReceived);
    }

    private static TransferContext Context(string url) =>
        new()
        {
            Url = CurlUrl.Parse(url),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("alice", "pass"),
            TimeProvider = new SteppingTimeProvider(1000),
        };

    private static byte[][] Bytes(params string[] reads) => [.. reads.Select(Encoding.Latin1.GetBytes)];
}
