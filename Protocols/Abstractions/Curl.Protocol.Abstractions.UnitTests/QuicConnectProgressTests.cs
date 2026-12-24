namespace Curl.Protocol.Abstractions;

/// <summary><see cref="QuicConnectProgress" /> tells a pending QUIC connect's race what has happened (BL-7280, ADR-1852).</summary>
[TestClass]
public sealed class QuicConnectProgressTests
{
    [TestMethod]
    public void New_NothingReported_IsNeitherSentNorAnswered()
    {
        QuicConnectProgress progress = new();

        Assert.IsFalse(progress.ClientHelloSent.IsCompleted);
        Assert.IsFalse(progress.HasServerAnswered);
        Assert.IsFalse(progress.IsAwaitingFirstAnswer);
        Assert.IsNull(new ConnectTarget("example.com", 443, UseTls: true).QuicConnectProgress);
    }

    [TestMethod]
    public void ReportClientHelloSent_ForTwoAddresses_IsAwaitingTheFirstAnswer()
    {
        QuicConnectProgress progress = new();

        progress.ReportClientHelloSent();
        progress.ReportClientHelloSent();

        Assert.IsTrue(progress.ClientHelloSent.IsCompletedSuccessfully);
        Assert.IsTrue(progress.IsAwaitingFirstAnswer);
    }

    [TestMethod]
    public void ReportServerAnswered_AfterTheClientHello_IsNoLongerAwaitingAnAnswer()
    {
        QuicConnectProgress progress = new();

        progress.ReportClientHelloSent();
        progress.ReportServerAnswered();

        Assert.IsTrue(progress.HasServerAnswered);
        Assert.IsFalse(progress.IsAwaitingFirstAnswer);
    }
}
