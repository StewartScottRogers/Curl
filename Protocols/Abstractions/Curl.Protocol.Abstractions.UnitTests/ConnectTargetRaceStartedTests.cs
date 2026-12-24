namespace Curl.Protocol.Abstractions;

[TestClass]
public sealed class ConnectTargetRaceStartedTests
{
    [TestMethod]
    public void RaceStarted_IsNullUnlessSet()
    {
        ConnectTarget target = new("example.com", 443, true);

        Assert.IsNull(target.RaceStarted);
        Assert.AreEqual(7L, (target with { RaceStarted = 7 }).RaceStarted);
    }
}
