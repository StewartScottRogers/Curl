using Curl.Protocol.Abstractions;

namespace Curl.Engine;

/// <summary>
/// Pins curl 8.24.0's <c>%{num_headers}</c> over several CONNECT replies of one transfer, as an ftp transfer's EPSV and
/// PASV data connections make (measured, BL-7599): a reply that ended counts its own lines, and one that broke off adds
/// its lines to those of the replies that broke off before it.
/// </summary>
[TestClass]
public sealed class ConnectionEndPointRecorderUnendedConnectReplyTests
{
    [TestMethod]
    [DataRow(CurlExitCode.RecvError, CurlExitCode.RecvError, 5, DisplayName = "two cut short")]
    [DataRow(CurlExitCode.WeirdServerReply, CurlExitCode.CouldntConnect, 3, DisplayName = "one broken, then a refusal that ended")]
    [DataRow(CurlExitCode.CouldntConnect, CurlExitCode.RecvError, 3, DisplayName = "a refusal that ended, then one cut short")]
    [DataRow(CurlExitCode.HttpReturnedError, CurlExitCode.HttpReturnedError, 3, DisplayName = "two refusals under -f")]
    public void ReportOn_TwoConnectReplies_CountsTheLinesAsCurlDoes(CurlExitCode first, CurlExitCode second, int expected)
    {
        ConnectionEndPointRecorder recorder = new();
        recorder.RecordProxyConnect(Reply(first, 2));
        recorder.RecordProxyConnect(Reply(second, 3));

        TransferResult result = recorder.ReportOn(TransferResult.Failure(second, "failed"));

        Assert.AreEqual(expected, result.Report!.HeaderCount);
    }

    private static ConnectResult Reply(CurlExitCode exitCode, int headers) =>
        ConnectResult.Failed(exitCode, "failed", null, 0, 403, connectReplyHeadersStored: headers, proxyConnectHeaderBytes: 40);
}
