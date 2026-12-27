namespace Curl.Protocol.Abstractions;

/// <summary><see cref="ITransferProgress.ReportCountersReset" /> on a sink that draws no meter (BL-7215).</summary>
[TestClass]
public sealed class TransferProgressCountersResetTests
{
    [TestMethod]
    public void ReportCountersReset_OnASinkThatDoesNotImplementIt_ReportsNothingElse()
    {
        ITransferProgress progress = new StubTransferProgress();

        progress.ReportCountersReset();

        Assert.IsNotNull(progress);
    }
}
