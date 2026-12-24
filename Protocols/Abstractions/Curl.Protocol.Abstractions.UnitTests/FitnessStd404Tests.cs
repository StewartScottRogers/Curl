namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-404: WinIDN maps the capital sharp s U+1E9E to <c>ss</c>; the IDNA table maps it to <c>ß</c>, which
/// the transitional deviation must then map too (gap in the STD-367 fix, ADR-1570).
/// </summary>
[TestClass]
public sealed class FitnessStd404Tests
{
    [TestMethod]
    [DataRow("\u1E9E.example", "ss.example")]
    [DataRow("\u1E9E\u1E9E.example", "ssss.example")]
    [DataRow("x\u1E9Ey.example", "xssy.example")]
    public void Map_CapitalSharpSTransitional_MapsItToSs(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: true));

    [TestMethod]
    [DataRow("\u1E9E.example", "\u00DF.example")]
    [DataRow("x\u1E9Ey.example", "x\u00DFy.example")]
    public void Map_CapitalSharpSNonTransitional_MapsItToSmallSharpS(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: false));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("\u1E9E.example", "ss.example")]
    [DataRow("\u1E9E\u1E9E.example", "ssss.example")]
    [DataRow("x\u1E9Ey.example", "xssy.example")]
    public void TryNormalizeReadingHost_OnWindows_ContactsTheSsHost(string host, string expected)
    {
        Assert.IsTrue(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _));
        Assert.AreEqual(expected, idnHost);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow("\u1E9E.example", "xn--zca.example")]
    [DataRow("x\u1E9Ey.example", "xn--xy-gia.example")]
    public void TryNormalizeReadingHost_OffWindows_ContactsThePunycodeHost(string host, string expected)
    {
        Assert.IsTrue(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _));
        Assert.AreEqual(expected, idnHost);
    }
}
