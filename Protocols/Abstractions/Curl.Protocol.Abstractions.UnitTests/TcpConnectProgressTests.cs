namespace Curl.Protocol.Abstractions;

/// <summary><see cref="TcpConnectProgress" /> tells a pending TCP connect's race whether the server has sent anything (BL-7297).</summary>
[TestClass]
public sealed class TcpConnectProgressTests
{
    [TestMethod]
    public void IsAwaitingFirstData_WhenNothingWasReported_IsFalseAndATargetCarriesNone()
    {
        Assert.IsFalse(new TcpConnectProgress().IsAwaitingFirstData);
        Assert.IsNull(new ConnectTarget("example.com", 443, UseTls: true).TcpConnectProgress);
    }

    [TestMethod]
    public void IsAwaitingFirstData_FromTheConnectUntilAByteComes_IsTrue()
    {
        TcpConnectProgress progress = new();
        var target = new ConnectTarget("example.com", 443, UseTls: true) { TcpConnectProgress = progress };

        target.TcpConnectProgress!.ReportConnecting();
        Assert.IsTrue(progress.IsAwaitingFirstData);

        progress.ReportDataReceived();
        Assert.IsFalse(progress.IsAwaitingFirstData);
    }
}
