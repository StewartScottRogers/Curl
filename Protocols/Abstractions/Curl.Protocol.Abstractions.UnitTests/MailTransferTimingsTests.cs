namespace Curl.Protocol.Abstractions;

/// <summary>Pins how <see cref="MailTransferTimings" /> places pretransfer and appconnect (STD-271).</summary>
[TestClass]
public sealed class MailTransferTimingsTests
{
    private static readonly ConnectTimings Connect = new(1, 2, 3, null);

    [TestMethod]
    public void Of_ConnectPhaseRan_PutsPreAndPostTransferAtItsEnd()
    {
        TransferTimings timings = MailTransferTimings.Of(1, Connect, 4, 7, null, 9);

        Assert.AreEqual(7, timings.RequestReady);
        Assert.AreEqual(7, timings.RequestSent);
        Assert.AreEqual(9, timings.FirstByteReceived);
        Assert.AreEqual(9, timings.Completed);
        Assert.AreSame(Connect, timings.Connect);
    }

    [TestMethod]
    public void Of_NoConnectPhase_FallsBackToTheEndOfTheConnect()
    {
        TransferTimings timings = MailTransferTimings.Of(1, Connect, 4, null, null, 9);

        Assert.AreEqual(4, timings.RequestReady);
    }

    [TestMethod]
    public void Of_UpgradeHandshake_FillsTheTlsHandshakeTime()
    {
        TransferTimings timings = MailTransferTimings.Of(1, Connect, 4, 7, 5, 9);

        Assert.AreEqual(5, timings.Connect!.TlsHandshakeCompleted);
        Assert.AreEqual(3, timings.Connect.Connected);
    }

    [TestMethod]
    public void Of_UpgradeHandshakeWithoutConnectorTimings_KeepsThemNull()
    {
        TransferTimings timings = MailTransferTimings.Of(1, null, 4, 7, 5, 9);

        Assert.IsNull(timings.Connect);
    }
}
