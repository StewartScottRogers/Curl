using System.Net;
using System.Text;
using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins STD-324 for Smtp: <c>%{num_headers}</c> counts every reply line holding a colon, continuation lines
/// included, as curl 8.23.0 does (measured against <c>Record-CurlExchange.ps1 -Smtp</c>), but never the reply to <c>QUIT</c>.
/// </summary>
[TestClass]
public sealed class FitnessStd324Tests
{
    [TestMethod]
    public async Task ExecuteAsync_NoReplyHoldsAColon_CountsNoHeaders()
    {
        TransferResult result = await RunAsync("220 localhost ESMTP\r\n", "250-localhost\r\n250 OK\r\n", SmtpRun.HelpReply, "221 Bye\r\n");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.Report!.HeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_GreetingAndEhloContinuationHoldColons_CountsTwoHeadersNotQuit()
    {
        TransferResult result = await RunAsync("220 host: ready\r\n", "250-localhost\r\n250-X: y\r\n250 OK\r\n", SmtpRun.HelpReply, "221 bye: now\r\n");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(2, result.Report!.HeaderCount);
        CollectionAssert.AreEqual(
            new KeyValuePair<string, string>[] { new("220 host", "ready"), new("250-X", "y") },
            result.Report.PseudoHeaders.ToArray());
    }

    [TestMethod]
    public async Task ExecuteAsync_FailedTransferWhoseGreetingHoldsAColon_StillCountsIt()
    {
        TransferResult result = await RunAsync("554 no: service\r\n");

        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual(1, result.Report!.HeaderCount);
    }

    [TestMethod]
    public async Task ExecuteAsync_ServerClosesAfterAGreetingHoldingAColon_StillCountsIt()
    {
        TransferResult result = await RunAsync("220 no: ehlo reply\r\n");

        Assert.AreEqual(CurlExitCode.RecvError, result.ExitCode);
        Assert.AreEqual(1, result.Report!.HeaderCount);
    }

    private static async Task<TransferResult> RunAsync(params string[] reads)
    {
        var connection = new ScriptedConnection([.. reads.Select(Encoding.Latin1.GetBytes)]);
        var connector = new QueuedConnector(ConnectResult.Connected(connection, new ConnectTimings(0, 0, 0, null)));
        var context = new TransferContext
        {
            Url = CurlUrl.Parse("smtp://127.0.0.1:18025/x"),
            Output = new MemoryStream(),
            Credentials = new NetworkCredential("user", "secret"),
        };

        return await new SmtpProtocolHandler(connector, new QueuedTlsProvider()).ExecuteAsync(context);
    }
}
