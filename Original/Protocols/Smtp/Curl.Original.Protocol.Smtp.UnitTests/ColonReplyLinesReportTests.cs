using Curl.Original.Protocol.Smtp.Fakes;
using Curl.Protocol.Abstractions;

namespace Curl.Original.Protocol.Smtp;

/// <summary>
/// Pins how the reply lines holding a colon, which <c>%{num_headers}</c> counts (STD-324), are put on a
/// result: a result that carries no report gets one, and a channel that saw no such line leaves the result alone.
/// </summary>
[TestClass]
public sealed class ColonReplyLinesReportTests
{
    [TestMethod]
    public void WithColonReplyLines_NoColonLineWasSeen_ReturnsTheResultUnchanged()
    {
        TransferResult result = TransferResult.Success(0);

        TransferResult stamped = SmtpProtocolHandler.WithColonReplyLines(result, NewChannel());

        Assert.AreSame(result, stamped);
    }

    [TestMethod]
    public void WithColonReplyLines_ResultWithoutAReport_GetsAReportHoldingTheColonLines()
    {
        SmtpControlChannel channel = NewChannel();
        channel.ColonReplyLines.Add(new("220 host", "ready"));

        TransferResult stamped = SmtpProtocolHandler.WithColonReplyLines(TransferResult.Success(0), channel);

        CollectionAssert.AreEqual(channel.ColonReplyLines, stamped.Report!.PseudoHeaders.ToArray());
    }

    [TestMethod]
    public void WithColonReplyLines_ResultWithAReport_KeepsTheReportAndAddsTheColonLines()
    {
        SmtpControlChannel channel = NewChannel();
        channel.ColonReplyLines.Add(new("250-X", "y"));
        TransferResult result = TransferResult.Success(0) with { Report = new TransferReport { DownloadSize = 7 } };

        TransferResult stamped = SmtpProtocolHandler.WithColonReplyLines(result, channel);

        Assert.AreEqual(7, stamped.Report!.DownloadSize);
        Assert.HasCount(1, stamped.Report.PseudoHeaders);
    }

    private static SmtpControlChannel NewChannel()
        => new(new ScriptedConnection([]), NoTransferEvents.Instance, CancellationToken.None, NoDiagnosticLog.Instance);
}
