namespace Curl.Protocol.Abstractions.UnitTests;

/// <summary>
/// STD-367: WinIDN maps the IDNA deviation characters <c>ß</c> and final sigma transitionally, so
/// curl 8.23.0 on Windows contacts <c>strasse.example</c> for <c>straße.example</c>; libidn2 (Linux
/// and macOS) maps them non-transitionally and contacts the punycode of the name as written (ADR-1570).
/// </summary>
[TestClass]
public sealed class FitnessStd367Tests
{
    [TestMethod]
    [DataRow("straße.example", "strasse.example")]
    [DataRow("faß.de.example", "fass.de.example")]
    [DataRow("ςa.example", "σa.example")]
    public void Map_DeviationCharactersTransitional_MapsThemAsWinIdnDoes(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: true));

    [TestMethod]
    [DataRow("straße.example", "straße.example")]
    [DataRow("faß.de.example", "faß.de.example")]
    [DataRow("ςa.example", "ςa.example")]
    public void Map_DeviationCharactersNonTransitional_KeepsThemAsLibidn2Does(string name, string expected) =>
        Assert.AreEqual(expected, CurlUrlHostNameMapping.Map(name, transitional: false));

    [TestMethod]
    [OSCondition(OperatingSystems.Windows)]
    [DataRow("straße.example", "strasse.example")]
    [DataRow("faß.de.example", "fass.de.example")]
    [DataRow("ςa.example", "xn--a-zmb.example")]
    public void TryNormalizeReadingHost_OnWindows_ContactsTheTransitionalHost(string host, string expected)
    {
        Assert.IsTrue(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _));
        Assert.AreEqual(expected, idnHost);
    }

    [TestMethod]
    [OSCondition(ConditionMode.Exclude, OperatingSystems.Windows)]
    [DataRow("straße.example", "xn--strae-oqa.example")]
    [DataRow("faß.de.example", "xn--fa-hia.de.example")]
    [DataRow("ςa.example", "xn--a-xmb.example")]
    public void TryNormalizeReadingHost_OffWindows_ContactsTheNonTransitionalHost(string host, string expected)
    {
        Assert.IsTrue(CurlUrlHost.TryNormalizeReadingHost(host, refuseUnconvertibleName: true, hostAsWindows1252: false, out _, out string idnHost, out _, out _));
        Assert.AreEqual(expected, idnHost);
    }
}
