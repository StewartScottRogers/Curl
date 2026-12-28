namespace Curl.Protocol.Abstractions;

/// <summary><see cref="ConnectPhaseProgress" /> tells what a pending connect is waiting for (BL-7551, ADR-2019).</summary>
[TestClass]
public sealed class ConnectPhaseProgressTests
{
    [TestMethod]
    public void New_NothingReported_IsDialling()
    {
        Assert.AreEqual(ConnectPhase.Dialling, new ConnectPhaseProgress().Phase);
        Assert.IsNull(new ConnectTarget("example.com", 443, UseTls: true).PhaseProgress);
    }

    [TestMethod]
    public void ReportEntered_SeveralPhases_GivesTheLast()
    {
        ConnectPhaseProgress progress = new();
        var target = new ConnectTarget("example.com", 443, UseTls: true) { PhaseProgress = progress };

        target.ReportPhase(ConnectPhase.ResolvingName);
        target.ReportPhase(ConnectPhase.HandshakingOverTcp);

        Assert.AreEqual(ConnectPhase.HandshakingOverTcp, progress.Phase);
    }

    [TestMethod]
    public void ReportPhase_NobodyAsks_DoesNothing()
    {
        var target = new ConnectTarget("example.com", 443, UseTls: true);

        target.ReportPhase(ConnectPhase.HandshakingOverTcp);

        Assert.IsNull(target.PhaseProgress);
    }
}
