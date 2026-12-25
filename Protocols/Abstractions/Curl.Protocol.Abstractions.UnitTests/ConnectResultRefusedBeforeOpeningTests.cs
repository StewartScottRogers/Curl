namespace Curl.Protocol.Abstractions;

/// <summary>Pins the result of a connect refused before anything was opened (ADR-1813).</summary>
[TestClass]
public sealed class ConnectResultRefusedBeforeOpeningTests
{
    [TestMethod]
    public void RefusedBeforeOpening_IsAFailureWithNoConnectionToNumber()
    {
        var refused = ConnectResult.RefusedBeforeOpening(CurlExitCode.CouldntConnect, "no TCP");

        Assert.IsTrue(refused.IsRefusedBeforeOpening);
        Assert.IsNull(refused.Connection);
        Assert.AreEqual((CurlExitCode.CouldntConnect, "no TCP", -1L), (refused.ExitCode, refused.ErrorMessage, refused.ConnectionNumber));
    }

    [TestMethod]
    public void Failed_IsNotRefusedBeforeOpening() =>
        Assert.IsFalse(ConnectResult.Failed(CurlExitCode.CouldntConnect, "refused by the peer").IsRefusedBeforeOpening);
}
